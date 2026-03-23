namespace Pocklings.GameLogic.Models;

/// <summary>
/// Applies stat modifiers to dungeon enemies spawned within a floor range.
/// Both multipliers are expressed as integer percentages (100 = no change).
///
/// Example: floors 1–3 at DamagePct=60 means enemies deal 60 % of their
/// calculated damage — useful for a soft tutorial window.
/// </summary>
public sealed record FloorBand(
    int FirstFloor,
    int LastFloor,
    int DamagePct = 100,
    int HpPct     = 100);
