using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.GameLogic.Configs;

/// <summary>
/// Immutable lore catalog loaded from data bundle JSON.
/// </summary>
public sealed class LoreChunkConfigs : ILoreChunkConfigs
{
    private readonly IReadOnlyList<LoreChunk> _all;

    public LoreChunkConfigs(IReadOnlyList<LoreChunk> entries)
    {
        _all = entries;
    }

    public IReadOnlyList<LoreChunk> All => _all;
}
