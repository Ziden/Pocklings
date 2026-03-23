using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.GameLogic.Configs;

/// <summary>
/// Cached species config compiled from <see cref="GameDataSheet"/>.
/// </summary>
public sealed class SpeciesCatalog : ISpeciesCatalog
{
    private Dictionary<string, SpeciesDefinition> _byId = new(StringComparer.Ordinal);
    private Dictionary<int, string[]> _tiers = new();
    private IReadOnlyList<FloorBand> _floorBands = Array.Empty<FloorBand>();

    public SpeciesCatalog(GameDataSheet sheet)
    {
        Load(sheet);
    }

    public IReadOnlyList<string> StarterIds { get; private set; } = Array.Empty<string>();

    public void Load(GameDataSheet sheet)
    {
        _byId = sheet.Species.ToDictionary(s => s.Id, StringComparer.Ordinal);
        _tiers = sheet.EnemyTierPools.ToDictionary(kv => kv.Key, kv => kv.Value);
        StarterIds = sheet.StarterIds;
        _floorBands = sheet.FloorBands;
    }

    public (int DamagePct, int HpPct) GetFloorModifiers(int floor)
    {
        foreach (var band in _floorBands)
        {
            if (floor >= band.FirstFloor && floor <= band.LastFloor)
                return (band.DamagePct, band.HpPct);
        }

        return (100, 100);
    }

    public SpeciesDefinition Get(string speciesId)
        => _byId.TryGetValue(speciesId, out var species)
            ? species
            : throw new KeyNotFoundException($"Species '{speciesId}' not found.");

    public bool TryGet(string speciesId, out SpeciesDefinition? species)
        => _byId.TryGetValue(speciesId, out species);

    public IEnumerable<SpeciesDefinition> GetAll() => _byId.Values;

    public IReadOnlyList<string> GetEnemyPoolForTier(int tier)
    {
        if (_tiers.TryGetValue(tier, out var pool)) return pool;

        // Fall back to the highest defined tier.
        int max = _tiers.Count > 0 ? _tiers.Keys.Max() : 0;
        return _tiers.TryGetValue(max, out var last) ? last : Array.Empty<string>();
    }
}