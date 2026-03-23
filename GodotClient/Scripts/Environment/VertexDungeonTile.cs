using Godot;

namespace Pocklings.GodotClient;

[Tool]
public partial class VertexDungeonTile : MeshInstance3D
{
    public enum DungeonTileKind
    {
        Floor = 0,
        Wall = 1,
        CornerWall = 2,
        Pillar = 3,
        Stairs = 4,
        Water = 5
    }

    [Export] public DungeonTileKind Kind { get; set; } = DungeonTileKind.Floor;
    [Export] public Color BaseColor { get; set; } = new(0.26f, 0.24f, 0.22f, 1f);
    [Export] public Color TopColor { get; set; } = new(0.36f, 0.34f, 0.30f, 1f);
    [Export] public Color AccentColor { get; set; } = new(0.50f, 0.46f, 0.40f, 1f);
    [Export] public Color WaterColor { get; set; } = new(0.13f, 0.48f, 0.62f, 0.72f);
    [Export] public bool DoubleSided { get; set; } = true;
    [Export] public bool AutoRefreshInEditor { get; set; } = true;

    private DungeonTileKind _lastKind;
    private Color _lastBaseColor;
    private Color _lastTopColor;
    private Color _lastAccentColor;
    private Color _lastWaterColor;
    private bool _lastDoubleSided;

    public override void _Ready()
    {
        Rebuild();
        CacheCurrentValues();
        SetProcess(Engine.IsEditorHint());
    }

    public override void _Process(double delta)
    {
        if (!Engine.IsEditorHint() || !AutoRefreshInEditor)
        {
            return;
        }

        if (HasSettingsChanged())
        {
            Rebuild();
            CacheCurrentValues();
        }
    }

    private void Rebuild()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        switch (Kind)
        {
            case DungeonTileKind.Floor:
                BuildFloor(st);
                break;
            case DungeonTileKind.Wall:
                BuildWall(st);
                break;
            case DungeonTileKind.CornerWall:
                BuildCornerWall(st);
                break;
            case DungeonTileKind.Pillar:
                BuildPillar(st);
                break;
            case DungeonTileKind.Stairs:
                BuildStairs(st);
                break;
            case DungeonTileKind.Water:
                BuildWater(st);
                break;
        }

