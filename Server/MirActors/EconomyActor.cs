#nullable enable
using System.Threading.Channels;
using Server.MirDatabase;
using Server.MirEnvir;
using Server.MirPersistence;
using S = ServerPackets;

namespace Server.MirActors;

/// <summary>
/// Dedicated single-threaded economy actor implementing Two-Step ACID Reserve-Commit
/// transactions for auctions and mail. Depends ONLY on <see cref="IPersistenceStore"/> plus
/// two delegates (route-to-map, resolve-player-map) — zero direct dependency on the
/// PersistenceActor or MapActorScheduler concrete classes.
///
/// Flow: the calling map RESERVES the item/gold (removing it from the player) and posts an
/// <see cref="EconomyReserveCommitMessage"/>. This actor durably commits the transaction
/// (idempotent, keyed by TxId in the economy_tx_log) BEFORE mutating in-memory state, then
/// delivers the valuables. On any failure the reservation is refunded to the originating map,
/// falling back to the player's current map and finally to durable mail so that no item or
/// gold can ever vanish.
/// </summary>
public sealed class EconomyActor : IDisposable
{
    private const string SystemSenderName = "Bichon Administrator";

    private readonly IPersistenceStore? _store;
    private readonly Func<int, IMapMessage, bool> _routeToMap;
    private readonly Func<int, int?> _resolvePlayerMapIndex;

