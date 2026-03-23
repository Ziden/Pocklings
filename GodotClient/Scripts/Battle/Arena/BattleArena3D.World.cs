using Godot;

namespace Pocklings.GodotClient;

/// <summary>
/// World-building partial: environment sky, arena floor/grid, and perimeter scenery.
/// Nothing in here touches tokens, HUD, or animations.
/// </summary>
public partial class BattleArena3D
{
    // ── Sky / environment ─────────────────────────────────────────────────────
    private void BuildEnvironment()
    {
        var env = new WorldEnvironment();
        var e   = new Godot.Environment();

        e.BackgroundMode   = Godot.Environment.BGMode.Sky;
        var sky            = new Sky();
        var skyMat         = new ProceduralSkyMaterial();
        skyMat.SkyTopColor        = new Color(0.18f, 0.42f, 0.78f);
        skyMat.SkyHorizonColor    = new Color(0.72f, 0.84f, 0.95f);
        skyMat.GroundBottomColor  = new Color(0.14f, 0.16f, 0.10f);
        skyMat.GroundHorizonColor = new Color(0.52f, 0.62f, 0.40f);
        sky.SkyMaterial    = skyMat;
        e.Sky              = sky;

        e.AmbientLightSource             = Godot.Environment.AmbientSource.Sky;
        e.AmbientLightSkyContribution    = 0.45f;
        e.AmbientLightEnergy             = 0.6f;

        env.Environment = e;
        AddChild(env);
    }

