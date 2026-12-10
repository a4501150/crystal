namespace Client.Core.State;

public enum EntityKind
{
    Player = 0,
    Monster = 1,
    Npc = 2,
    Item = 3,
    Spell = 4,
    Deco = 5,
    Hero = 6,
}

public sealed class EntityModel
{
    public uint ObjectId { get; set; }
    public EntityKind Kind { get; set; }
    public string Name { get; set; } = string.Empty;
    public string GuildName { get; set; } = string.Empty;
    public string GuildRankName { get; set; } = string.Empty;
    public uint NameColorArgb { get; set; } = 0xFFFFFFFF;

    public CorePoint Location { get; set; }
    public CorePoint PreviousLocation { get; set; }
    public MirDirection Direction { get; set; }
    public MirAction CurrentAction { get; set; } = MirAction.Standing;
    public long ActionStartMs { get; set; }
    public int ActionDurationMs { get; set; } = 600;

    public bool Dead { get; set; }
    public bool Hidden { get; set; }
    public bool IsPet { get; set; }
    public bool IsBoss { get; set; }
    public byte MonsterAi { get; set; }
    public PoisonType Poison { get; set; }

    public int Health { get; set; }
    public int MaxHealth { get; set; }
    public byte PercentHealth { get; set; } = 100;
    public int Mana { get; set; }
    public int MaxMana { get; set; }
    public ushort Level { get; set; }

    // Visual appearance descriptors (pure numeric IDs — no renderer types)
    public MirClass Class { get; set; }
    public MirGender Gender { get; set; }
    public short Armour { get; set; }
    public short Weapon { get; set; }
    public short WeaponEffect { get; set; }
    public byte Hair { get; set; }
    public byte WingEffect { get; set; }
    public short MountType { get; set; } = -1;
    public bool RidingMount { get; set; }
    public byte Light { get; set; }
    public Monster MonsterImage { get; set; }
    public ushort NpcImage { get; set; }
    public ushort ItemImage { get; set; }
    public Spell SpellType { get; set; }
    public long LastUpdatedMs { get; set; }

    public bool IsSummonedPet => IsPet || Name.EndsWith(")", StringComparison.Ordinal);
}

public sealed record ChatEntry(
    long TimestampMs,
    ChatType Type,
    string Message);

public sealed record DamagePopEvent(
    uint TargetObjectId,
    CorePoint Location,
    int Amount,
    DamageType Type,
    string Text,
    long TimestampMs);

public sealed class NpcDialogState
{
    public bool Open { get; set; }
    public uint NpcObjectId { get; set; }
    public string NpcName { get; set; } = string.Empty;
    public List<string> Lines { get; set; } = new();
    public List<UserItem> Goods { get; set; } = new();
    public float Rate { get; set; } = 1f;
    public PanelType ActivePanel { get; set; } = PanelType.Buy;
    public bool ShowGoods { get; set; }
    public bool ShowStorage { get; set; }
    public bool ShowCraft { get; set; }
    public bool ShowRefine { get; set; }
}

public sealed class TradeState
{
    public bool Open { get; set; }
    public string PartnerName { get; set; } = string.Empty;
    public UserItem?[] MyItems { get; } = new UserItem?[10];
    public UserItem?[] PartnerItems { get; } = new UserItem?[10];
    public uint MyGold { get; set; }
    public uint PartnerGold { get; set; }
    public bool MyLocked { get; set; }
    public bool PartnerLocked { get; set; }
}

public sealed class GroupState
{
    public bool AllowGroup { get; set; }
    public List<string> Members { get; } = new();
    public Dictionary<string, string> MemberMaps { get; } = new(StringComparer.OrdinalIgnoreCase);
    public string? PendingInviteFrom { get; set; }
}

public sealed class GuildState
{
    public string Name { get; set; } = string.Empty;
    public string Notice { get; set; } = string.Empty;
    public byte Level { get; set; }
    public long Experience { get; set; }
    public long MaxExperience { get; set; }
    public uint Gold { get; set; }
    public byte SparePoints { get; set; }
    public int MemberCount { get; set; }
    public int MaxMembers { get; set; }
    public List<GuildRank> Ranks { get; } = new();
    public string? PendingInviteGuild { get; set; }
}

public sealed class MarketState
{
    public bool Open { get; set; }
    public MarketPanelType PanelType { get; set; }
    public List<ClientAuction> Listings { get; } = new();
    public int CurrentPage { get; set; }
    public int PageCount { get; set; }
}

public sealed class ClientBuffState
{
    public BuffType Type { get; set; }
    public string Caster { get; set; } = string.Empty;
    public bool Visible { get; set; }
    public uint ObjectId { get; set; }
    public long ExpireTimeMs { get; set; }
    public bool Infinite { get; set; }
    public bool Paused { get; set; }
    public Stats? Values { get; set; }
}
