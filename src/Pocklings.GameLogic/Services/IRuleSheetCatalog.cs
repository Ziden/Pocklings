using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Services;

/// <summary>Lookup for named rule sheets (built-in presets and future player-authored sheets).</summary>
public interface IRuleSheetCatalog
{
    /// <summary>Returns the rule sheet with <paramref name="id"/>, or <c>null</c> if not found.</summary>
    RuleSheet? Get(string id);

    IReadOnlyList<RuleSheet> GetAll();
}
