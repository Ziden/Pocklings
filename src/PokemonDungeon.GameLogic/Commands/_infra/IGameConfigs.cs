namespace Pocklings.GameLogic.Commands;

/// <summary>
/// Injectable container for read-only configuration catalogs (e.g. ISpeciesCatalog, IShopCatalog).
///
/// The framework defines this interface; each game registers its own catalogs.
/// Commands read definitions via <c>configs.Get&lt;IShopCatalog&gt;().Get(itemId)</c>
/// instead of calling static singletons, making catalogs swappable in tests.
/// </summary>
public interface IGameConfigs
{
    /// <summary>Returns the registered config catalog of type <typeparamref name="T"/>.</summary>
    T Get<T>() where T : class;
}
