using System;
using System.Collections.Generic;

namespace Shared.Data
{
    public sealed class TitleDefinition
    {
        public string Id { get; init; } = string.Empty;
        public string NameZh { get; init; } = string.Empty;
        public string NameEn { get; init; } = string.Empty;
        public string DescZh { get; init; } = string.Empty;
        public string DescEn { get; init; } = string.Empty;
        public int MinReputation { get; init; }
    }

    /// <summary>
    /// Shared reputation milestone title catalog unlocked organically via monster kills
    /// (with Uncommon/Rare/Elite/Boss bonuses) and quest completions.
    /// </summary>
    public static class TitleCatalog
    {
        public static readonly TitleDefinition[] All =
        {
            new TitleDefinition
            {
                Id = "novice", NameZh = "初出茅庐", NameEn = "Novice Adventurer",
                DescZh = "踏入玛法大陆的起点称号（默认解锁）。", DescEn = "Starting title on the Marfa continent.",
                MinReputation = 0,
            },
            new TitleDefinition
            {
                Id = "bichon", NameZh = "比奇新秀", NameEn = "Bichon Rising Star",
                DescZh = "累计获得 100 点声望解锁。", DescEn = "Unlocked at 100 Reputation.",
                MinReputation = 100,
            },
            new TitleDefinition
            {
                Id = "marfa", NameZh = "玛法勇士", NameEn = "Marfa Warrior",
                DescZh = "累计获得 500 点声望解锁。", DescEn = "Unlocked at 500 Reputation.",
                MinReputation = 500,
            },
            new TitleDefinition
            {
                Id = "woma", NameZh = "沃玛克星", NameEn = "Woma Bane",
                DescZh = "累计获得 1,500 点声望解锁。", DescEn = "Unlocked at 1,500 Reputation.",
                MinReputation = 1500,
            },
            new TitleDefinition
            {
                Id = "crimson", NameZh = "赤月猎手", NameEn = "Crimson Moon Hunter",
                DescZh = "累计获得 4,000 点声望解锁。", DescEn = "Unlocked at 4,000 Reputation.",
                MinReputation = 4000,
            },
            new TitleDefinition
            {
                Id = "slayer", NameZh = "屠龙先驱", NameEn = "Dragon Slayer",
                DescZh = "累计获得 10,000 点声望解锁。", DescEn = "Unlocked at 10,000 Reputation.",
                MinReputation = 10000,
            },
            new TitleDefinition
            {
                Id = "sabuk", NameZh = "沙巴克豪杰", NameEn = "Sabuk Champion",
                DescZh = "累计获得 25,000 点声望解锁。", DescEn = "Unlocked at 25,000 Reputation.",
                MinReputation = 25000,
            },
        };

        public static TitleDefinition Find(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            for (int i = 0; i < All.Length; i++)
            {
                if (string.Equals(All[i].Id, id, StringComparison.OrdinalIgnoreCase))
                    return All[i];
            }
            return null;
        }

        public static bool IsUnlocked(string id, int reputation)
        {
            if (string.IsNullOrEmpty(id)) return true;
            var def = Find(id);
            return def != null && reputation >= def.MinReputation;
        }

        public static List<TitleDefinition> GetUnlocked(int reputation)
        {
            var list = new List<TitleDefinition>();
            for (int i = 0; i < All.Length; i++)
            {
                if (reputation >= All[i].MinReputation)
                    list.Add(All[i]);
            }
            return list;
        }

        public static string GetDisplayName(string id, bool chinese)
        {
            var def = Find(id);
            if (def == null) return string.Empty;
            return chinese ? def.NameZh : def.NameEn;
        }
    }
}
