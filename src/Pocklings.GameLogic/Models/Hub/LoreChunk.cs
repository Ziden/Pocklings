namespace Pocklings.GameLogic.Models;

/// <summary>
/// One lore page entry exposed through config catalogs and shown in the Book UI.
/// </summary>
public sealed record LoreChunk(
    string Title,
    string Text);
