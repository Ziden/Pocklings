using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Services;

/// <summary>
/// Look up authored <see cref="FloorPreset"/> definitions by floor number.
/// Registered in <see cref="PocklingGameConfigs"/> so any
/// <see cref="IGameConfigs.Get{T}"/> caller can fetch it.
/// </summary>
public interface IFloorPresetCatalog
{
    /// <summary>
    /// Returns <c>true</c> and sets <paramref name="preset"/> when an authored
    /// layout exists for <paramref name="floor"/>. Returns <c>false</c> for
    /// purely procedural floors.
    /// </summary>
    bool TryGet(int floor, out FloorPreset? preset);
}
