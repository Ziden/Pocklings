using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.GameLogic.Configs;

/// <summary>
/// Immutable shop catalog compiled once from <see cref="GameDataSheet"/>.
/// </summary>
public sealed class ShopCatalog : IShopCatalog
{
    private readonly IReadOnlyList<GameItem> _all;
    private readonly Dictionary<string, GameItem> _byId;

    public ShopCatalog(IReadOnlyList<GameItem> items)
    {
        _all  = items;
        _byId = items.ToDictionary(i => i.Id, StringComparer.Ordinal);
    }

    public IReadOnlyList<GameItem> All => _all;

    public GameItem Get(string id)
        => _byId.TryGetValue(id, out var item)
            ? item
            : throw new KeyNotFoundException($"Shop item '{id}' not found.");
}