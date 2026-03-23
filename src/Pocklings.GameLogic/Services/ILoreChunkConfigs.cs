using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Services;

/// <summary>Read-only lore chunk lookup used by the Book screen.</summary>
public interface ILoreChunkConfigs
{
    IReadOnlyList<LoreChunk> All { get; }
}
