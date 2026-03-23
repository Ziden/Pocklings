using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Services;

/// <summary>
/// Read-only monster lore lookup used by the Species Catalog UI.
/// </summary>
public interface IMonsterLoreConfigs
{
    IReadOnlyList<MonsterLoreEntry> All { get; }
    bool TryGetByName(string speciesName, out MonsterLoreEntry? entry);
}