        Mesh = st.Commit();
        MaterialOverride = BuildMaterial();
    }

    private StandardMaterial3D BuildMaterial()
    {
        var mat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            Roughness = 1.0f,
            Metallic = 0.0f,
            CullMode = DoubleSided ? BaseMaterial3D.CullModeEnum.Disabled : BaseMaterial3D.CullModeEnum.Back,
        };

        if (Kind == DungeonTileKind.Water)
        {
            mat.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
            mat.RefractionEnabled = false;
            mat.RimEnabled = true;
            mat.Rim = 0.6f;
        }

        return mat;
    }

    private void BuildFloor(SurfaceTool st)
    {
        AddBox(st, new Vector3(0f, -0.16f, 0f), new Vector3(2f, 0.32f, 2f),
            TopColor, BaseColor, AccentColor.Darkened(0.2f));
    }

    private void BuildWall(SurfaceTool st)
    {
        AddBox(st, new Vector3(0f, 0.56f, 0f), new Vector3(2f, 1.12f, 0.55f),
            TopColor.Darkened(0.05f), BaseColor, BaseColor.Darkened(0.25f));
        AddBox(st, new Vector3(0f, 1.16f, 0f), new Vector3(2f, 0.18f, 0.72f),
            AccentColor, AccentColor.Darkened(0.05f), BaseColor.Darkened(0.3f));
    }

    private void BuildCornerWall(SurfaceTool st)
    {
        AddBox(st, new Vector3(-0.38f, 0.56f, 0f), new Vector3(1.24f, 1.12f, 0.55f),
            TopColor, BaseColor, BaseColor.Darkened(0.25f));
        AddBox(st, new Vector3(0f, 0.56f, -0.38f), new Vector3(0.55f, 1.12f, 1.24f),
            TopColor, BaseColor, BaseColor.Darkened(0.25f));
        AddBox(st, new Vector3(-0.38f, 1.16f, 0f), new Vector3(1.24f, 0.18f, 0.72f),
            AccentColor, AccentColor.Darkened(0.05f), BaseColor.Darkened(0.3f));
        AddBox(st, new Vector3(0f, 1.16f, -0.38f), new Vector3(0.72f, 0.18f, 1.24f),
            AccentColor, AccentColor.Darkened(0.05f), BaseColor.Darkened(0.3f));
    }

    private void BuildPillar(SurfaceTool st)
    {
        AddBox(st, new Vector3(0f, -0.04f, 0f), new Vector3(0.95f, 0.24f, 0.95f),
            AccentColor, BaseColor, BaseColor.Darkened(0.3f));
        AddBox(st, new Vector3(0f, 0.62f, 0f), new Vector3(0.54f, 1.08f, 0.54f),
            TopColor, BaseColor, BaseColor.Darkened(0.22f));
        AddBox(st, new Vector3(0f, 1.24f, 0f), new Vector3(0.82f, 0.22f, 0.82f),
            AccentColor, AccentColor.Darkened(0.05f), BaseColor.Darkened(0.32f));
    }

    private void BuildStairs(SurfaceTool st)
    {
        const float stepHeight = 0.16f;
        for (int i = 0; i < 4; i++)
        {
            float depth = 2.0f - i * 0.45f;
            float topY = -0.32f + (i + 1) * stepHeight;
            float centerY = topY - stepHeight * 0.5f;
            float centerZ = 0.76f - i * 0.22f;
            AddBox(st, new Vector3(0f, centerY, centerZ), new Vector3(2f, stepHeight, depth),
                TopColor.Lightened(0.04f * i), BaseColor, BaseColor.Darkened(0.25f));
        }
    }

    private void BuildWater(SurfaceTool st)
    {
        AddBox(st, new Vector3(0f, -0.18f, 0f), new Vector3(2f, 0.28f, 2f),
            BaseColor.Darkened(0.1f), BaseColor, BaseColor.Darkened(0.32f));

        AddBox(st, new Vector3(0f, -0.03f, 0.87f), new Vector3(2f, 0.22f, 0.26f),
            AccentColor, BaseColor, BaseColor.Darkened(0.28f));
        AddBox(st, new Vector3(0f, -0.03f, -0.87f), new Vector3(2f, 0.22f, 0.26f),
            AccentColor, BaseColor, BaseColor.Darkened(0.28f));
        AddBox(st, new Vector3(0.87f, -0.03f, 0f), new Vector3(0.26f, 0.22f, 2f),
            AccentColor, BaseColor, BaseColor.Darkened(0.28f));
        AddBox(st, new Vector3(-0.87f, -0.03f, 0f), new Vector3(0.26f, 0.22f, 2f),
            AccentColor, BaseColor, BaseColor.Darkened(0.28f));

        AddQuad(
            st,
            new Vector3(-0.72f, 0.04f, -0.72f),
            new Vector3(0.72f, 0.04f, -0.72f),
            new Vector3(0.72f, 0.04f, 0.72f),
            new Vector3(-0.72f, 0.04f, 0.72f),
            Vector3.Up,
            WaterColor,
            WaterColor,
            WaterColor.Lightened(0.08f),
            WaterColor.Lightened(0.08f));
    }

    private void AddBox(SurfaceTool st, Vector3 center, Vector3 size, Color top, Color side, Color bottom)
    {
        var hx = size.X * 0.5f;
        var hy = size.Y * 0.5f;
        var hz = size.Z * 0.5f;

        var p000 = center + new Vector3(-hx, -hy, -hz);
        var p001 = center + new Vector3(-hx, -hy, hz);
        var p010 = center + new Vector3(-hx, hy, -hz);
        var p011 = center + new Vector3(-hx, hy, hz);
        var p100 = center + new Vector3(hx, -hy, -hz);
        var p101 = center + new Vector3(hx, -hy, hz);
        var p110 = center + new Vector3(hx, hy, -hz);
        var p111 = center + new Vector3(hx, hy, hz);

        var sideHigh = side;
        var sideLow = side.Darkened(0.22f);

        AddQuad(st, p011, p111, p110, p010, Vector3.Up, top, top, top.Darkened(0.08f), top.Darkened(0.08f));
        AddQuad(st, p000, p100, p101, p001, Vector3.Down, bottom, bottom, bottom.Darkened(0.06f), bottom.Darkened(0.06f));
        AddQuad(st, p001, p101, p111, p011, Vector3.Forward, sideLow, sideLow, sideHigh, sideHigh);
        AddQuad(st, p100, p000, p010, p110, Vector3.Back, sideLow, sideLow, sideHigh, sideHigh);
        AddQuad(st, p000, p001, p011, p010, Vector3.Left, sideLow, sideLow, sideHigh, sideHigh);
        AddQuad(st, p101, p100, p110, p111, Vector3.Right, sideLow, sideLow, sideHigh, sideHigh);
    }

    private static void AddQuad(
        SurfaceTool st,
        Vector3 a,
        Vector3 b,
        Vector3 c,
        Vector3 d,
        Vector3 normal,
        Color ca,
        Color cb,
        Color cc,
        Color cd)
    {
        st.SetNormal(normal); st.SetColor(ca); st.AddVertex(a);
        st.SetNormal(normal); st.SetColor(cb); st.AddVertex(b);
        st.SetNormal(normal); st.SetColor(cc); st.AddVertex(c);

        st.SetNormal(normal); st.SetColor(ca); st.AddVertex(a);
        st.SetNormal(normal); st.SetColor(cc); st.AddVertex(c);
        st.SetNormal(normal); st.SetColor(cd); st.AddVertex(d);
    }

    private bool HasSettingsChanged()
    {
        return _lastKind != Kind
            || _lastBaseColor != BaseColor
            || _lastTopColor != TopColor
            || _lastAccentColor != AccentColor
            || _lastWaterColor != WaterColor
            || _lastDoubleSided != DoubleSided;
    }

    private void CacheCurrentValues()
    {
        _lastKind = Kind;
        _lastBaseColor = BaseColor;
        _lastTopColor = TopColor;
        _lastAccentColor = AccentColor;
        _lastWaterColor = WaterColor;
        _lastDoubleSided = DoubleSided;
    }
}
