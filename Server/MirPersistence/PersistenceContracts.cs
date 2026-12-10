#nullable enable
namespace Server.MirPersistence;

public sealed record PersistenceCounters(
    int NextAccountID,
    int NextCharacterID,
    ulong NextUserItemID,
    ulong NextAuctionID,
    ulong NextMailID,
    int NextGuildID,
    int NextHeroID);

public sealed record AccountRecord(
    int AccountIndex,
    string AccountId,
    bool Banned,
    uint Gold,
    uint Credit,
    byte[] Payload);

public sealed record CharacterRecord(
    int CharacterIndex,
    int AccountIndex,
    string Name,
    bool Deleted,
    ushort Level,
    int MapIndex,
    int X,
    int Y,
    byte[] Payload);

public sealed record GuildRecord(
    int GuildIndex,
    string Name,
    byte[] Payload);

public sealed record AuctionRecord(
    ulong AuctionId,
    int SellerIndex,
    int BuyerIndex,
    bool Sold,
    bool Expired,
    byte[] Payload);

public sealed record IndexedBlobRecord(
    int Index,
    byte[] Payload);

public sealed record EconomyTxRecord(
    string TxId,
    string Kind,
    int ActorCharacterIndex,
    string Status,
    byte[] Payload);

public sealed class LoadedWorldState
{
    public PersistenceCounters Counters { get; set; } = new(0, 0, 0, 0, 0, 0, 0);
    public List<AccountRecord> Accounts { get; } = new();
    public List<CharacterRecord> Characters { get; } = new();
    public List<GuildRecord> Guilds { get; } = new();
    public List<AuctionRecord> Auctions { get; } = new();
    public List<IndexedBlobRecord> Heroes { get; } = new();
    public List<IndexedBlobRecord> Conquests { get; } = new();
    public List<IndexedBlobRecord> NpcGoods { get; } = new();
    public List<IndexedBlobRecord> SavedSpawns { get; } = new();
    public Dictionary<int, int> GameshopLog { get; } = new();
}

public interface IPersistenceStore : IDisposable
{
    Task EnsureSchemaAsync(CancellationToken ct = default);
    Task<bool> HasAnyAccountsAsync(CancellationToken ct = default);
    Task<LoadedWorldState> LoadAllAsync(CancellationToken ct = default);
    Task SaveCountersAsync(PersistenceCounters counters, CancellationToken ct = default);
    Task UpsertAccountAsync(AccountRecord account, CancellationToken ct = default);
    Task UpsertCharacterAsync(CharacterRecord character, CancellationToken ct = default);
    Task UpsertGuildAsync(GuildRecord guild, CancellationToken ct = default);
    Task DeleteGuildAsync(int guildIndex, CancellationToken ct = default);
    Task UpsertAuctionAsync(AuctionRecord auction, CancellationToken ct = default);
    Task DeleteAuctionAsync(ulong auctionId, CancellationToken ct = default);
    Task UpsertHeroAsync(IndexedBlobRecord hero, CancellationToken ct = default);
    Task UpsertConquestAsync(IndexedBlobRecord conquest, CancellationToken ct = default);
    Task UpsertNpcGoodsAsync(IndexedBlobRecord goods, CancellationToken ct = default);
    Task UpsertSavedSpawnAsync(IndexedBlobRecord spawn, CancellationToken ct = default);
    Task UpsertGameshopLogAsync(int itemIndex, int count, CancellationToken ct = default);
    Task BulkImportAsync(LoadedWorldState state, CancellationToken ct = default);

    /// <summary>
    /// Atomically commits an economy transaction keyed by TxId (idempotent: returns false if TxId already committed).
    /// </summary>
    Task<bool> TryCommitEconomyTxAsync(EconomyTxRecord tx, Func<Task>? onBeforeCommit = null, CancellationToken ct = default);
}
