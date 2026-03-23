namespace Pocklings.GameLogic.Models;

/// <summary>
/// 1 leader + 3 followers party (4 slots total).
/// Slot 0 = leader (player-controlled, front).
/// Slots 1-3 = followers (AI-controlled, back row).
/// All alive members fight together in dungeon combat.
/// </summary>
public sealed record Party
{
    public const int TotalSlots    = 4;
    public const int LeaderSlot    = 0;
    public const int FollowerCount = 3;

    // Primary storage
    /// <summary>4-slot party (leader + 3 followers). null = empty. Serialized as-is.</summary>
    public IReadOnlyList<CreatureInstance?> Grid { get; init; } =
        new CreatureInstance?[TotalSlots];

    // Derived views
    /// <summary>All non-null members in slot order.</summary>
    public IReadOnlyList<CreatureInstance> Members =>
        Grid.Where(c => c != null).Select(c => c!).ToList();

    public bool IsWiped => Members.All(c => c.IsFainted);

    public CreatureInstance? FirstAlive => Members.FirstOrDefault(c => !c.IsFainted);

    /// <summary>All alive party members (leader + followers all fight together).</summary>
    public IReadOnlyList<CreatureInstance> ActiveFighters =>
        Members.Where(c => !c.IsFainted).ToList();

    // Slot helpers
    public CreatureInstance? GetSlot(int slotIndex) => Grid[slotIndex];

    /// <summary>Return a new Party with one slot updated.</summary>
    public Party WithSlot(int slotIndex, CreatureInstance? creature)
    {
        var g = Grid.ToArray();
        g[slotIndex] = creature;
        return this with { Grid = g };
    }

    /// <summary>
    /// Return a new Party where every member matched by InstanceId is replaced
    /// with its updated version. Grid positions are preserved.
    /// </summary>
    public Party WithMembers(IReadOnlyList<CreatureInstance> updated)
    {
        var map = updated.ToDictionary(c => c.InstanceId);
        var g   = Grid
            .Select(c => c != null && map.TryGetValue(c.InstanceId, out var u) ? u : c)
            .ToArray();
        return this with { Grid = g };
    }

    // Factory helpers
    /// <summary>Place members into sequential grid slots starting at 0.</summary>
    public static Party FromMembers(IReadOnlyList<CreatureInstance> members)
    {
        var g = new CreatureInstance?[TotalSlots];
        for (int i = 0; i < Math.Min(members.Count, TotalSlots); i++)
            g[i] = members[i];
        return new Party { Grid = g };
    }
}
