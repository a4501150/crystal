namespace Client.Core.State;

public sealed class PlayerState
{
    public uint ObjectId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string GuildName { get; set; } = string.Empty;
    public string GuildRank { get; set; } = string.Empty;
    public MirClass Class { get; set; }
    public MirGender Gender { get; set; }
    public byte Hair { get; set; }
    public ushort Level { get; set; }

    public CorePoint Location { get; set; }
    public CorePoint PreviousLocation { get; set; }
    public MirDirection Direction { get; set; }
    public MirAction CurrentAction { get; set; } = MirAction.Standing;
    public long ActionStartMs { get; set; }
    public int ActionDurationMs { get; set; } = 600;
    public short Armour { get; set; }
    public short Weapon { get; set; } = -1;
    public short WeaponEffect { get; set; }
    public byte WingEffect { get; set; }
    public short MountType { get; set; } = -1;
    public bool RidingMount { get; set; }
    public byte Light { get; set; } = 3;
    public bool Dead { get; set; }

    public int HP { get; set; }
    public int MaxHP { get; set; }
    public int MP { get; set; }
    public int MaxMP { get; set; }
    public long Experience { get; set; }
    public long MaxExperience { get; set; }

    public uint Gold { get; set; }
    public uint Credit { get; set; }

    public BaseStats? CoreStats { get; set; }
    public Stats Stats { get; set; } = new();
    public AttackMode AttackMode { get; set; } = AttackMode.Peace;
    public PetMode PetMode { get; set; } = PetMode.Both;

    public UserItem?[] Inventory { get; set; } = new UserItem?[46];
    public UserItem?[] Equipment { get; set; } = new UserItem?[14];
    public UserItem?[] Belt { get; set; } = new UserItem?[6];
    public UserItem?[] QuestInventory { get; set; } = new UserItem?[40];
    public UserItem?[] Storage { get; set; } = new UserItem?[80];

    public List<ClientMagic> Magics { get; } = new();
    public List<ClientQuestProgress> CurrentQuests { get; } = new();
    public List<int> CompletedQuests { get; } = new();
    public List<int> TrackedQuests { get; } = new();
    public List<ClientBuffState> Buffs { get; } = new();
    public List<ClientMail> Mail { get; } = new();
    public List<ClientFriend> Friends { get; } = new();
    public List<SelectInfo> Characters { get; } = new();

    public NpcDialogState NpcDialog { get; } = new();
    public TradeState Trade { get; } = new();
    public GroupState Group { get; } = new();
    public GuildState Guild { get; } = new();
    public MarketState Market { get; } = new();

    public ClientMagic? FindMagic(Spell spell) => Magics.FirstOrDefault(m => m.Spell == spell);

    public UserItem? FindItemByUniqueId(ulong uniqueId, out MirGridType grid, out int slot)
    {
        for (int i = 0; i < Inventory.Length; i++)
            if (Inventory[i]?.UniqueID == uniqueId) { grid = MirGridType.Inventory; slot = i; return Inventory[i]; }
        for (int i = 0; i < Equipment.Length; i++)
            if (Equipment[i]?.UniqueID == uniqueId) { grid = MirGridType.Equipment; slot = i; return Equipment[i]; }
        for (int i = 0; i < Belt.Length; i++)
            if (Belt[i]?.UniqueID == uniqueId) { grid = MirGridType.Inventory; slot = i; return Belt[i]; }
        for (int i = 0; i < Storage.Length; i++)
            if (Storage[i]?.UniqueID == uniqueId) { grid = MirGridType.Storage; slot = i; return Storage[i]; }
        grid = MirGridType.None;
        slot = -1;
        return null;
    }

    public void RefreshStats()
    {
        var baseStats = CoreStats ?? new BaseStats(Class);
        var stats = new Stats();

        foreach (var stat in baseStats.Stats)
            stats[stat.Type] = stat.Calculate(Class, Level);

        if (Equipment != null)
        {
            for (int i = 0; i < Equipment.Length; i++)
            {
                var item = Equipment[i];
                if (item == null || item.Info == null) continue;
                if (item.CurrentDura <= 0 && item.Info.Durability > 0) continue;
                stats.Add(item.Info.Stats);
                if (item.AddedStats != null)
                    stats.Add(item.AddedStats);
            }
        }

        for (int i = 0; i < Buffs.Count; i++)
        {
            var buff = Buffs[i];
            if (buff == null || buff.Paused || buff.Values == null) continue;
            stats.Add(buff.Values);
        }

        int hpRate = stats[Stat.HPRatePercent];
        if (hpRate != 0)
            stats[Stat.HP] += (stats[Stat.HP] * hpRate) / 100;
        int mpRate = stats[Stat.MPRatePercent];
        if (mpRate != 0)
            stats[Stat.MP] += (stats[Stat.MP] * mpRate) / 100;

        stats[Stat.HP] = Math.Max(1, stats[Stat.HP]);
        stats[Stat.MP] = Math.Max(0, stats[Stat.MP]);

        Stats = stats;
        MaxHP = Math.Max(stats[Stat.HP], HP);
        MaxMP = Math.Max(stats[Stat.MP], MP);
    }

    public void ResetForCharacterEntry()
    {
        Dead = false;
        CoreStats = null;
        Stats = new Stats();
        MaxHP = 0;
        MaxMP = 0;
        Magics.Clear();
        CurrentQuests.Clear();
        CompletedQuests.Clear();
        Buffs.Clear();
        NpcDialog.Open = false;
        NpcDialog.Lines.Clear();
        NpcDialog.Goods.Clear();
        Trade.Open = false;
        Market.Open = false;
        Array.Clear(Inventory);
        Array.Clear(Equipment);
        Array.Clear(Belt);
        Array.Clear(QuestInventory);
    }
}
