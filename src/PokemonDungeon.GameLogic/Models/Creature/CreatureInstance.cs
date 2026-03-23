namespace Pocklings.GameLogic.Models;

using Pocklings.GameLogic.Services;

/// <summary>
/// Runtime state of a single owned creature.
/// </summary>
public sealed record CreatureInstance
{
    public string InstanceId { get; init; } = string.Empty;
    public string SpeciesId  { get; init; } = string.Empty;
    public string Nickname   { get; init; } = string.Empty;

    public int CurrentHp { get; init; }
    public int MaxHp     { get; init; }

    /// <summary>
    /// Current energy. Depleted when gambits fire; refills by 1 each floor step.
    /// A gambit that would cost more energy than available is skipped this turn.
    /// </summary>
    public int CurrentEnergy { get; init; }
    /// <summary>Maximum energy cap. Set from <see cref="SpeciesDefinition.BaseEnergy"/>.</summary>
    public int MaxEnergy     { get; init; }

    public StatusEffect Status          { get; init; } = StatusEffect.None;
    public int          StatusTurnsLeft { get; init; }

    /// <summary>
    /// Scales this creature's outgoing damage as a percentage of the species formula.
    /// 100 = full damage (default). Set below 100 by <see cref="Data.DungeonGenerator"/>
    /// for early-floor enemies to smooth the difficulty ramp.
    /// </summary>
    public int DamageMultiplierPercent { get; init; } = 100;

    /// <summary>
    /// Single source of truth for this creature's battle behaviour across all phases.
    /// Auto-generated from <see cref="SpeciesDefinition.DefaultGambitIds"/> via
    /// <see cref="BuildDefaultSheet"/>; player creatures may carry a custom sheet.
    /// </summary>
    public RuleSheet RuleSheet { get; init; } = RuleSheet.Empty;

    public bool IsFainted => CurrentHp <= 0;

    public static CreatureInstance CreateFromSpecies(
        string instanceId,
        SpeciesDefinition species,
        IGambitCatalog catalog)
    {
        int maxHp     = Math.Max(1, species.BaseHp);
        int maxEnergy = Math.Max(1, species.BaseEnergy);

        return new CreatureInstance
        {
            InstanceId    = instanceId,
            SpeciesId     = species.Id,
            Nickname      = species.Name,
            CurrentHp     = maxHp,
            MaxHp         = maxHp,
            CurrentEnergy = maxEnergy,
            MaxEnergy     = maxEnergy,
            RuleSheet     = BuildDefaultSheet(species.DefaultGambitIds, catalog),
        };
    }

    /// <summary>
    /// Builds an auto-generated <see cref="RuleSheet"/> from a list of gambit IDs.
    /// Slots are created in descending priority order with <c>Force = false</c> so
    /// each gambit's own condition gate is still respected at runtime.
    /// </summary>
    public static RuleSheet BuildDefaultSheet(IReadOnlyList<string> gambitIds, IGambitCatalog catalog)
    {
        var slots = gambitIds
            .Select(id => catalog.Get(id))
            .Where(g => g.Id != "none")
            .OrderByDescending(g => g.Priority)
            .Select(g => new RuleSlot(RuleCondition.Always, g.Id) { Phase = g.Event, Force = false })
            .ToArray();
        return new RuleSheet("_default", "Default", slots);
    }
}
