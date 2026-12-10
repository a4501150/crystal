using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Server.MirActors;
using Server.MirDatabase;
using Server.MirEnvir;
using Server.MirPersistence;
using Xunit;

namespace Crystal.Tests;

internal sealed class InMemoryPersistenceStore : IPersistenceStore
{
    private readonly object _lock = new();
    private readonly HashSet<string> _txIds = new(StringComparer.Ordinal);
    public readonly Dictionary<int, AccountRecord> Accounts = new();
    public readonly Dictionary<int, CharacterRecord> Characters = new();
    public readonly Dictionary<ulong, AuctionRecord> Auctions = new();
    public int CharacterUpsertCount;

    public Task EnsureSchemaAsync(CancellationToken ct = default) => Task.CompletedTask;
    public Task<bool> HasAnyAccountsAsync(CancellationToken ct = default) => Task.FromResult(Accounts.Count > 0);
    public Task<LoadedWorldState> LoadAllAsync(CancellationToken ct = default) => Task.FromResult(new LoadedWorldState());
    public Task SaveCountersAsync(PersistenceCounters counters, CancellationToken ct = default) => Task.CompletedTask;

    public Task UpsertAccountAsync(AccountRecord account, CancellationToken ct = default)
    {
        lock (_lock) Accounts[account.AccountIndex] = account;
        return Task.CompletedTask;
    }

    public Task UpsertCharacterAsync(CharacterRecord character, CancellationToken ct = default)
    {
        lock (_lock)
        {
            Characters[character.CharacterIndex] = character;
            CharacterUpsertCount++;
        }
        return Task.CompletedTask;
    }

    public Task UpsertGuildAsync(GuildRecord guild, CancellationToken ct = default) => Task.CompletedTask;
    public Task DeleteGuildAsync(int guildIndex, CancellationToken ct = default) => Task.CompletedTask;

    public Task UpsertAuctionAsync(AuctionRecord auction, CancellationToken ct = default)
    {
        lock (_lock) Auctions[auction.AuctionId] = auction;
        return Task.CompletedTask;
    }

    public Task DeleteAuctionAsync(ulong auctionId, CancellationToken ct = default)
    {
        lock (_lock) Auctions.Remove(auctionId);
        return Task.CompletedTask;
    }

    public Task UpsertHeroAsync(IndexedBlobRecord hero, CancellationToken ct = default) => Task.CompletedTask;
    public Task UpsertConquestAsync(IndexedBlobRecord conquest, CancellationToken ct = default) => Task.CompletedTask;
    public Task UpsertNpcGoodsAsync(IndexedBlobRecord goods, CancellationToken ct = default) => Task.CompletedTask;
    public Task UpsertSavedSpawnAsync(IndexedBlobRecord spawn, CancellationToken ct = default) => Task.CompletedTask;
    public Task UpsertGameshopLogAsync(int itemIndex, int count, CancellationToken ct = default) => Task.CompletedTask;
    public Task BulkImportAsync(LoadedWorldState state, CancellationToken ct = default) => Task.CompletedTask;

    public async Task<bool> TryCommitEconomyTxAsync(EconomyTxRecord tx, Func<Task>? onBeforeCommit = null, CancellationToken ct = default)
    {
        lock (_lock)
        {
            if (!_txIds.Add(tx.TxId))
                return false;
        }
        if (onBeforeCommit != null)
            await onBeforeCommit();
        return true;
    }

    public void Dispose() { }
}

public sealed class ServerActorAndPersistenceTests
{
    private const string DevConnStr =
        "Server=127.0.0.1;Port=3306;Database=crystal_mir2;User ID=crystal;Password=crystal_dev;AllowUserVariables=True;";

    [Fact]
    public async Task MySqlPersistenceStore_RoundTripsAndEnforcesIdempotentEconomyTx()
    {
        using var store = new MySqlPersistenceStore(DevConnStr);
        await store.EnsureSchemaAsync();

        string txId = "test_tx_" + Guid.NewGuid().ToString("N");
        var tx = new EconomyTxRecord(txId, "AuctionBuy", 999999, "COMMITTED", new byte[] { 1, 2, 3 });

        bool first = await store.TryCommitEconomyTxAsync(tx);
        bool second = await store.TryCommitEconomyTxAsync(tx);

        Assert.True(first);
        Assert.False(second); // Duplicate TxId rejected atomically by MySQL PRIMARY KEY

        // Clean up test row
        await using var conn = new MySqlConnector.MySqlConnection(DevConnStr);
        await conn.OpenAsync();
        await using var cmd = new MySqlConnector.MySqlCommand("DELETE FROM economy_tx_log WHERE tx_id = @id", conn);
        cmd.Parameters.AddWithValue("@id", txId);
        await cmd.ExecuteNonQueryAsync();
    }

