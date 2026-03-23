using Godot;
using Pocklings.GameLogic.Models;
using System;
using System.Collections.Generic;

namespace Pocklings.GodotClient;

/// <summary>
/// Small overhead minimap drawn as a 2-D overlay in the dungeon screen corner.
/// Call <see cref="UpdateMap"/> each time the floor state changes.
///
/// Two tile states:
///   Discovered  — ever been in the player's LOS  → full colour
///   Never seen  — not in discovered set           → not drawn (black background)
/// </summary>
public partial class DungeonMinimap : Control
{
    private const float MaxDisplaySize = 160f;   // max width/height in pixels

    private DungeonFloorMap?   _map;
    private IReadOnlySet<int>? _discovered;  // keys = y * mapWidth + x  (permanent)
    private IReadOnlySet<int>? _visible;     // keys visible this step (for enemy dots)
    private float             _ts = 4f;     // pixel size of one tile

    // ── Public API ────────────────────────────────────────────────────────────

    public void UpdateMap(DungeonFloorMap map, IReadOnlySet<int> discovered, IReadOnlySet<int> visible)
    {
        _map        = map;
        _discovered = discovered;
        _visible    = visible;
        if (map.Width > 0 && map.Height > 0)
        {
            _ts = MathF.Floor(MathF.Min(MaxDisplaySize / map.Width,
                                         MaxDisplaySize / map.Height));
            _ts = MathF.Max(2f, _ts);
            CustomMinimumSize = new Vector2(map.Width * _ts, map.Height * _ts);
        }
        QueueRedraw();
    }

    // ── Drawing ───────────────────────────────────────────────────────────────

    public override void _Draw()
    {
        if (_map == null) return;

        var player = _map.GetPrimaryPlayerPos();
        int mw     = _map.Width;
        var size   = new Vector2(MathF.Ceiling(mw * _ts),
                                  MathF.Ceiling(_map.Height * _ts));

        // Dark background behind the whole map area
        DrawRect(new Rect2(Vector2.Zero, size), new Color(0f, 0f, 0f, 0.80f));

        for (int y = 0; y < _map.Height; y++)
        for (int x = 0; x < _map.Width;  x++)
        {
            int key = y * mw + x;
            if (!(_discovered?.Contains(key) ?? false)) continue;  // never seen — stay black

            // Base tile colour — full brightness once discovered (no dim state)
            Color col = _map.TileAt(x, y) switch
            {
                TileType.Wall   => new Color(0.20f, 0.35f, 0.18f),  // dark green hedge
                TileType.Stairs => new Color(0.95f, 0.85f, 0.20f),  // yellow
                _               => new Color(0.55f, 0.75f, 0.42f),  // light floor
            };

            DrawRect(new Rect2(x * _ts, y * _ts, _ts - 0.5f, _ts - 0.5f), col);
        }

        // Enemies only shown when their tile is in the current LOS
        foreach (var enemyId in _map.EnemyInstanceIds)
        {
            if (!_map.TryGetEntityPosition(enemyId, out var enemyPos))
                continue;
            int eKey = enemyPos.Y * mw + enemyPos.X;
            if (_visible?.Contains(eKey) ?? false)
                DrawRect(new Rect2(enemyPos.X * _ts, enemyPos.Y * _ts,
                                    _ts - 0.5f,    _ts - 0.5f),
                          new Color(0.9f, 0.2f, 0.2f));
        }

        // Player dot (always on top)
        DrawRect(new Rect2(player.X * _ts, player.Y * _ts, _ts - 0.5f, _ts - 0.5f),
                  Colors.White);
    }
}