    // ── Arena floor + grid ────────────────────────────────────────────────────
    private void BuildArena()
    {
        var root = new Node3D { Name = "ArenaRoot" };

        // Grass floor
        var grassMat = new StandardMaterial3D
        {
            AlbedoColor     = new Color(0.22f, 0.42f, 0.18f),
            Roughness       = 0.95f,
            MetallicSpecular = 0.0f
        };
        AddFloorPlane(root, new Vector2(ArenaHalfX * 2, ArenaHalfZ * 2), Vector3.Zero, grassMat);

        // Dirt paths
        var dirtMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.48f, 0.36f, 0.22f),
            Roughness   = 0.90f
        };
        AddFloorPlane(root, new Vector2(7.6f, 5.8f),
            new Vector3(0f, 0.002f, PlayerFrontZ - RowSpacing), dirtMat);
        AddFloorPlane(root, new Vector2(7.6f, 5.8f),
            new Vector3(0f, 0.002f, EnemyFrontZ  + RowSpacing), dirtMat);

        // Centre divider
        var stoneMat = new StandardMaterial3D { AlbedoColor = new Color(0.60f, 0.58f, 0.55f) };
        AddFloorPlane(root, new Vector2(ArenaHalfX * 2, 0.4f), new Vector3(0f, 0.003f, 0f), stoneMat);

        // Team-side tint overlays
        AddAlphaOverlay(root, new Vector2(8f, 6f),
            new Vector3(0f, 0.004f, PlayerFrontZ - RowSpacing), new Color(0.10f, 0.20f, 0.55f, 0.18f));
        AddAlphaOverlay(root, new Vector2(8f, 6f),
            new Vector3(0f, 0.004f, EnemyFrontZ  + RowSpacing), new Color(0.55f, 0.10f, 0.10f, 0.18f));

        // Slot markers and grid lines
        for (int i = 0; i < Pocklings.GameLogic.Models.Party.TotalSlots; i++)
        {
            SpawnSlotMarker(root, i, isEnemy: false);
            SpawnSlotMarker(root, i, isEnemy: true);
        }
        BuildGridLines(root);

        AddChild(root);
    }

    private static void AddFloorPlane(Node3D parent, Vector2 size, Vector3 pos, StandardMaterial3D mat)
    {
        var m = new MeshInstance3D { Mesh = new PlaneMesh { Size = size } };
        m.MaterialOverride = mat;
        m.Position         = pos;
        parent.AddChild(m);
    }

    private static void AddAlphaOverlay(Node3D parent, Vector2 size, Vector3 pos, Color color)
    {
        AddFloorPlane(parent, size, pos, new StandardMaterial3D
        {
            AlbedoColor  = color,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode  = BaseMaterial3D.ShadingModeEnum.Unshaded
        });
    }

    private static void SpawnSlotMarker(Node3D parent, int slot, bool isEnemy)
    {
        var pos = SlotPosition(slot, isEnemy);

        var deck = new MeshInstance3D
        {
            Mesh = new CylinderMesh
            {
                TopRadius = 0.80f, BottomRadius = 0.80f,
                Height = 0.04f, RadialSegments = 24
            },
            Position = new Vector3(pos.X, 0.005f, pos.Z),
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor  = isEnemy ? new Color(0.75f, 0.28f, 0.28f, 0.7f)
                                       : new Color(0.28f, 0.45f, 0.75f, 0.7f),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode  = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Roughness    = 1f
            }
        };
        parent.AddChild(deck);

        var ring = new MeshInstance3D
        {
            Mesh = new TorusMesh
            {
                OuterRadius = 0.82f, InnerRadius = 0.70f,
                Rings = 24, RingSegments = 8
            },
            Position = new Vector3(pos.X, 0.01f, pos.Z),
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = isEnemy ? new Color(0.90f, 0.50f, 0.50f)
                                      : new Color(0.50f, 0.65f, 0.90f),
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Roughness   = 1f
            }
        };
        parent.AddChild(ring);
    }

    private void BuildGridLines(Node3D parent)
    {
        float[] colOffsets = { -ColSpacing * 0.5f, ColSpacing * 0.5f };
        float lineH = 0.025f;
        float lineW = 0.10f;

        foreach (float xOff in colOffsets)
        {
            foreach (bool enemy in new[] { false, true })
            {
                float zCentre = enemy ? EnemyFrontZ + RowSpacing : PlayerFrontZ - RowSpacing;
                float zExtent = RowSpacing * 1.4f;
                parent.AddChild(new MeshInstance3D
                {
                    Mesh     = new BoxMesh { Size = new Vector3(lineW, lineH, zExtent * 2f) },
                    Position = new Vector3(xOff, 0.006f, zCentre),
                    MaterialOverride = new StandardMaterial3D
                    {
                        AlbedoColor  = new Color(0.85f, 0.82f, 0.70f, 0.55f),
                        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                        ShadingMode  = BaseMaterial3D.ShadingModeEnum.Unshaded
                    }
                });
            }
        }

        float[] rowOffsets = { -RowSpacing * 0.5f, RowSpacing * 0.5f };
        foreach (float zRel in rowOffsets)
        {
            foreach (bool enemy in new[] { false, true })
            {
                float zBase = enemy ? EnemyFrontZ + RowSpacing : PlayerFrontZ - RowSpacing;
                parent.AddChild(new MeshInstance3D
                {
                    Mesh     = new BoxMesh { Size = new Vector3(ColSpacing * 3.0f, lineH, lineW) },
                    Position = new Vector3(0f, 0.006f, zBase + zRel),
                    MaterialOverride = new StandardMaterial3D
                    {
                        AlbedoColor  = new Color(0.85f, 0.82f, 0.70f, 0.55f),
                        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                        ShadingMode  = BaseMaterial3D.ShadingModeEnum.Unshaded
                    }
                });
            }
        }
    }

    // ── Scenery ───────────────────────────────────────────────────────────────
    private void BuildScenery()
    {
        var root = new Node3D { Name = "Scenery" };

        var treePlacements = new (float x, float z, float scale)[]
        {
            (-8f,  -8f, 1.2f), ( 8f,  -8f, 1.0f), (-8f,  8f, 1.1f), ( 8f,  8f, 1.3f),
            (-4f,  -8f, 0.9f), ( 0f, -8.5f, 1.4f), ( 4f, -8f, 1.0f),
            (-4f,   8f, 1.1f), ( 0f,  8.5f, 1.2f), ( 4f,  8f, 0.95f),
            (-8.5f,-3f, 0.85f),(-8.5f, 3f, 1.0f),
            ( 8.5f,-3f, 1.05f),( 8.5f, 3f, 0.90f),
        };

        var bushPlacements = new (float x, float z)[]
        {
            (-3.5f,-7f),(3.5f,-7f),(-3.5f, 7f),(3.5f, 7f),
            (-6.5f,-5f),(6.5f,-5f),(-6.5f, 5f),(6.5f, 5f),
            (-7f,   0f),( 7f,  0f),
            (-2f,-7.5f),( 2f,-7.5f),(-2f, 7.5f),( 2f, 7.5f),
        };

        foreach (var (x, z, s) in treePlacements)
            SpawnTree(root, new Vector3(x, 0f, z), s);

        foreach (var (x, z) in bushPlacements)
            SpawnBush(root, new Vector3(x, 0f, z));

        AddChild(root);
    }

    private static void SpawnTree(Node3D parent, Vector3 pos, float scale)
    {
        var trunkMat = new StandardMaterial3D { AlbedoColor = new Color(0.38f, 0.24f, 0.12f) };
        var leafMat  = new StandardMaterial3D { AlbedoColor = new Color(0.15f, 0.45f, 0.12f) };

        parent.AddChild(new MeshInstance3D
        {
            Mesh             = new CylinderMesh { TopRadius = 0.18f * scale, BottomRadius = 0.22f * scale, Height = 1.6f * scale },
            Position         = pos + new Vector3(0f, 0.8f * scale, 0f),
            MaterialOverride = trunkMat
        });
        parent.AddChild(new MeshInstance3D
        {
            Mesh             = new CylinderMesh { TopRadius = 0f, BottomRadius = 1.1f * scale, Height = 1.8f * scale },
            Position         = pos + new Vector3(0f, 2.2f * scale, 0f),
            MaterialOverride = leafMat
        });
        parent.AddChild(new MeshInstance3D
        {
            Mesh             = new CylinderMesh { TopRadius = 0f, BottomRadius = 0.75f * scale, Height = 1.4f * scale },
            Position         = pos + new Vector3(0f, 3.4f * scale, 0f),
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.20f, 0.52f, 0.16f) }
        });
    }

    private static void SpawnBush(Node3D parent, Vector3 pos)
    {
        var mat  = new StandardMaterial3D { AlbedoColor = new Color(0.18f, 0.40f, 0.12f) };
        var matB = new StandardMaterial3D { AlbedoColor = new Color(0.14f, 0.35f, 0.10f) };

        parent.AddChild(new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 0.55f, Height = 0.90f },
            Position = pos + new Vector3(0f, 0.42f, 0f), MaterialOverride = mat
        });
        parent.AddChild(new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 0.38f, Height = 0.65f },
            Position = pos + new Vector3(-0.45f, 0.32f, 0.1f), MaterialOverride = matB
        });
        parent.AddChild(new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 0.38f, Height = 0.65f },
            Position = pos + new Vector3( 0.45f, 0.32f, 0.1f), MaterialOverride = matB
        });
    }
}