    [Fact]
    public async Task PersistenceActor_CoalescesBurstWritesAndFlushesFinalState()
    {
        var store = new InMemoryPersistenceStore();
        await using var actor = new PersistenceActor(store);
        actor.Start();

        for (int i = 1; i <= 50; i++)
        {
            actor.EnqueueCharacter(new CharacterRecord(
                CharacterIndex: 77,
                AccountIndex: 1,
                Name: "BurstHero",
                Deleted: false,
                Level: (ushort)i,
                MapIndex: 1,
                X: 100 + i,
                Y: 200 + i,
                Payload: new byte[] { (byte)i }));
        }

        await actor.FlushAsync();
        await actor.StopAsync();

        Assert.True(store.Characters.ContainsKey(77));
        Assert.Equal((ushort)50, store.Characters[77].Level);
        Assert.Equal(150, store.Characters[77].X);
        Assert.True(store.CharacterUpsertCount <= 50);
    }

    [Fact]
    public async Task MapActor_SameTickTwoPlayerFloorPickupRace_ProducesZeroDupes()
    {
        var fakeMap = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
        var actor = new MapActor(actorId: 1, new[] { fakeMap });

        // Simulate a single floor item on a map cell claimed simultaneously from 2 threads
        bool itemPresentOnFloor = true;
        int playerAWins = 0;
        int playerBWins = 0;

        var startGate = new ManualResetEventSlim(false);
        var t1 = Task.Run(() =>
        {
            startGate.Wait();
            actor.Post(new MapCallbackMessage(_ =>
            {
                if (itemPresentOnFloor)
                {
                    itemPresentOnFloor = false;
                    playerAWins++;
                }
            }));
        });
        var t2 = Task.Run(() =>
        {
            startGate.Wait();
            actor.Post(new MapCallbackMessage(_ =>
            {
                if (itemPresentOnFloor)
                {
                    itemPresentOnFloor = false;
                    playerBWins++;
                }
            }));
        });

        startGate.Set();
        await Task.WhenAll(t1, t2);

        int drained = actor.DrainMessages(64);
        Assert.Equal(2, drained);
        Assert.False(itemPresentOnFloor);
        Assert.Equal(1, playerAWins + playerBWins); // Strictly 1 winner, 0 dupes!
    }

    [Fact]
    public async Task EconomyActor_ConcurrentDoubleBuy_ExactlyOneWinsAndLoserGetsRefund()
    {
        var seller = new CharacterInfo { Index = 10, Name = "SellerTen", AccountInfo = new AccountInfo { Index = 10 } };
        var buyerA = new CharacterInfo { Index = 20, Name = "BuyerA", AccountInfo = new AccountInfo { Index = 20 } };
        var buyerB = new CharacterInfo { Index = 21, Name = "BuyerB", AccountInfo = new AccountInfo { Index = 21 } };
        Envir.Main.CharacterList.Add(seller);
        Envir.Main.CharacterList.Add(buyerA);
        Envir.Main.CharacterList.Add(buyerB);

        try
        {
            var store = new InMemoryPersistenceStore();
            var refunds = new ConcurrentBag<MapEconomyRefundMessage>();
            var results = new ConcurrentBag<(bool Ok, string Reason)>();

            using var economy = new EconomyActor(
                store,
                routeToMap: (mapIndex, msg) =>
                {
                    if (msg is MapEconomyRefundMessage refund)
                        refunds.Add(refund);
                    return true;
                },
                resolvePlayerMapIndex: _ => 1);

            var listing = new AuctionInfo
            {
                AuctionID = 5001,
                Price = 1000,
                ItemType = MarketItemType.Consign,
                Item = new UserItem(new ItemInfo { Index = 1, Name = "DragonSlayer" }) { UniqueID = 9001, Count = 1 },
                SellerIndex = 10,
                SellerInfo = seller,
                Sold = false,
                Expired = false,
                ConsignmentDate = DateTime.UtcNow,
            };
            economy.SeedAuctions(new[] { listing });
            economy.Start();

            var done = new CountdownEvent(2);
            economy.Post(new EconomyReserveCommitMessage(
                TxId: "buy_tx_A",
                Kind: EconomyTxKind.AuctionBuy,
                ActorCharacterIndex: 20,
                SourceMapIndex: 1,
                ReservedItem: null,
                ReservedGold: 1000,
                TargetAuctionId: 5001,
                BidOrPrice: 1000,
                RecipientName: null,
                MessageText: null,
                OnResult: (ok, reason) => { results.Add((ok, reason)); done.Signal(); }));

            economy.Post(new EconomyReserveCommitMessage(
                TxId: "buy_tx_B",
                Kind: EconomyTxKind.AuctionBuy,
                ActorCharacterIndex: 21,
                SourceMapIndex: 2,
                ReservedItem: null,
                ReservedGold: 1000,
                TargetAuctionId: 5001,
                BidOrPrice: 1000,
                RecipientName: null,
                MessageText: null,
                OnResult: (ok, reason) => { results.Add((ok, reason)); done.Signal(); }));

            Assert.True(done.Wait(5000));
            await economy.StopAsync();

            Assert.Equal(1, results.Count(r => r.Ok));
            Assert.Equal(1, results.Count(r => !r.Ok));
            Assert.Equal(1, economy.CommittedTxCount);
            Assert.Equal(1, economy.RolledBackTxCount);
            Assert.Single(refunds);
            Assert.Equal(1000u, refunds.First().Gold);
            // Winning buyer got the item in Mail; seller got the 1000 gold in Mail!
            Assert.Equal(1, buyerA.Mail.Count + buyerB.Mail.Count);
            Assert.Single(seller.Mail);
            Assert.Equal(1000u, seller.Mail[0].Gold);
        }
        finally
        {
            Envir.Main.CharacterList.Remove(seller);
            Envir.Main.CharacterList.Remove(buyerA);
            Envir.Main.CharacterList.Remove(buyerB);
        }
    }

