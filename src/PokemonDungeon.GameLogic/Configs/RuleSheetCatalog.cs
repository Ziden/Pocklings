using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.GameLogic.Configs;

/// <summary>
/// Catalog of named <see cref="RuleSheet"/> instances compiled from
/// <see cref="GameDataSheet.Presets"/>.
/// </summary>
public sealed class RuleSheetCatalog : IRuleSheetCatalog
{
    private readonly Dictionary<string, RuleSheet> _byId;

    public RuleSheetCatalog(IEnumerable<RuleSheet> sheets)
    {
        _byId = sheets.ToDictionary(s => s.Id, StringComparer.Ordinal);
    }

    public RuleSheet? Get(string id)
        => _byId.TryGetValue(id, out var sheet) ? sheet : null;

    public IReadOnlyList<RuleSheet> GetAll()
        => _byId.Values.ToList();
}
