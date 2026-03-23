namespace Pocklings.GameLogic.Models;

/// <summary>All creatures the player owns (bench + party).</summary>
public sealed record Roster
{
    public IReadOnlyList<CreatureInstance> Creatures { get; init; } = Array.Empty<CreatureInstance>();
}