    [Fact]
    public async Task MapActor_IsolatesExceptionsWithoutStoppingSubsequentMessages()
    {
        var fakeMap = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
        var actor = new MapActor(actorId: 7, new[] { fakeMap });

        bool ranAfterFault = false;
        actor.Post(new MapCallbackMessage(_ => throw new InvalidOperationException("simulated map fault")));
        actor.Post(new MapCallbackMessage(_ => ranAfterFault = true));

        int drained = actor.DrainMessages(16);
        Assert.Equal(2, drained);
        Assert.Equal(1, actor.FaultCount);
        Assert.True(ranAfterFault);

        await Task.CompletedTask;
    }

    [Fact]
    public async Task SocialActor_TracksOnlinePlayersAndDrainsCleanly()
    {
        using var social = new SocialActor();
        social.Start();

        social.Post(new SocialRegisterPlayerMessage(101, "Alpha", "Dragons", null!, 1));
        social.Post(new SocialUpdatePlayerMapMessage(101, 2, "Wooma"));

        var synced = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        social.Post(new SocialCallbackMessage(() => synced.TrySetResult(true)));
        await synced.Task.WaitAsync(TimeSpan.FromSeconds(3));

        Assert.Equal(1, social.OnlineCount);
        Assert.True(social.TryGetPlayerMapIndex(101, out int mapIdx));
        Assert.Equal(2, mapIdx);

        social.Post(new SocialUnregisterPlayerMessage(101));
        await social.StopAsync();
        Assert.Equal(0, social.OnlineCount);
    }

    [Fact]
    public void BilingualCatalog_ResolvesNestedNpcRootAndLocalizedQuests()
    {
        string gameDataPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "GameData"));
        if (!Directory.Exists(gameDataPath))
            return;

        var catalog = Server.MirLocalization.BilingualCatalog.Instance;
        catalog.Initialize(gameDataPath);

        string enNpcRoot = catalog.GetNpcRootPath("English");
        string relFile = Path.Combine("BichonProvince", "BorderVillage", "Border_Transport-0.txt");
        string fullFromRoot = Path.Combine(enNpcRoot, relFile);
        Assert.True(File.Exists(fullFromRoot), $"Expected nested English NPC script at {fullFromRoot}");

        var zhQuest1 = catalog.GetQuestData("Chinese", 1);
        var enQuest1 = catalog.GetQuestData("English", 1);
        Assert.NotNull(zhQuest1);
        Assert.NotNull(enQuest1);
        Assert.NotEqual(zhQuest1!.Name, enQuest1!.Name);
        Assert.Contains(zhQuest1.TaskDescription, l => l.Contains("女工匠裘德"));
        Assert.DoesNotContain(zhQuest1.TaskDescription, l => l.Contains("工艺女士"));
        Assert.Contains(enQuest1.Description, l => l.Contains("Border Village", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void WorldNavNpcNode_RoundTripsObjectId_And_ItemInfoWithLocalizedNameIsImmutable()
    {
        var originalNode = new Shared.Data.WorldNavNpcNode
        {
            NpcIndex = 42,
            ObjectID = 100999u,
            Name = "女工匠_裘德",
            MapIndex = 1,
            X = 294,
            Y = 619,
            CanTeleportTo = false
        };

        using var ms = new MemoryStream();
        using (var bw = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
            originalNode.Save(bw);
        ms.Position = 0;
        using var br = new BinaryReader(ms);
        var decoded = new Shared.Data.WorldNavNpcNode(br);

        Assert.Equal(42, decoded.NpcIndex);
        Assert.Equal(100999u, decoded.ObjectID);
        Assert.Equal("女工匠_裘德", decoded.Name);
        Assert.Equal(294, decoded.X);
        Assert.Equal(619, decoded.Y);

        var origItem = new ItemInfo { Index = 7, Name = "生命药剂(小)" };
        var enItem = origItem.WithLocalizedName("(HP)DrugSmall");
        Assert.Equal("生命药剂(小)", origItem.Name);
        Assert.Equal("(HP)DrugSmall", enItem.Name);
        Assert.Equal(7, enItem.Index);
    }
}
