using System.Collections.Generic;
using Pocklings.GameLogic.Models;

namespace Pocklings.GodotClient;

/// <summary>
/// Line-of-sight partial using Björn Bergström's "Recursive Shadowcasting".
///
/// Divides the field of view into 8 octants and scans each one outward,
/// recursing whenever a wall boundary is crossed to keep concave corners correct.
///
/// Rules:
///   • Floor / Stairs tiles are transparent — light propagates through them.
///   • Wall tiles are opaque — they are lit themselves (the player can see the
///     wall face) but block any tile behind them.
///   • Out-of-bounds cells are treated as opaque (no crash, just no visibility).
///   • The origin tile is always visible regardless of its type.
/// </summary>
public partial class DungeonWorld3D
{
    // ── Octant transform matrices ─────────────────────────────────────────────
    // Each entry is (xx, xy, yx, yy) which maps octant-local (dx, dy) to
    // world offsets:  worldX = cx + dx*xx + dy*yx
    //                 worldY = cy + dx*xy + dy*yy
    // Derived from the classic RogueBasin multiplier table.
    private static readonly (int xx, int xy, int yx, int yy)[] _octants =
    {
        ( 1,  0,  0,  1),   // 0 E → NE
        ( 0,  1,  1,  0),   // 1 N → NE
        ( 0, -1,  1,  0),   // 2 N → NW
        (-1,  0,  0,  1),   // 3 W → NW
        (-1,  0,  0, -1),   // 4 W → SW
        ( 0, -1, -1,  0),   // 5 S → SW
        ( 0,  1, -1,  0),   // 6 S → SE
        ( 1,  0,  0, -1),   // 7 E → SE
    };

    // ── Public entry point ────────────────────────────────────────────────────

    /// <summary>
    /// Returns the set of tile keys (y * width + x) visible from
    /// <paramref name="origin"/> within <paramref name="radius"/> tiles.
    /// Always includes the origin tile itself.
    /// </summary>
    private static HashSet<int> ComputeVisible(
        DungeonFloorMap map, GridPos origin, int radius)
    {
        int w = map.Width;
        var visible = new HashSet<int>(capacity: (2 * radius + 1) * (2 * radius + 1));

        // Origin is always lit.
        if (origin.X >= 0 && origin.X < map.Width &&
            origin.Y >= 0 && origin.Y < map.Height)
            visible.Add(origin.Y * w + origin.X);

        foreach (var (xx, xy, yx, yy) in _octants)
            ScanOctant(map, visible, origin.X, origin.Y, radius, 1, 1.0f, 0.0f, xx, xy, yx, yy);

        return visible;
    }

    // ── Recursive octant scanner ──────────────────────────────────────────────

    /// <summary>
    /// Scans one octant from <paramref name="startRow"/> outward.
    /// <paramref name="startSlope"/> and <paramref name="endSlope"/> bound the
    /// visible angular window (1.0 = diagonal edge, 0.0 = octant axis).
    /// </summary>
    private static void ScanOctant(
        DungeonFloorMap map,
        HashSet<int>    visible,
        int cx, int cy,
        int radius,
        int startRow,
        float startSlope,
        float endSlope,
        int xx, int xy, int yx, int yy)
    {
        if (startSlope < endSlope) return;

        float r2       = radius * radius;
        int   w        = map.Width;
        float newStart = startSlope;    // shadow-window start after a wall run

        for (int row = startRow; row <= radius + 1; row++)
        {
            float dx      = -(float)row - 1f;  // column sweep start (diagonal edge)
            float dy      = -(float)row;        // depth of this row
            bool  blocked = false;

            while (dx <= 0f)
            {
                dx += 1f;

                // Map to world coordinates via octant transform.
                int mapX = cx + (int)(dx * xx + dy * yx);
                int mapY = cy + (int)(dx * xy + dy * yy);

                // Slopes at the left (more diagonal) and right (less diagonal)
                // edges of this cell. Used to clip against the visible window.
                float lSlope = (dx - 0.5f) / (dy + 0.5f);
                float rSlope = (dx + 0.5f) / (dy - 0.5f);

                if (startSlope < rSlope) continue;  // haven't reached window yet
                if (endSlope   > lSlope) break;     // past the window

                // Mark visible when inside radius and inside map.
                bool inBounds = mapX >= 0 && mapX < map.Width &&
                                mapY >= 0 && mapY < map.Height;

                if (inBounds && dx * dx + dy * dy < r2)
                    visible.Add(mapY * w + mapX);

                // Out-of-bounds cells count as opaque (stone beyond map edge).
                bool isOpaque = !inBounds || map.TileAt(mapX, mapY) == TileType.Wall;

                if (blocked)
                {
                    if (isOpaque)
                    {
                        // Continuing through a wall run — keep sliding newStart right.
                        newStart = rSlope;
                    }
                    else
                    {
                        // Exiting shadow back into open space; restore the window.
                        blocked    = false;
                        startSlope = newStart;
                    }
                }
                else if (isOpaque && row < radius)
                {
                    // Entering a wall: split — recurse for the narrowed window in
                    // the next row, then continue from newStart for the rest of
                    // this octant scan.
                    blocked = true;
                    ScanOctant(map, visible,
                               cx, cy, radius,
                               row + 1, startSlope, lSlope,
                               xx, xy, yx, yy);
                    newStart = rSlope;
                }
            }

            // If the whole row ended in shadow we are done for this octant branch.
            if (blocked) break;
        }
    }
}
