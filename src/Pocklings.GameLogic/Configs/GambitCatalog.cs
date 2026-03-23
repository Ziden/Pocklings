using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.GameLogic.Configs;

/// <summary>
/// Cached gambit config compiled from <see cref="GameDataSheet"/>.
/// </summary>
public sealed class GambitCatalog : IGambitCatalog
{
    private Dictionary<string, GambitDefinition> _byId = new(StringComparer.Ordinal);

    public GambitCatalog(IReadOnlyList<GambitDefinition> gambits)
    {
        Load(gambits);
    }

    public void Load(IReadOnlyList<GambitDefinition> gambits)
    {
        if (gambits.Count == 0)
            throw new InvalidOperationException("Gambit catalog cannot be empty.");

        var mapped = gambits.ToDictionary(g => g.Id, StringComparer.Ordinal);
        if (!mapped.ContainsKey("none"))
            throw new InvalidOperationException("Gambit catalog must contain fallback gambit id 'none'.");

        _byId = mapped;
    }

    public GambitDefinition Get(string gambitId)
        => _byId.TryGetValue(gambitId, out var gambit)
            ? gambit
            : _byId["none"];

    public IEnumerable<GambitDefinition> GetAll() => _byId.Values;
}