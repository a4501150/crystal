using System.Collections.Concurrent;

namespace Client.Core.State;

public interface IMapGrid
{
    int Width { get; }
    int Height { get; }
    bool IsInBounds(int x, int y);
    bool IsWalkable(int x, int y);
}

public sealed class SimpleMapGrid : IMapGrid
{
    private readonly bool[] _walkable;

    public int Width { get; }
    public int Height { get; }

    public SimpleMapGrid(int width, int height, bool defaultWalkable = true)
    {
        Width = Math.Max(1, width);
        Height = Math.Max(1, height);
        _walkable = new bool[Width * Height];
        if (defaultWalkable)
            Array.Fill(_walkable, true);
    }

    public bool IsInBounds(int x, int y) =>
        x >= 0 && y >= 0 && x < Width && y < Height;

    public bool IsWalkable(int x, int y) =>
        IsInBounds(x, y) && _walkable[y * Width + x];

    public void SetWalkable(int x, int y, bool walkable)
    {
        if (IsInBounds(x, y))
            _walkable[y * Width + x] = walkable;
    }
}

public sealed class WorldState
{
    private readonly Dictionary<uint, EntityModel> _entities = new();

    public int MapIndex { get; set; }
    public string MapFileName { get; set; } = string.Empty;
    public string MapTitle { get; set; } = string.Empty;
    public ushort MiniMap { get; set; }
    public ushort BigMap { get; set; }
    public ushort Music { get; set; }
    public LightSetting Lights { get; set; } = LightSetting.Day;
    public byte MapDarkLight { get; set; }
    public WeatherSetting Weather { get; set; }
    public IMapGrid Grid { get; set; } = new SimpleMapGrid(1, 1);

    public IReadOnlyDictionary<uint, EntityModel> Entities => _entities;

    public void ClearEntities() => _entities.Clear();

    public void UpsertEntity(EntityModel entity) => _entities[entity.ObjectId] = entity;

    public bool TryGetEntity(uint objectId, out EntityModel? entity) => _entities.TryGetValue(objectId, out entity);

    public bool RemoveEntity(uint objectId) => _entities.Remove(objectId);

    public IEnumerable<EntityModel> QueryNearby(CorePoint origin, int radius, Func<EntityModel, bool>? predicate = null)
    {
        foreach (var entity in _entities.Values)
        {
            if (entity.Location.ChebyshevDistanceTo(origin) > radius)
                continue;
            if (predicate != null && !predicate(entity))
                continue;
            yield return entity;
        }
    }

    public bool IsCellBlockedByEntity(int x, int y, uint ignoreObjectId = 0)
    {
        foreach (var e in _entities.Values)
        {
            if (e.ObjectId == ignoreObjectId || e.Dead) continue;
            if (e.Kind == EntityKind.Item || e.Kind == EntityKind.Spell || e.Kind == EntityKind.Deco) continue;
            if (e.Location.X == x && e.Location.Y == y) return true;
        }
        return false;
    }
}
