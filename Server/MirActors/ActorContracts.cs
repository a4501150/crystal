#nullable enable
using System.Drawing;
using Server.MirEnvir;
using Server.MirObjects;
using Server.MirNetwork;

namespace Server.MirActors;

public interface IMapMessage { }
public interface ISocialMessage { }
public interface IEconomyMessage { }

public enum MapTransferReason
{
    Portal = 0,
    Teleport = 1,
    NpcMove = 2,
    Recall = 3,
    Respawn = 4,
    Rollback = 5,
}

/// <summary>
/// Ownership-transfer payload handed one-way from Source MapActor to Destination MapActor.
/// While in flight, the player's connection buffers inbound gameplay packets and no map mutates the player.
/// </summary>
public sealed class MapTransferBundle
{
    public required PlayerObject Player { get; init; }
    public required int SourceMapIndex { get; init; }
    public required Point SourceLocation { get; init; }
    public required int TargetMapIndex { get; init; }
    public required Point TargetLocation { get; init; }
    public required MapTransferReason Reason { get; init; }
    public bool RandomizeIfBlocked { get; init; } = true;
    public List<MonsterObject> DetachedPets { get; } = new();
    public HeroObject? DetachedHero { get; set; }
    public Action<bool>? OnCompleted { get; init; }
}

// ---- MapActor messages ----
public sealed record MapConnectionPacketMessage(MirConnection Connection, Packet Packet) : IMapMessage;
public sealed record MapEnterPlayerMessage(PlayerObject Player, Point SpawnLocation, bool InitialEntry) : IMapMessage;
public sealed record MapTransferInMessage(MapTransferBundle Bundle) : IMapMessage;
public sealed record MapTransferRollbackMessage(MapTransferBundle Bundle, string FailureReason) : IMapMessage;
public sealed record MapDisconnectPlayerMessage(PlayerObject Player, bool SaveBeforeRemove) : IMapMessage;
public sealed record MapCallbackMessage(Action<Map> Callback) : IMapMessage;
public sealed record MapEconomyRefundMessage(int CharacterIndex, string TxId, UserItem? Item, uint Gold, string Reason) : IMapMessage;
public sealed record MapGrantBonusExpMessage(int CharacterIndex, uint Amount) : IMapMessage;
public sealed record MapSendPacketToPlayerMessage(int CharacterIndex, Packet Packet) : IMapMessage;

// ---- SocialActor messages ----
public sealed record SocialRegisterPlayerMessage(int CharacterIndex, string Name, string? GuildName, MirConnection Connection, int MapIndex) : ISocialMessage;
public sealed record SocialUnregisterPlayerMessage(int CharacterIndex) : ISocialMessage;
public sealed record SocialUpdatePlayerMapMessage(int CharacterIndex, int MapIndex, string MapTitle) : ISocialMessage;
public sealed record SocialWhisperMessage(int SenderCharIndex, string SenderName, string TargetName, string Text) : ISocialMessage;
public sealed record SocialBroadcastMessage(Packet Packet, int? ExcludeCharacterIndex = null) : ISocialMessage;
public sealed record SocialGuildChatMessage(int GuildIndex, string SenderName, string Text, Packet Packet) : ISocialMessage;
public sealed record SocialGroupChatMessage(IReadOnlyList<int> MemberCharIndices, Packet Packet) : ISocialMessage;
public sealed record SocialGroupMapSyncMessage(IReadOnlyList<int> MemberCharIndices, string MemberName, string MapTitle) : ISocialMessage;
public sealed record SocialCallbackMessage(Action Callback) : ISocialMessage;

// ---- EconomyActor messages ----
public enum EconomyTxKind
{
    AuctionList = 0,
    AuctionBuy = 1,
    AuctionCancel = 2,
    SendMail = 3,
    CollectMail = 4,
    GameshopPurchase = 5,
}

public sealed record EconomyReserveCommitMessage(
    string TxId,
    EconomyTxKind Kind,
    int ActorCharacterIndex,
    int SourceMapIndex,
    UserItem? ReservedItem,
    uint ReservedGold,
    ulong TargetAuctionId,
    uint BidOrPrice,
    string? RecipientName,
    string? MessageText,
    Action<bool, string>? OnResult = null) : IEconomyMessage;

public sealed record EconomyDeliverMailMessage(
    int RecipientCharacterIndex,
    string SenderName,
    string Message,
    uint Gold,
    UserItem? Item) : IEconomyMessage;

public sealed record EconomyCallbackMessage(Action Callback) : IEconomyMessage;
