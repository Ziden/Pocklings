using Pocklings.GameLogic.Core;
using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Battle;

/// <summary>
/// Read-only snapshot of actor/team state passed to <see cref="ITargetSelector.Resolve"/>.
/// </summary>
public sealed class TargetSelectorContext
{
    public required CreatureInstance               Actor              { get; init; }
    public required IReadOnlyList<CreatureInstance> Allies            { get; init; }
    public required int                             ActorIndex        { get; init; }
    public required IReadOnlyList<CreatureInstance> Opponents         { get; init; }
    /// <summary>Pre-computed default target index (e.g. lowest-HP enemy).</summary>
    public required int                             DefaultTargetIndex { get; init; }
    public required DeterministicRng               Rng               { get; init; }
}

/// <summary>
/// Resolved target indices returned by an <see cref="ITargetSelector"/>.
/// Indices are into the lists supplied via <see cref="TargetSelectorContext"/>.
/// </summary>
public sealed record TargetResolution(
    /// <summary>Indices into <see cref="TargetSelectorContext.Opponents"/> (i.e. <see cref="Battle.EffectContext.Working"/>).</summary>
    IReadOnlyList<int> OpponentIndices,
    /// <summary>Indices into <see cref="TargetSelectorContext.Allies"/> (i.e. <see cref="Battle.EffectContext.Allies"/>).</summary>
    IReadOnlyList<int> AllyIndices
)
{
    public static readonly TargetResolution Empty =
        new(Array.Empty<int>(), Array.Empty<int>());
}
