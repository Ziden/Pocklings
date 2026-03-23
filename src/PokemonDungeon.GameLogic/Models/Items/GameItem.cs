namespace Pocklings.GameLogic.Models;

/// <summary>
/// Unified, data-driven definition of an interactive game item that can appear
/// either on dungeon floors or in the hub shop.
///
/// Floor drops typically have <see cref="Cost"/> == 0. Shop entries carry a
/// positive <see cref="Cost"/> and are surfaced through <see cref="Services.IShopCatalog"/>.
/// </summary>
/// <param name="Id">Unique string key, e.g. <c>"Potion"</c> or <c>"HealingHerb"</c>.</param>
/// <param name="Name">Short display name shown in the UI.</param>
/// <param name="Description">Effect description used in button labels.</param>
/// <param name="Meta">
/// Polymorphic behaviour payload; determines what happens when the item
/// is picked up or purchased. See <see cref="ItemMeta"/> subtypes.
/// </param>
/// <param name="Cost">Gold cost. 0 for free floor drops.</param>
public sealed record GameItem(
    string   Id,
    string   Name,
    string   Description,
    ItemMeta Meta,
    int      Cost = 0);
