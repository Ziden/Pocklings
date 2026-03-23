namespace Pocklings.GameLogic.Models;

/// <summary>
/// Battle events that can trigger gambits.
/// </summary>
public enum GambitEvent
{
    OnTurnStart,
    OnAttack,
    /// <summary>Fires on the creature that was just attacked (hit by a damage effect).</summary>
    OnAttacked,
    OnMove,
    OnAllyHit,
    OnKill,
    OnLowHp
}

/// <summary>
/// Optional condition gate for gambit execution.
/// </summary>
public enum GambitConditionType
{
    Always,
    SelfHpBelowPercent,
    /// <summary>Fires only when the current target already has the given status.</summary>
    TargetHasStatus,
    /// <summary>Fires when Manhattan distance to target is ≤ <see cref="GambitCondition.Percent"/>.</summary>
    EnemyNear,
    /// <summary>Fires when Manhattan distance to target is ≥ <see cref="GambitCondition.Percent"/>.</summary>
    EnemyFar,
    /// <summary>Fires when Manhattan distance to target is exactly <see cref="GambitCondition.Percent"/>.</summary>
    EnemyAtDistance
}

/// <summary>
/// Combinator for multi-clause condition groups.
/// <list type="bullet">
///   <item><term>All</term><description>Every clause must pass (logical AND). Empty ⇒ true.</description></item>
///   <item><term>Any</term><description>At least one clause must pass (logical OR). Empty ⇒ false.</description></item>
///   <item><term>None</term><description>No clause may pass (logical NOR / negation of Any). Empty ⇒ true.</description></item>
/// </list>
/// </summary>
public enum ConditionCombinator { All, Any, None }

/// <summary>
/// Condition metadata for a single-clause gambit gate.
/// </summary>
public sealed record GambitCondition(
    GambitConditionType Type,
    int Percent = 100,
    StatusEffect? StatusFilter = null
);

/// <summary>
/// A composite gambit condition that evaluates multiple <see cref="GambitCondition"/>
/// clauses with a logical combinator.
/// When present on a <see cref="GambitDefinition"/>, this takes priority over the
/// legacy single-clause <c>Condition</c> field.
/// </summary>
public sealed record ConditionGroup(
    ConditionCombinator Combinator,
    IReadOnlyList<GambitCondition> Clauses
)
{
    /// <summary>Singleton that always passes (All combinator, no clauses).</summary>
    public static readonly ConditionGroup Always =
        new(ConditionCombinator.All, Array.Empty<GambitCondition>());
};

/// <summary>
/// Effect target scope.
/// </summary>
public enum GambitEffectTarget
{
    /// <summary>The acting creature itself.</summary>
    Self,
    /// <summary>Best live opponent (default: lowest-HP enemy).</summary>
    Target,
    /// <summary>All live opponents.</summary>
    AllOpponents,
    /// <summary>All allies (including the actor).</summary>
    AllAllies,
    /// <summary>The ally with the lowest HP ratio.</summary>
    LowestHpAlly,
    /// <summary>A random live opponent.</summary>
    RandomEnemy,
    /// <summary>The live opponent with the highest HP.</summary>
    HighestHpEnemy,
}

/// <summary>
/// Effect primitives supported by the battle engine.
/// </summary>
public enum GambitEffectType
{
    DamageFlat,
    ApplyStatus,
    HealFlat,
    /// <summary>Heal a percentage of the actor's max HP.</summary>
    HealPercent,
    /// <summary>Push the target 1 tile away from the actor.</summary>
    Knockback,
    /// <summary>Pull the target 1 tile closer to the actor.</summary>
    Pull,
    /// <summary>Move the actor 1 tile toward the target.</summary>
    MoveToward,
    /// <summary>Move the actor to maintain exactly <see cref="GambitEffect.Value"/> tiles from the target.</summary>
    MaintainDistance
}

/// <summary>
/// One effect action in a gambit.
/// </summary>
public sealed record GambitEffect(
    GambitEffectType Type,
    GambitEffectTarget Target = GambitEffectTarget.Target,
    int Value = 0,
    StatusEffect? Status = null,
    int ChancePercent = 100,
    /// <summary>
    /// Open-ended key/value bag for effect-type-specific parameters that do not
    /// fit the standard fields (e.g. <c>"SpeciesId"</c> for a summon effect,
    /// <c>"Stages"</c> for a stat-change effect).
    /// Deserialized from JSON as an optional <c>"params"</c> object.
    /// </summary>
    IReadOnlyDictionary<string, string>? Params = null
);

/// <summary>
/// Declarative event-to-effects rule with user-facing metadata.
/// </summary>
public sealed record GambitDefinition(
    string Id,
    string Name,
    string Description,
    GambitEvent Event,
    GambitCondition Condition,
    IReadOnlyList<GambitEffect> Effects)
{
    /// <summary>
    /// Evaluation order within an event phase. Higher = evaluated first.
    /// Conditional gambits (e.g. burn_chase) should have higher priority than their
    /// unconditional fallback so they gate it instead of stacking on top of it.
    /// Default: 0.
    /// </summary>
    public int Priority { get; init; } = 0;

    /// <summary>
    /// When <c>true</c>, if this gambit produces any effect the chain stops —
    /// no further gambits for this event phase are evaluated.
    /// Analogous to <c>event.stopPropagation()</c> in a DOM event bus.
    /// Default: <c>false</c>.
    /// </summary>
    public bool Exclusive { get; init; } = false;

    /// <summary>
    /// Composite condition group. When non-null, this takes priority over the
    /// legacy single-clause <see cref="Condition"/> field.
    /// Allows expressing multi-clause gates such as
    /// "HP below 50 % AND target is burning" (All)
    /// or "HP below 25 % OR target is corroded" (Any).
    /// </summary>
    public ConditionGroup? ConditionGroup { get; init; } = null;

    /// <summary>
    /// How much energy the actor spends when this gambit fires.
    /// If the actor has fewer than <see cref="EnergyCost"/> energy the gambit is
    /// skipped for this turn (the next eligible gambit in the rule sheet is tried).
    /// Default 1. Set to 0 for passive/free gambits (status ticks, etc.).
    /// </summary>
    public int EnergyCost { get; init; } = 1;
}
