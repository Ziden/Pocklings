using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Services;

/// <summary>Species definition and progression lookup.</summary>
public interface ISpeciesCatalog
{
    IReadOnlyList<string> StarterIds { get; }

    bool TryGet(string speciesId, out SpeciesDefinition? species);
    SpeciesDefinition Get(string speciesId);
    IEnumerable<SpeciesDefinition> GetAll();

    IReadOnlyList<string> GetEnemyPoolForTier(int tier);
    (int DamagePct, int HpPct) GetFloorModifiers(int floor);
}
