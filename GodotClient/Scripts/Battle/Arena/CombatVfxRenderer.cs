using Godot;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.GodotClient;

/// <summary>
/// Shared floating combat VFX used by both arena and dungeon renderers.
/// </summary>
internal static class CombatVfxRenderer
{
    public static void SpawnDamageNumber(Node parent, Vector3 worldPos, int damage, BattleHitFlags hitFlags)
    {
        if (damage <= 0) return;

        bool isCritical = hitFlags.HasFlag(BattleHitFlags.Critical);
        bool isDot      = hitFlags.HasFlag(BattleHitFlags.DamageOverTime);
        bool bigHit     = damage > 60 || isCritical;

        var color = isCritical
            ? new Color(1.00f, 0.60f, 0.10f)
            : isDot
                ? new Color(0.86f, 0.45f, 0.95f)
                : bigHit
                    ? new Color(1.00f, 0.95f, 0.05f)
                    : new Color(1.00f, 0.28f, 0.10f);

        var label = new Label3D
        {
            Text            = isCritical ? $"{damage}!" : damage.ToString(),
            PixelSize       = 0.009f,
            FontSize        = 48,
            Modulate        = color,
            OutlineSize     = 8,
            OutlineModulate = Colors.Black,
            Billboard       = BaseMaterial3D.BillboardModeEnum.Enabled,
            Shaded          = false,
            Position        = worldPos + new Vector3(0f, 1.8f, 0f),
            Scale           = isCritical ? new Vector3(2.4f, 2.4f, 2.4f) : new Vector3(2f, 2f, 2f),
        };
        parent.AddChild(label);

        float popDuration = isCritical ? 0.14f : 0.12f;
        float riseAmount  = isCritical ? 2.2f : 1.8f;

        var tween = parent.CreateTween().SetParallel(false);
        tween.TweenProperty(label, "scale", Vector3.One, popDuration)
             .SetTrans(Tween.TransitionType.Elastic).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(label, "position", label.Position + new Vector3(0f, riseAmount, 0f), 0.75f)
             .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tween.Parallel().TweenProperty(label, "modulate:a", 0f, 0.5f).SetDelay(0.25f);
        tween.TweenCallback(Callable.From(() => label.QueueFree()));
    }

    public static void SpawnHitParticles(Node parent, Vector3 worldPos, Color color)
    {
        const int   Count  = 12;
        const float Radius = 1.4f;

        for (int i = 0; i < Count; i++)
        {
            float angle = i * (Mathf.Pi * 2f / Count);
            var target = worldPos + new Vector3(
                Mathf.Cos(angle) * Radius, 0.5f, Mathf.Sin(angle) * Radius);

            var mat = new StandardMaterial3D
            {
                AlbedoColor  = color,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha
            };
            var sphere = new MeshInstance3D
            {
                Mesh             = new SphereMesh { Radius = 0.13f, Height = 0.26f },
                MaterialOverride = mat,
                Position         = worldPos + new Vector3(0f, 0.5f, 0f)
            };
            parent.AddChild(sphere);

            var tween = parent.CreateTween();
            tween.TweenProperty(sphere, "position", target, 0.4f)
                 .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            tween.Parallel().TweenProperty(mat, "albedo_color", new Color(color, 0f), 0.35f)
                 .SetDelay(0.05f);
            tween.TweenCallback(Callable.From(() => sphere.QueueFree()));
        }
    }