    private readonly Channel<IEconomyMessage> _channel =
        Channel.CreateUnbounded<IEconomyMessage>(new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });

    // Actor-owned live auction table and processed transaction set (in-memory fast duplicate
    // check; durable idempotency is backed by the economy_tx_log via TryCommitEconomyTxAsync).
    private readonly Dictionary<ulong, AuctionInfo> _auctions = new();
    private readonly HashSet<string> _committedTxIds = new(StringComparer.Ordinal);

    private readonly CancellationTokenSource _disposeCts = new();
    private long _committedTxCount;
    private long _rolledBackTxCount;
    private Task? _loopTask;
    private int _started;
    private int _disposed;

    public EconomyActor(IPersistenceStore? persistenceStore, Func<int, IMapMessage, bool> routeToMap, Func<int, int?> resolvePlayerMapIndex)
    {
        _store = persistenceStore;
        _routeToMap = routeToMap ?? throw new ArgumentNullException(nameof(routeToMap));
        _resolvePlayerMapIndex = resolvePlayerMapIndex ?? throw new ArgumentNullException(nameof(resolvePlayerMapIndex));
    }

    public long CommittedTxCount => Interlocked.Read(ref _committedTxCount);

    public long RolledBackTxCount => Interlocked.Read(ref _rolledBackTxCount);

    /// <summary>Seeds the actor-owned auction index from the loaded world state (call before Start, or anytime via the actor loop).</summary>
    public void SeedAuctions(IEnumerable<AuctionInfo> auctions)
    {
        if (Interlocked.CompareExchange(ref _started, 0, 0) == 0)
        {
            SeedCore(auctions);
            return;
        }

        Post(new EconomyCallbackMessage(() => SeedCore(auctions)));
    }

    public void Start()
    {
        if (Interlocked.Exchange(ref _started, 1) != 0) return;

        _loopTask = Task.Run(() => RunAsync(_disposeCts.Token));
    }

    public void Post(IEconomyMessage message)
    {
        if (!_channel.Writer.TryWrite(message))
            MessageQueue.Instance.Enqueue($"EconomyActor: message dropped ({message.GetType().Name}) - actor is shutting down.");
    }

    /// <summary>Completes the channel writer and awaits a FULL drain of pending messages.</summary>
    public async Task StopAsync(CancellationToken ct = default)
    {
        _channel.Writer.TryComplete();

        using (ct.Register(static state => ((CancellationTokenSource)state!).Cancel(), _disposeCts))
        {
            if (_loopTask != null)
            {
                try
                {
                    await _loopTask.ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    // Hard cancellation requested; pending messages were dropped.
                }
            }
        }
    }

    private async Task RunAsync(CancellationToken token)
    {
        try
        {
            await foreach (var message in _channel.Reader.ReadAllAsync(token).ConfigureAwait(false))
            {
                try
                {
                    await HandleAsync(message).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    MessageQueue.Instance.Enqueue(ex);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Actor disposed while draining.
        }
        catch (Exception ex)
        {
            MessageQueue.Instance.Enqueue(ex);
        }
    }

    private async Task HandleAsync(IEconomyMessage message)
    {
        switch (message)
        {
            case EconomyReserveCommitMessage reserveCommit:
                await HandleReserveCommitAsync(reserveCommit).ConfigureAwait(false);
                break;
            case EconomyDeliverMailMessage deliverMail:
                await DeliverMailAsync(deliverMail.RecipientCharacterIndex, deliverMail.SenderName, deliverMail.Message, deliverMail.Gold, deliverMail.Item, canReply: false).ConfigureAwait(false);
                break;
            case EconomyCallbackMessage callback:
                callback.Callback();
                break;
            default:
                MessageQueue.Instance.Enqueue($"EconomyActor: unhandled message type {message.GetType().Name}.");
                break;
        }
    }

    private async Task HandleReserveCommitAsync(EconomyReserveCommitMessage message)
    {
        // Idempotency fast path: a TxId already processed on this actor is rejected with no side effects.
        if (_committedTxIds.Contains(message.TxId))
        {
            MessageQueue.Instance.Enqueue($"EconomyActor: duplicate TxId '{message.TxId}' rejected (already committed).");
            InvokeResult(message, false, "duplicate transaction");
            return;
        }

        try
        {
            switch (message.Kind)
            {
                case EconomyTxKind.AuctionList:
                    await AuctionListAsync(message).ConfigureAwait(false);
                    break;
                case EconomyTxKind.AuctionBuy:
                    await AuctionBuyAsync(message).ConfigureAwait(false);
                    break;
                case EconomyTxKind.AuctionCancel:
                    await AuctionCancelAsync(message).ConfigureAwait(false);
                    break;
                case EconomyTxKind.SendMail:
                    await SendMailAsync(message).ConfigureAwait(false);
                    break;
                default:
                    RejectUnsupported(message);
                    break;
            }
        }
        catch (Exception ex)
        {
            MessageQueue.Instance.Enqueue(ex);
            RefundReserved(message, $"internal error: {ex.Message}");
            InvokeResult(message, false, $"internal error: {ex.Message}");
        }
    }

    // ---- Transaction handlers ----

    private async Task AuctionListAsync(EconomyReserveCommitMessage message)
    {
        if (message.ReservedItem == null)
        {
            // Nothing was reserved, so there is nothing to refund.
            InvokeResult(message, false, "no item reserved");
            return;
        }

        var seller = Envir.Main.GetCharacterInfo(message.ActorCharacterIndex);
        if (seller == null)
        {
            RefundReserved(message, "seller character not found");
            InvokeResult(message, false, "seller not found");
            return;
        }

        // Thread-safe allocation via Envir's Interlocked-backed helper.
        var auctionId = Envir.Main.AllocateAuctionID();
        var auction = new AuctionInfo
        {
            AuctionID = auctionId,
            Item = message.ReservedItem,
            ConsignmentDate = Envir.Main.Now,
            Price = message.BidOrPrice,
            SellerIndex = seller.Index,
            SellerInfo = seller,
            ItemType = MarketItemType.Consign,
        };

        // Durable commit FIRST (auction row + tx log in one atomic store operation), in-memory afterwards.
        if (!await CommitAuctionAsync(message, auction).ConfigureAwait(false))
        {
            // Duplicate at the durable layer: idempotent reject without side effects.
            InvokeResult(message, false, "duplicate transaction");
            return;
        }

        _committedTxIds.Add(message.TxId);
        Interlocked.Increment(ref _committedTxCount);
        _auctions[auction.AuctionID] = auction;
        Envir.Main.Auctions.AddLast(auction);

        InvokeResult(message, true, "listed");
    }

    private async Task AuctionBuyAsync(EconomyReserveCommitMessage message)
    {
        // Atomic lookup on the single-threaded actor: two simultaneous buyers on different maps
        // can never both win the same auction.
        if (!_auctions.TryGetValue(message.TargetAuctionId, out var auction))
        {
            RefundReserved(message, "auction not found");
            InvokeResult(message, false, "auction not found");
            return;
        }

        var seller = Envir.Main.GetCharacterInfo(auction.SellerIndex);
        if (auction.SellerIndex == message.ActorCharacterIndex || seller == null)
        {
            RefundReserved(message, seller == null ? "seller no longer available" : "cannot buy your own item");
            NotifyPlayer(message.ActorCharacterIndex, new S.MarketFail { Reason = seller == null ? (byte)1 : (byte)6 });
            InvokeResult(message, false, seller == null ? "seller unavailable" : "cannot buy your own item");
            return;
        }

        if (auction.Sold)
        {
            RefundReserved(message, "already sold");
            NotifyPlayer(message.ActorCharacterIndex, new S.MarketFail { Reason = 2 });
            InvokeResult(message, false, "already sold");
            return;
        }

        if (auction.Expired)
        {
            RefundReserved(message, "already expired");
            NotifyPlayer(message.ActorCharacterIndex, new S.MarketFail { Reason = 3 });
            InvokeResult(message, false, "already expired");
            return;
        }

        var price = auction.ItemType == MarketItemType.Auction ? auction.CurrentBid : auction.Price;

        if (message.BidOrPrice < price || message.ReservedGold < price)
        {
            RefundReserved(message, "not enough gold reserved");
            NotifyPlayer(message.ActorCharacterIndex, new S.MarketFail { Reason = 4 });
            InvokeResult(message, false, "not enough gold");
            return;
        }

        var buyer = Envir.Main.GetCharacterInfo(message.ActorCharacterIndex);
        if (buyer == null)
        {
            RefundReserved(message, "buyer character not found");
            InvokeResult(message, false, "buyer not found");
            return;
        }

        // Win the auction: flip the sold flag inside the durable commit, revert in-memory state if it loses.
        var previousBuyerIndex = auction.CurrentBuyerIndex;
        var previousBuyerInfo = auction.CurrentBuyerInfo;
        var previousBid = auction.CurrentBid;
        var wasSold = auction.Sold;

        auction.CurrentBuyerIndex = buyer.Index;
        auction.CurrentBuyerInfo = buyer;
        if (auction.ItemType == MarketItemType.Auction) auction.CurrentBid = Math.Max(auction.CurrentBid, message.BidOrPrice);
        auction.Sold = true;

        if (!await CommitAuctionAsync(message, auction).ConfigureAwait(false))
        {
            auction.Sold = wasSold;
            auction.CurrentBuyerIndex = previousBuyerIndex;
            auction.CurrentBuyerInfo = previousBuyerInfo;
            auction.CurrentBid = previousBid;

            NotifyPlayer(message.ActorCharacterIndex, new S.MarketFail { Reason = 2 });
            InvokeResult(message, false, "duplicate transaction");
            return;
        }

        _committedTxIds.Add(message.TxId);
        Interlocked.Increment(ref _committedTxCount);

        // Deliver: item to the buyer, gold to the seller — both durably by mail.
        await DeliverMailAsync(buyer.Index, seller.Name, $"You have purchased an item from {seller.Name} for {price} gold.", 0, auction.Item, canReply: false).ConfigureAwait(false);
        await DeliverMailAsync(seller.Index, buyer.Name, $"{buyer.Name} has bought your listed item for {price} gold.", price, null, canReply: false).ConfigureAwait(false);

        // Return any surplus reserve (buyer reserved more than the final price).
        if (message.ReservedGold > price)
            RouteRefund(buyer.Index, message.SourceMapIndex, message.TxId, null, message.ReservedGold - price, "auction change");

        NotifyPlayer(buyer.Index, new S.MarketSuccess { Message = "Purchase successful." });
        NotifyPlayer(seller.Index, new S.MarketSuccess { Message = "Your item has been sold." });

        InvokeResult(message, true, "purchased");
    }

    private async Task AuctionCancelAsync(EconomyReserveCommitMessage message)
    {
        if (!_auctions.TryGetValue(message.TargetAuctionId, out var auction))
        {
            RefundReserved(message, "auction not found");
            InvokeResult(message, false, "auction not found");
            return;
        }

        if (auction.SellerIndex != message.ActorCharacterIndex)
        {
            RefundReserved(message, "not your auction");
            InvokeResult(message, false, "not your auction");
            return;
        }

        if (auction.Sold)
        {
            // The item already belongs to the buyer; only return anything the caller reserved.
            RefundReserved(message, "already sold");
            InvokeResult(message, false, "already sold");
            return;
        }

        if (auction.Expired)
        {
            // Already taken down; avoid delivering the item twice.
            RefundReserved(message, "auction already expired");
            InvokeResult(message, false, "auction already expired");
            return;
        }

        var seller = Envir.Main.GetCharacterInfo(auction.SellerIndex);
        if (seller == null)
        {
            RefundReserved(message, "seller character not found");
            InvokeResult(message, false, "seller not found");
            return;
        }

        auction.Expired = true;

        if (!await CommitAuctionAsync(message, auction).ConfigureAwait(false))
        {
            auction.Expired = false;
            InvokeResult(message, false, "duplicate transaction");
            return;
        }

        _committedTxIds.Add(message.TxId);
        Interlocked.Increment(ref _committedTxCount);

        // Return the item (and any reserved gold) to the seller by mail. Prefer the reserved
        // reference; otherwise the live auction item itself (never both — no duplication).
        var itemToReturn = message.ReservedItem ?? auction.Item;
        await DeliverMailAsync(seller.Index, SystemSenderName, "Your auction listing was cancelled. The item has been returned to you.", message.ReservedGold, itemToReturn, canReply: false).ConfigureAwait(false);

        InvokeResult(message, true, "cancelled");
    }

    private async Task SendMailAsync(EconomyReserveCommitMessage message)
    {
        var recipient = Envir.Main.GetCharacterInfo(message.RecipientName ?? string.Empty);
        if (recipient == null)
        {
            RefundReserved(message, "recipient not found");
            InvokeResult(message, false, "recipient not found");
            return;
        }

        var sender = Envir.Main.GetCharacterInfo(message.ActorCharacterIndex);

        // Durable commit FIRST, in-memory delivery afterwards.
        if (_store != null)
        {
            var tx = new EconomyTxRecord(message.TxId, EconomyTxKind.SendMail.ToString(), message.ActorCharacterIndex, "committed", SerializeTx(message));
            if (!await _store.TryCommitEconomyTxAsync(tx).ConfigureAwait(false))
            {
                InvokeResult(message, false, "duplicate transaction");
                return;
            }
        }

        _committedTxIds.Add(message.TxId);
        Interlocked.Increment(ref _committedTxCount);

        await DeliverMailAsync(recipient.Index, sender?.Name ?? "Unknown", message.MessageText ?? string.Empty, message.ReservedGold, message.ReservedItem, canReply: true).ConfigureAwait(false);

        InvokeResult(message, true, "sent");
    }

    private void RejectUnsupported(EconomyReserveCommitMessage message)
    {
        MessageQueue.Instance.Enqueue($"EconomyActor: unsupported transaction kind {message.Kind} (tx '{message.TxId}').");
        RefundReserved(message, "unsupported transaction kind");
        InvokeResult(message, false, "unsupported transaction kind");
    }

    // ---- Persistence helpers ----

    /// <summary>Atomically commits the tx log entry together with the auction upsert. Returns false when the TxId was already committed.</summary>
    private async Task<bool> CommitAuctionAsync(EconomyReserveCommitMessage message, AuctionInfo auction)
    {
        if (_store == null) return true;

        var record = new AuctionRecord(
            auction.AuctionID,
            auction.SellerIndex,
            auction.CurrentBuyerIndex,
            auction.Sold,
            auction.Expired,
            SerializeAuction(auction));

        var tx = new EconomyTxRecord(message.TxId, message.Kind.ToString(), message.ActorCharacterIndex, "committed", SerializeTx(message));

        return await _store.TryCommitEconomyTxAsync(tx, () => _store.UpsertAuctionAsync(record)).ConfigureAwait(false);
    }

    private static byte[] SerializeAuction(AuctionInfo auction)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        auction.Save(writer);
        writer.Flush();
        return stream.ToArray();
    }

    private static byte[] SerializeTx(EconomyReserveCommitMessage message)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(message.Kind.ToString());
        writer.Write(message.ActorCharacterIndex);
        writer.Write(message.SourceMapIndex);
        writer.Write(message.TargetAuctionId);
        writer.Write(message.BidOrPrice);
        writer.Write(message.ReservedGold);
        writer.Write(message.ReservedItem?.UniqueID ?? 0);
        writer.Write(message.RecipientName ?? string.Empty);
        writer.Write(message.MessageText ?? string.Empty);
        writer.Flush();
        return stream.ToArray();
    }

    private async Task PersistCharacterAsync(CharacterInfo info)
    {
        if (_store == null) return;

        var record = new CharacterRecord(
            info.Index,
            info.AccountInfo?.Index ?? 0,
            info.Name,
            info.Deleted,
            info.Level,
            info.CurrentMapIndex,
            info.CurrentLocation.X,
            info.CurrentLocation.Y,
            SerializeCharacter(info));

        await _store.UpsertCharacterAsync(record).ConfigureAwait(false);
    }

    private static byte[] SerializeCharacter(CharacterInfo info)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        info.Save(writer);
        writer.Flush();
        return stream.ToArray();
    }

    // ---- Delivery / refund / notification helpers ----

    /// <summary>
    /// Durable mail delivery into the recipient's inbox. Used by auctions, rollbacks and NPCs.
    /// Persists the dirty recipient when a store is configured, and pokes an online recipient
    /// through their owning map actor.
    /// </summary>
    private async Task DeliverMailAsync(int recipientCharacterIndex, string senderName, string message, uint gold, UserItem? item, bool canReply)
    {
        var recipient = Envir.Main.GetCharacterInfo(recipientCharacterIndex);
        if (recipient == null)
            throw new InvalidOperationException($"EconomyActor: mail recipient {recipientCharacterIndex} does not exist.");

        var mail = new MailInfo(recipient.Index, canReply)
        {
            Sender = senderName,
            Message = message,
            Gold = gold,
        };

        if (item != null)
            mail.Items.Add(item);

        mail.Send(); // adds to the recipient's inbox and flags Player.NewMail for online recipients

        if (_store != null)
        {
            try
            {
                await PersistCharacterAsync(recipient).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                // Mail is already in the in-memory inbox (also covered by periodic account saves);
                // never refund after successful delivery.
                MessageQueue.Instance.Enqueue(ex);
            }
        }

        if (recipient.Player != null)
        {
            var mapIndex = _resolvePlayerMapIndex(recipient.Index);
            if (mapIndex.HasValue)
            {
                _routeToMap(mapIndex.Value, new MapSendPacketToPlayerMessage(
                    recipient.Index,
                    new S.Chat
                    {
                        Message = GameLanguage.ServerTextMap.GetLocalization(ServerTextKeys.NewMail),
                        Type = ChatType.System,
                    }));
            }
        }
    }

    /// <summary>Returns the full reservation (item and/or gold) of a failed transaction, counting it as a rollback.</summary>
    private void RefundReserved(EconomyReserveCommitMessage message, string reason)
    {
        if (message.ReservedItem == null && message.ReservedGold == 0) return; // nothing was reserved

        Interlocked.Increment(ref _rolledBackTxCount);
        RouteRefund(message.ActorCharacterIndex, message.SourceMapIndex, message.TxId, message.ReservedItem, message.ReservedGold, reason);
    }

    /// <summary>
    /// Refund path: originating map first; if the player already changed maps, their current map;
    /// if offline/unroutable, durable mail so the item or gold is NEVER lost.
    /// </summary>
    private void RouteRefund(int characterIndex, int sourceMapIndex, string txId, UserItem? item, uint gold, string reason)
    {
        if (item == null && gold == 0) return;

        if (sourceMapIndex >= 0 && _routeToMap(sourceMapIndex, new MapEconomyRefundMessage(characterIndex, txId, item, gold, reason)))
            return;

        var currentMapIndex = _resolvePlayerMapIndex(characterIndex);
        if (currentMapIndex.HasValue && _routeToMap(currentMapIndex.Value, new MapEconomyRefundMessage(characterIndex, txId, item, gold, reason)))
            return;

        try
        {
            DeliverMailAsync(
                characterIndex,
                SystemSenderName,
                $"An economy transaction was rolled back ({reason}). Your reserved valuables have been returned by mail.",
                gold,
                item,
                canReply: false).GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            MessageQueue.Instance.Enqueue(ex);
            MessageQueue.Instance.Enqueue($"EconomyActor: FAILED to refund character {characterIndex} for tx '{txId}' ({reason}). Manual intervention required.");
        }
    }

    /// <summary>Routes a packet to an online player through their owning map actor.</summary>
    private void NotifyPlayer(int characterIndex, Packet packet)
    {
        var mapIndex = _resolvePlayerMapIndex(characterIndex);
        if (!mapIndex.HasValue) return;

        _routeToMap(mapIndex.Value, new MapSendPacketToPlayerMessage(characterIndex, packet));
    }

    /// <summary>Invokes the caller's result callback, isolating callback exceptions from transaction state.</summary>
    private static void InvokeResult(EconomyReserveCommitMessage message, bool success, string detail)
    {
        try
        {
            message.OnResult?.Invoke(success, detail);
        }
        catch (Exception ex)
        {
            MessageQueue.Instance.Enqueue(ex);
        }
    }

    private void SeedCore(IEnumerable<AuctionInfo> auctions)
    {
        foreach (var auction in auctions)
        {
            if (auction == null || _auctions.ContainsKey(auction.AuctionID)) continue;

            _auctions[auction.AuctionID] = auction;
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;

        _channel.Writer.TryComplete();
        _disposeCts.Cancel();
    }
}
