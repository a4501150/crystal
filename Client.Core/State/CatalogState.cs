using Shared.Data;

namespace Client.Core.State;

public sealed class CatalogState
{
    public Dictionary<int, ItemInfo> Items { get; } = new();
    public Dictionary<int, ClientMonsterInfo> Monsters { get; } = new();
    public Dictionary<int, ClientNPCInfo> Npcs { get; } = new();
    public Dictionary<int, ClientQuestInfo> Quests { get; } = new();
    public Dictionary<int, ClientRecipeInfo> Recipes { get; } = new();
    public Dictionary<int, ClientMapInfo> Maps { get; } = new();
    public Dictionary<int, GameShopItem> GameShop { get; } = new();
    public WorldNavGraphData WorldNavGraph { get; set; } = new();

    public void BindItemInfo(UserItem? item)
    {
        if (item == null) return;
        if (Items.TryGetValue(item.ItemIndex, out var info))
            item.Info = info;
    }

    public void BindItemInfos(UserItem?[] items)
    {
        for (int i = 0; i < items.Length; i++)
            BindItemInfo(items[i]);
    }

    public void ApplyLocalizedCatalogRefresh(ServerPackets.LocalizedCatalogRefresh refresh)
    {
        foreach (var kv in refresh.ItemNames)
        {
            if (Items.TryGetValue(kv.Key, out var item))
                item.Name = kv.Value;
        }

        foreach (var kv in refresh.QuestTitles)
        {
            if (Quests.TryGetValue(kv.Key, out var quest))
                quest.Name = kv.Value;
        }
    }
}