    public static void SpawnImpactBurst(Node parent, Vector3 worldPos, Color color, bool heavyHit)
    {
        float y = 0.55f;

        // Expanding ring for immediate impact readability.
        var ringMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(color, 0.95f),
            EmissionEnabled = true,
            Emission = color * (heavyHit ? 1.6f : 1.2f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled
        };
        var ring = new MeshInstance3D
        {
            Mesh = new TorusMesh
            {
                InnerRadius = heavyHit ? 0.07f : 0.06f,
                OuterRadius = heavyHit ? 0.44f : 0.34f,
                Rings = 16,
                RingSegments = 20,
            },
            MaterialOverride = ringMat,
            Position = worldPos + new Vector3(0f, y, 0f),
            Scale = Vector3.One * 0.22f
        };
        parent.AddChild(ring);

        var ringTween = parent.CreateTween().SetParallel(true);
        ringTween.TweenProperty(ring, "scale", Vector3.One * (heavyHit ? 1.85f : 1.45f), heavyHit ? 0.22f : 0.18f)
                 .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        ringTween.TweenProperty(ringMat, "albedo_color", new Color(color, 0f), heavyHit ? 0.24f : 0.20f)
                 .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        ringTween.TweenCallback(Callable.From(() => ring.QueueFree()));

        // Core flash to sell impact intensity.
        var flashMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(1f, 1f, 1f, 0.95f),
            EmissionEnabled = true,
            Emission = color * (heavyHit ? 2.0f : 1.5f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha
        };
        var flash = new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = heavyHit ? 0.36f : 0.28f, Height = heavyHit ? 0.72f : 0.56f },
            MaterialOverride = flashMat,
            Position = worldPos + new Vector3(0f, y, 0f),
            Scale = Vector3.One * 0.15f
        };
        parent.AddChild(flash);

        var flashTween = parent.CreateTween().SetParallel(true);
        flashTween.TweenProperty(flash, "scale", Vector3.One * (heavyHit ? 1.35f : 1.05f), heavyHit ? 0.12f : 0.10f)
                  .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        flashTween.TweenProperty(flashMat, "albedo_color", new Color(1f, 1f, 1f, 0f), heavyHit ? 0.13f : 0.11f)
                  .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        flashTween.TweenCallback(Callable.From(() => flash.QueueFree()));

        // Radial shards.
        int shardCount = heavyHit ? 10 : 7;
        for (int i = 0; i < shardCount; i++)
        {
            float angle = i * (Mathf.Pi * 2f / shardCount) + (float)GD.RandRange(-0.22f, 0.22f);
            float dist = (float)GD.RandRange(0.8f, heavyHit ? 1.45f : 1.15f);

            var shardMat = new StandardMaterial3D
            {
                AlbedoColor = new Color(color, 0.95f),
                EmissionEnabled = true,
                Emission = color * 1.2f,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha
            };
            var shard = new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(0.08f, 0.08f, 0.18f) },
                MaterialOverride = shardMat,
                Position = worldPos + new Vector3(0f, y, 0f)
            };
            parent.AddChild(shard);

            var to = worldPos + new Vector3(Mathf.Cos(angle) * dist, (float)GD.RandRange(0.35f, 0.75f), Mathf.Sin(angle) * dist);
            shard.LookAt(to, Vector3.Up);

            var shardTween = parent.CreateTween().SetParallel(true);
            shardTween.TweenProperty(shard, "position", to, heavyHit ? 0.26f : 0.22f)
                     .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            shardTween.TweenProperty(shardMat, "albedo_color", new Color(color, 0f), heavyHit ? 0.24f : 0.20f)
                     .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
            shardTween.TweenCallback(Callable.From(() => shard.QueueFree()));
        }
    }

    // ── Shared HUD widget dimensions used by both Arena and DungeonWorld token renderers ──
    internal const float WidgetW = 54f;
    internal const float WidgetH = 28f;

    /// <summary>
    /// Returns a danger-coded StyleBoxFlat for the HP progress bar fill.
    /// Green above 60 %, yellow above 30 %, red below.
    /// </summary>
    internal static StyleBoxFlat HpBarFillStyle(int hp, int maxHp)
    {
        float pct = maxHp > 0 ? (float)hp / maxHp : 0f;
        var color = pct > 0.60f ? new Color(0.22f, 0.88f, 0.28f)
                  : pct > 0.30f ? new Color(0.95f, 0.78f, 0.08f)
                                : new Color(0.95f, 0.18f, 0.12f);
        return new StyleBoxFlat
        {
            BgColor                = color,
            CornerRadiusTopLeft    = 3, CornerRadiusTopRight    = 3,
            CornerRadiusBottomLeft = 3, CornerRadiusBottomRight = 3,
        };
    }

    /// <summary>
    /// Returns heart-icon text (♥/♡) and a danger-coded colour for the HP row.
    /// 5 hearts total; filled count is rounded from the HP percentage.
    /// </summary>
    public static (string text, Color color) HpIconValues(int hp, int maxHp)
    {
        const int Total = 5;
        float pct    = maxHp > 0 ? Mathf.Clamp((float)hp / maxHp, 0f, 1f) : 0f;
        int   filled = Mathf.RoundToInt(pct * Total);
        string text  = new string('\u2665', filled) + new string('\u2661', Total - filled);
        Color color  = pct > 0.60f
            ? new Color(0.25f, 0.90f, 0.30f)
            : pct > 0.30f
                ? new Color(0.95f, 0.78f, 0.08f)
                : new Color(0.95f, 0.18f, 0.12f);
        return (text, color);
    }

    /// <summary>
    /// Returns crystal-icon text (◆/◇) for the energy row.
    /// 4 crystals total; colour is always cyan-blue.
    /// </summary>
    public static (string text, Color color) EnergyIconValues(int energy, int maxEnergy)
    {
        const int Total = 4;
        float  pct    = maxEnergy > 0 ? Mathf.Clamp((float)energy / maxEnergy, 0f, 1f) : 0f;
        int    filled = Mathf.RoundToInt(pct * Total);
        string text   = new string('\u25C6', filled) + new string('\u25C7', Total - filled);
        return (text, new Color(0.35f, 0.72f, 1.00f));
    }

    /// <summary>Resolves the display colour for a creature from its species definition.</summary>
    public static Color GetCreatureColor(CreatureInstance c)
    {
        if (PocklingGameRuntime.Default.Configs.Get<ISpeciesCatalog>().TryGet(c.SpeciesId, out var species) && species != null)
        {
            if (!string.IsNullOrEmpty(species.ColorHex) && Color.HtmlIsValid(species.ColorHex))
                return Color.FromHtml(species.ColorHex);
        }
        return new Color(0.70f, 0.70f, 0.70f);
    }

    /// <summary>
    /// Mobile-forest grade for creature colours:
    /// slightly less saturation, controlled value range, and a small nudge away
    /// from pure greens so creatures do not blend into bright grass floors.
    /// </summary>
    public static Color GetCreatureColorMobileForest(CreatureInstance c)
        => GradeCreatureColorForMobileForest(GetCreatureColor(c));

    /// <summary>
    /// Applies a subtle colour grade to all StandardMaterial3D instances under a model.
    /// This keeps imported monster scenes readable against bright forest tiles.
    /// </summary>
    public static void ApplyCreaturePaletteGrade(Node3D modelRoot, Color creatureColor, float strength = 0.24f)
    {
        strength = Mathf.Clamp(strength, 0f, 1f);
        if (strength <= 0f) return;

        Color target = GradeCreatureColorForMobileForest(creatureColor);
        ApplyCreaturePaletteGradeRecursive(modelRoot, target, strength);
    }

    private static Color GradeCreatureColorForMobileForest(Color baseColor)
    {
        // Slight desaturation for comfort on small, bright screens.
        float luma = baseColor.R * 0.299f + baseColor.G * 0.587f + baseColor.B * 0.114f;
        var gray = new Color(luma, luma, luma, baseColor.A);
        var toned = gray.Lerp(baseColor, 0.78f);

        float maxCh = Mathf.Max(toned.R, Mathf.Max(toned.G, toned.B));
        const float MinVal = 0.48f;
        const float MaxVal = 0.82f;

        if (maxCh > MaxVal)
        {
            float scale = MaxVal / maxCh;
            toned = new Color(toned.R * scale, toned.G * scale, toned.B * scale, toned.A);
        }
        else if (maxCh > 0f && maxCh < MinVal)
        {
            float scale = MinVal / maxCh;
            toned = new Color(toned.R * scale, toned.G * scale, toned.B * scale, toned.A);
        }

        // Avoid green-on-green camouflage in forest biomes.
        bool greenDominant = toned.G > toned.R * 1.08f && toned.G > toned.B * 1.08f;
        if (greenDominant)
            toned = toned.Lerp(new Color(0.36f, 0.70f, 0.82f, toned.A), 0.14f);

        return toned;
    }

    private static void ApplyCreaturePaletteGradeRecursive(Node node, Color target, float strength)
    {
        if (node is MeshInstance3D mesh)
            ApplyCreaturePaletteGradeToMesh(mesh, target, strength);

        foreach (Node child in node.GetChildren())
            ApplyCreaturePaletteGradeRecursive(child, target, strength);
    }

    private static void ApplyCreaturePaletteGradeToMesh(MeshInstance3D mesh, Color target, float strength)
    {
        if (mesh.MaterialOverride is StandardMaterial3D over)
        {
            var dup = (StandardMaterial3D)over.Duplicate();
            dup.AlbedoColor = BlendMaterialColor(dup.AlbedoColor, target, strength);
            mesh.MaterialOverride = dup;
            return;
        }

        var srcMesh = mesh.Mesh;
        if (srcMesh == null) return;

        int surfaceCount = srcMesh.GetSurfaceCount();
        for (int i = 0; i < surfaceCount; i++)
        {
            var src = mesh.GetSurfaceOverrideMaterial(i) ?? srcMesh.SurfaceGetMaterial(i);
            if (src is not StandardMaterial3D std) continue;

            var dup = (StandardMaterial3D)std.Duplicate();
            dup.AlbedoColor = BlendMaterialColor(dup.AlbedoColor, target, strength);
            mesh.SetSurfaceOverrideMaterial(i, dup);
        }
    }

    private static Color BlendMaterialColor(Color source, Color target, float strength)
    {
        var mixed = source.Lerp(target, strength);

        float srcMax = Mathf.Max(source.R, Mathf.Max(source.G, source.B));
        float mixMax = Mathf.Max(mixed.R, Mathf.Max(mixed.G, mixed.B));

        // Preserve enough value so detail does not get muddy on mobile displays.
        float minMixMax = srcMax * 0.82f;
        if (mixMax > 0f && mixMax < minMixMax)
        {
            float scale = minMixMax / mixMax;
            mixed = new Color(
                Mathf.Clamp(mixed.R * scale, 0f, 1f),
                Mathf.Clamp(mixed.G * scale, 0f, 1f),
                Mathf.Clamp(mixed.B * scale, 0f, 1f),
                source.A);
        }
        else
        {
            mixed = new Color(
                Mathf.Clamp(mixed.R, 0f, 1f),
                Mathf.Clamp(mixed.G, 0f, 1f),
                Mathf.Clamp(mixed.B, 0f, 1f),
                source.A);
        }

        return mixed;
    }

    /// <summary>Depth-first search for the first <see cref="MeshInstance3D"/> under a node.</summary>
    public static MeshInstance3D? FindFirstMeshInstance3D(Node node)
    {
        if (node is MeshInstance3D mesh) return mesh;
        foreach (Node child in node.GetChildren())
        {
            var found = FindFirstMeshInstance3D(child);
            if (found != null) return found;
        }
        return null;
    }

    /// <summary>
    /// Instantiates <c>res://Scenes/UI/TokenWidget.tscn</c> — the single Godot-editor-
    /// editable source of truth for the creature HUD badge — and returns references to
    /// its named child nodes so callers can drive values at runtime.
    /// The caller must add <c>widget</c> to the appropriate <see cref="CanvasLayer"/>.
    /// </summary>
    public static (Control widget, ProgressBar hpBar, ProgressBar energyBar, Label nameLbl,
                   Label hpValueLbl, Label energyValueLbl)
        CreateTokenWidget(string nickname)
    {
        var packed = ResourceLoader.Load<PackedScene>("res://Scenes/UI/TokenWidget.tscn");
        var tw     = packed!.Instantiate<TokenWidget>();

        // _Ready fires when added to tree; resolve nodes now so callers can access them immediately.
        tw.ResolveNodes();
        tw.NameLbl.Text = nickname;

        return (tw, tw.HpBar, tw.EnergyBar, tw.NameLbl, tw.HpValueLbl, tw.EnergyValueLbl);
    }

    /// <summary>
    /// Briefly flashes the token mesh to white then restores its original colour.
    /// Fire-and-forget — does NOT block any callback.
    /// </summary>
    public static void FlashToken(MeshInstance3D? flashMesh, float flashDuration = 0.05f)
    {
        if (flashMesh == null) return;
        var mat = EnsureFlashMaterial(flashMesh);
        if (mat == null) return;
        var original = mat.AlbedoColor;

        var tween = flashMesh.CreateTween();
        tween.TweenProperty(mat, "albedo_color", Colors.White, flashDuration * 0.4f)
             .SetTrans(Tween.TransitionType.Quad);
        tween.TweenProperty(mat, "albedo_color", original,     flashDuration * 0.6f)
             .SetTrans(Tween.TransitionType.Quad);
    }

    private static StandardMaterial3D? EnsureFlashMaterial(MeshInstance3D mesh)
    {
        if (mesh.MaterialOverride is StandardMaterial3D overrideMat)
            return overrideMat;

        if (mesh.GetActiveMaterial(0) is not StandardMaterial3D src)
            return null;

        var dup = (StandardMaterial3D)src.Duplicate();
        mesh.MaterialOverride = dup;
        return dup;
    }

    // ── Monster scene cache (shared; one ResourceLoader.Load per path for the lifetime of the run) ──
    private static readonly Dictionary<string, PackedScene?> _sceneCache = new();

    /// <summary>
    /// Loads and caches a <see cref="PackedScene"/> by resource path.
    /// Shared so Arena and Dungeon don't each pay for a separate load.
    /// </summary>
    public static PackedScene? LoadMonsterScene(string path)
    {
        if (_sceneCache.TryGetValue(path, out var cached)) return cached;
        var loaded = ResourceLoader.Load<PackedScene>(path);
        _sceneCache[path] = loaded;
        return loaded;
    }

    /// <summary>Returns true when a hit warrants heavier VFX (camera punch, large shards).</summary>
    public static bool IsHeavyHit(BattleLogEntry entry)
        => entry.Damage >= 40
        || entry.HitFlags.HasFlag(BattleHitFlags.Critical)
        || entry.HitFlags.HasFlag(BattleHitFlags.KilledTarget);
}
