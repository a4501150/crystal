using Client.Core.State;

namespace Client.Core.Services;

/// <summary>
/// Pure target acquisition: builds sorted candidate lists per
/// <see cref="TargetGroup"/>, tracks the current selection and an optional lock,
/// and auto-clears both when the target disappears, dies or leaves lock range.
/// </summary>
public sealed class TargetSelectorService : ITargetSelector
{
    public TargetGroup ActiveGroup { get; set; } = TargetGroup.Monster;

    public uint? SelectedTargetId { get; private set; }

    public uint? LockedTargetId { get; private set; }

    public bool IsLocked { get; private set; }

    public IReadOnlyList<TargetEntry> GetTargets(WorldState world, PlayerState player, TargetGroup group, int maxRadius = 18)
    {
        var result = new List<TargetEntry>();
        if (world is null || player is null)
            return result;

        foreach (var entity in world.Entities.Values)
        {
            if (entity.ObjectId == player.ObjectId || entity.Dead || entity.Hidden)
                continue;
            if (entity.Kind is EntityKind.Item or EntityKind.Spell or EntityKind.Deco or EntityKind.Npc)
                continue;

            bool isPlayerLike = entity.Kind is EntityKind.Player or EntityKind.Hero;
            if (group == TargetGroup.Monster)
            {
                if (entity.Kind != EntityKind.Monster)
                    continue;
                // Skip friendly player-summoned pets (their master is not hostile).
                if (entity.IsSummonedPet && !IsHostileForMode(player, entity))
                    continue;
            }
            else if (!isPlayerLike)
            {
                continue;
            }

            int distance = player.Location.ChebyshevDistanceTo(entity.Location);
            if (distance > maxRadius)
                continue;

            bool hostile = isPlayerLike ? IsHostileForMode(player, entity) : true;
            bool locked = IsLocked && LockedTargetId == entity.ObjectId;
            result.Add(new TargetEntry(
                entity.ObjectId, entity.Kind, entity.Name, entity.Location,
                distance, entity.PercentHealth, entity.Health, entity.MaxHealth,
                entity.IsBoss, hostile, locked));
        }

        if (group == TargetGroup.Monster)
        {
            result.Sort((a, b) =>
            {
                int compare = b.IsBoss.CompareTo(a.IsBoss); // bosses first
                if (compare != 0) return compare;
                compare = a.Distance.CompareTo(b.Distance);
                if (compare != 0) return compare;
                return a.PercentHealth.CompareTo(b.PercentHealth); // weakest first
            });
        }
        else
        {
            result.Sort((a, b) =>
            {
                int compare = b.IsHostile.CompareTo(a.IsHostile); // hostile first
                if (compare != 0) return compare;
                return a.Distance.CompareTo(b.Distance);
            });
        }

        return result;
    }

    public TargetEntry? SelectTarget(WorldState world, PlayerState player, uint objectId, bool lockIn = false)
    {
        if (world is null || player is null || objectId == 0 || objectId == player.ObjectId ||
            !world.TryGetEntity(objectId, out var entity) || entity is null || entity.Dead || entity.Hidden)
        {
            if (SelectedTargetId == objectId)
                SelectedTargetId = null;
            return null;
        }

        var entry = BuildEntry(player, entity, IsLocked && LockedTargetId == objectId);
        SelectedTargetId = objectId;
        if (lockIn)
        {
            LockedTargetId = objectId;
            IsLocked = true;
            entry = entry with { IsLocked = true };
        }
        return entry;
    }

    public TargetEntry? CycleTarget(WorldState world, PlayerState player, TargetGroup group, int maxRadius = 18)
    {
        ActiveGroup = group;
        var targets = GetTargets(world, player, group, maxRadius);
        if (targets.Count == 0)
        {
            SelectedTargetId = null;
            return null;
        }

        int currentIndex = -1;
        if (SelectedTargetId is uint current)
        {
            for (int i = 0; i < targets.Count; i++)
            {
                if (targets[i].ObjectId == current)
                {
                    currentIndex = i;
                    break;
                }
            }
        }

        TargetEntry next = targets[(currentIndex + 1) % targets.Count];
        SelectedTargetId = next.ObjectId;
        return next;
    }

