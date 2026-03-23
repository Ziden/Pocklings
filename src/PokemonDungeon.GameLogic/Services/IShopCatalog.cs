using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Services;

/// <summary>Shop item definition lookup.</summary>
public interface IShopCatalog
{
    IReadOnlyList<GameItem> All { get; }
    GameItem Get(string id);
}
