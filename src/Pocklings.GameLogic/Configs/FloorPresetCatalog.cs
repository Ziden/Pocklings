using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.GameLogic.Configs;

/// <summary>
/// Dictionary-backed implementation of <see cref="IFloorPresetCatalog"/>.
/// Populated from <see cref="BuiltInFloorPresetData.Definitions"/> at startup.
/// </summary>
public sealed class FloorPresetCatalog : IFloorPresetCatalog
{
    private readonly IReadOnlyDictionary<int, FloorPreset> _presets;

    public FloorPresetCatalog(IEnumerable<FloorPreset> presets)
        => _presets = presets.ToDictionary(p => p.Floor);

    public bool TryGet(int floor, out FloorPreset? preset)
    {
        var found = _presets.TryGetValue(floor, out var p);
        preset = p;
        return found;
    }
}