    public void SetLock(bool locked)
    {
        if (locked)
        {
            if (SelectedTargetId is uint id)
            {
                LockedTargetId = id;
                IsLocked = true;
            }
        }
        else
        {
            IsLocked = false;
            LockedTargetId = null;
        }
    }

    public void ClearTarget()
    {
        SelectedTargetId = null;
        LockedTargetId = null;
        IsLocked = false;
    }

    /// <summary>Auto-releases the selection/lock when the target vanishes, dies or moves out of range.</summary>
    public void Tick(WorldState world, PlayerState player, int maxLockRange = 20)
    {
        if (world is null || player is null)
            return;

        if (LockedTargetId is uint lockId && !IsValidTarget(world, player, lockId, maxLockRange))
        {
            IsLocked = false;
            LockedTargetId = null;
            if (SelectedTargetId == lockId)
                SelectedTargetId = null;
        }

        if (SelectedTargetId is uint selectedId && !IsValidTarget(world, player, selectedId, maxLockRange))
            SelectedTargetId = null;
    }

    private static bool IsValidTarget(WorldState world, PlayerState player, uint objectId, int maxRange)
    {
        return world.TryGetEntity(objectId, out var entity) &&
               entity is not null &&
               !entity.Dead &&
               !entity.Hidden &&
               player.Location.ChebyshevDistanceTo(entity.Location) <= maxRange;
    }

    private static TargetEntry BuildEntry(PlayerState player, EntityModel entity, bool locked)
    {
        bool isPlayerLike = entity.Kind is EntityKind.Player or EntityKind.Hero;
        return new TargetEntry(
            entity.ObjectId,
            entity.Kind,
            entity.Name,
            entity.Location,
            player.Location.ChebyshevDistanceTo(entity.Location),
            entity.PercentHealth,
            entity.Health,
            entity.MaxHealth,
            entity.IsBoss,
            isPlayerLike ? IsHostileForMode(player, entity) : true,
            locked);
    }

    /// <summary>
    /// Whether the given entity may be attacked under the player's attack mode.
    /// Pets are judged by their owner's name where possible (summon names carry
    /// the owner in parentheses).
    /// </summary>
    private static bool IsHostileForMode(PlayerState player, EntityModel entity)
    {
        return player.AttackMode switch
        {
            AttackMode.Peace => false,
            AttackMode.Group => !IsGroupMember(player, entity),
            AttackMode.Guild => !IsSameGuild(player, entity),
            AttackMode.EnemyGuild => !IsSameGuild(player, entity) || IsRedOrBrown(entity),
            AttackMode.RedBrown => IsRedOrBrown(entity),
            _ => true, // AttackMode.All
        };
    }

    private static bool IsGroupMember(PlayerState player, EntityModel entity)
    {
        var members = player.Group.Members;
        if (members.Count == 0)
            return false;
        foreach (string name in CandidateNames(entity))
        {
            if (members.Contains(name))
                return true;
        }
        return false;
    }

    private static bool IsSameGuild(PlayerState player, EntityModel entity)
    {
        string guild = player.GuildName;
        if (string.IsNullOrEmpty(guild))
            return false;
        return string.Equals(entity.GuildName, guild, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Heuristic red/brown (PK) name-colour detection from the stored ARGB.</summary>
    private static bool IsRedOrBrown(EntityModel entity)
    {
        uint argb = entity.NameColorArgb;
        int r = (int)((argb >> 16) & 0xFF);
        int g = (int)((argb >> 8) & 0xFF);
        int b = (int)(argb & 0xFF);
        return r >= 140 && g < r - 40 && b < r - 40;
    }

    private static IEnumerable<string> CandidateNames(EntityModel entity)
    {
        yield return entity.Name;
        string name = entity.Name;
        if (name.Length > 1 && name.EndsWith(")", StringComparison.Ordinal))
        {
            int open = name.LastIndexOf('(', name.Length - 2);
            if (open >= 0 && open + 1 < name.Length - 1)
                yield return name.Substring(open + 1, name.Length - open - 2);
        }
    }
}
