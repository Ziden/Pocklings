namespace Pocklings.GameLogic.Models;

/// <summary>Condition type for rule sheet slot evaluation.</summary>
public enum RuleConditionType
{
    /// <summary>Always fires — unconditional.</summary>
    Always,
    /// <summary>Fires when actor HP percentage is strictly below <see cref="RuleCondition.Percent"/>.</summary>
    SelfHpBelowPercent,
    /// <summary>Fires when the current target has any status (or a specific one via <see cref="RuleCondition.StatusFilter"/>).</summary>
    TargetHasStatus,
    /// <summary>Fires when there are more live opponents than live allies on the actor's side.</summary>
    IsOutnumbered,
}

/// <summary>Gate condition placed on a single rule slot.</summary>
public sealed record RuleCondition(
    RuleConditionType Type,
    int Percent = 0,
    StatusEffect? StatusFilter = null)
{
    /// <summary>Convenience singleton for the unconditional case.</summary>
    public static readonly RuleCondition Always = new(RuleConditionType.Always);
}

/// <summary>
/// One entry in a rule sheet: when <see cref="Condition"/> is met for the
/// matching <see cref="Phase"/>, attempt to execute the gambit referenced by
/// <see cref="GambitRef"/>.
/// <para>
/// <see cref="GambitRef"/> may be:
/// <list type="bullet">
///   <item><c>"_damage_any"</c> — first gambit in the creature's sheet with damage effects.</item>
///   <item><c>"_heal_any"</c> — first gambit in the creature's sheet with healing effects.</item>
///   <item><c>"_status_any"</c> — first gambit in the creature's sheet with ApplyStatus effects.</item>
///   <item>Any literal gambit id — resolves to that specific gambit.</item>
/// </list>
/// </para>
/// If the resolved gambit is null (no matching gambit found), this slot is skipped and the
/// next slot is evaluated.
/// </summary>
public sealed record RuleSlot(
    RuleCondition Condition,
    string GambitRef,
    bool Enabled = true)
{
    /// <summary>
    /// Which battle phase this slot applies to.
    /// Defaults to <see cref="GambitEvent.OnAttack"/> so existing JSON without a
    /// <c>"phase"</c> field retains its current behaviour.
    /// </summary>
    public GambitEvent Phase { get; init; } = GambitEvent.OnAttack;

    /// <summary>
    /// When <c>true</c>, the referenced gambit's own event-type and condition gate are
    /// bypassed — the slot's <see cref="Condition"/> is the only gate evaluated.
    /// Set <c>true</c> for player-authored override slots.
    /// Leave <c>false</c> for auto-generated default slots so the gambit's own
    /// condition (e.g. <c>TargetHasStatus</c>) still applies as expected.
    /// </summary>
    public bool Force { get; init; } = true;
}

/// <summary>
/// Ordered list of (phase, condition → gambit) slots that is the single source of truth
/// for a creature's battle behaviour across all event phases.
/// <para>
/// Auto-generated from <c>SpeciesDefinition.DefaultGambitIds</c> for every creature;
/// player-owned creatures can replace it with a custom author-built sheet.
/// </para>
/// </summary>
public sealed record RuleSheet(
    string Id,
    string Name,
    IReadOnlyList<RuleSlot> Slots)
{
    /// <summary>
    /// Singleton empty sheet — non-null default for creatures that carry no gambits.
    /// </summary>
    public static readonly RuleSheet Empty = new("_empty", "Empty", Array.Empty<RuleSlot>());

    /// <summary>
    /// Returns a new sheet with <paramref name="preset"/>'s slots prepended (Force=true)
    /// before this sheet's pool slots (Force=false). The combined sheet is the single
    /// source of truth: preset slots override phase behaviour while pool slots retain
    /// reactive gambits and serve as the pool for meta-ref resolution.
    /// </summary>
    public RuleSheet MergePreset(RuleSheet preset)
    {
        var overrideSlots = preset.Slots.Select(s => s with { Force = true });
        return new RuleSheet(preset.Id, preset.Name, overrideSlots.Concat(Slots).ToArray());
    }
}
