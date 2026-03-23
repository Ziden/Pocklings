using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.GameLogic.Configs;

/// <summary>
/// Immutable monster lore catalog loaded from data bundle JSON.
/// </summary>
public sealed class MonsterLoreConfigs : IMonsterLoreConfigs
{
    private readonly IReadOnlyList<MonsterLoreEntry> _all;
    private readonly Dictionary<string, MonsterLoreEntry> _byName;

    public MonsterLoreConfigs(IReadOnlyList<MonsterLoreEntry> entries)
    {
        _all = entries;
        _byName = entries
            .Where(e => !string.IsNullOrWhiteSpace(e.Name))
            .GroupBy(e => NormalizeKey(e.Name))
            .ToDictionary(g => g.Key, g => g.First());
    }

    public IReadOnlyList<MonsterLoreEntry> All => _all;

    public bool TryGetByName(string speciesName, out MonsterLoreEntry? entry)
    {
        if (string.IsNullOrWhiteSpace(speciesName))
        {
            entry = null;
            return false;
        }

        return _byName.TryGetValue(NormalizeKey(speciesName), out entry);
    }

    private static string NormalizeKey(string value)
    {
        Span<char> buffer = stackalloc char[value.Length];
        int write = 0;
        foreach (char c in value)
        {
            if (char.IsLetterOrDigit(c))
                buffer[write++] = char.ToLowerInvariant(c);
        }

        return new string(buffer.Slice(0, write));
    }
}
