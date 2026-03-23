using Pocklings.GameLogic.Battle;
using Pocklings.GameLogic.Battle.Phases;
using Pocklings.GameLogic.Services;

namespace Pocklings.GameLogic.Battle.Registries;

/// <summary>
/// Dictionary-backed <see cref="ITurnPhaseRegistry"/>.
/// Order is preserved from the constructor sequence.
/// </summary>
public sealed class TurnPhaseRegistry : ITurnPhaseRegistry
{
    public IReadOnlyList<ITurnPhaseHandler> Phases { get; }

    public TurnPhaseRegistry(IEnumerable<ITurnPhaseHandler> phases)
    {
        Phases = phases.ToList();
    }
}

/// <summary>
/// The five built-in phase handlers that replicate the original
/// hardcoded turn loop: TurnStart → LowHp → Attack → AllyHit → Kill.
/// </summary>
public static class BuiltInTurnPhases
{
    public static IReadOnlyList<ITurnPhaseHandler> All { get; } =
    [
        new OnTurnStartPhaseHandler(),
        new OnLowHpPhaseHandler(),
        new OnAttackPhaseHandler(),
        new OnAttackedPhaseHandler(),
        new OnAllyHitPhaseHandler(),
        new OnKillPhaseHandler(),
    ];

    public static TurnPhaseRegistry CreateRegistry() => new(All);
}
