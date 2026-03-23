using Godot;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Pocklings.GodotClient;

/// <summary>
/// Lore book scene rendered as a 3D open book with 3D text labels.
/// Mobile-friendly controls include swipe page turning and large buttons.
/// </summary>
[Tool]
public partial class BookScene : GameScene
{
    [ExportGroup("Scene Controls")]
    [Export] public bool ApplyScriptModelLayout { get; set; } = true;
    [Export] public bool ApplyScriptTextLayout { get; set; } = true;
    [Export] public bool ApplyScriptCameraLayout { get; set; } = true;
    [Export] public bool UseScenePreviewTextWhenNoConfigData { get; set; } = true;

    [ExportGroup("Model Layout")]
    [Export] public Vector3 TableSize { get; set; } = new(8.6f, 0.22f, 6.2f);
    [Export] public Vector3 TablePosition { get; set; } = new(0f, -0.18f, 0f);
    [Export] public Vector3 CoverSize { get; set; } = new(6.7f, 0.20f, 4.3f);
    [Export] public Vector3 CoverPosition { get; set; } = new(0f, 0f, 0f);
    [Export] public Vector3 SpineSize { get; set; } = new(0.26f, 0.12f, 4.05f);
    [Export] public Vector3 SpinePosition { get; set; } = new(0f, 0.13f, 0f);
    [Export] public Vector3 LeftPageSize { get; set; } = new(3.12f, 0.04f, 3.90f);
    [Export] public Vector3 LeftPagePosition { get; set; } = new(-1.56f, 0.14f, 0f);
    [Export] public Vector3 RightPageSize { get; set; } = new(3.12f, 0.04f, 3.90f);
    [Export] public Vector3 RightPagePosition { get; set; } = new(1.56f, 0.14f, 0f);

    [ExportGroup("Text Layout")]
    [Export] public Vector3 LeftTitlePosition { get; set; } = new(-2.92f, 0.165f, -1.72f);
    [Export] public Vector3 LeftBodyPosition { get; set; } = new(-2.92f, 0.165f, -1.30f);
    [Export] public Vector3 RightTitlePosition { get; set; } = new(0.18f, 0.165f, -1.72f);
    [Export] public Vector3 RightBodyPosition { get; set; } = new(0.18f, 0.165f, -1.30f);
    [Export] public float TitleWidth { get; set; } = 660f;
    [Export] public float BodyWidth { get; set; } = 700f;
    [Export] public int TitleFontSize { get; set; } = 54;
    [Export] public int BodyFontSize { get; set; } = 34;
    [Export] public float TitlePixelSize { get; set; } = 0.0036f;
    [Export] public float BodyPixelSize { get; set; } = 0.00325f;

    [ExportGroup("Camera Layout")]
    [Export] public float DesktopFov { get; set; } = 30f;
    [Export] public float MobileFov { get; set; } = 34f;
    [Export] public float PortraitMobileFov { get; set; } = 40f;
    [Export] public Vector3 DesktopCameraPosition { get; set; } = new(0.00f, 1.72f, 6.52f);
    [Export] public Vector3 MobileCameraPosition { get; set; } = new(0.00f, 1.88f, 7.15f);
    [Export] public Vector3 PortraitMobileCameraPosition { get; set; } = new(0.00f, 2.02f, 7.95f);
    [Export] public Vector3 CameraLookTarget { get; set; } = new(0f, 0.18f, 0.00f);

    [ExportGroup("Responsive Book Scale")]
    [Export] public Vector3 DesktopBookScale { get; set; } = Vector3.One;
    [Export] public Vector3 MobileBookScale { get; set; } = Vector3.One;
    [Export] public Vector3 PortraitMobileBookScale { get; set; } = new(0.72f, 0.72f, 0.72f);

    [ExportGroup("Camera Framing")]
    [Export] public bool AutoFrameBookToViewport { get; set; } = true;
    [Export] public float FrameHalfBookWidth { get; set; } = 3.12f;
    [Export] public float FramePadding { get; set; } = 1.08f;
    [Export] public float MaxAutoFov { get; set; } = 82f;

    private ScreenHeader? _header;
    private Label? _spreadInfo;
    private Label? _swipeHint;
    private SubViewportContainer? _worldViewport;
    private SubViewport? _subViewport;
    private Camera3D? _camera;
    private Node3D? _bookRoot;

    private MeshInstance3D? _tableMesh;
    private MeshInstance3D? _coverMesh;
    private MeshInstance3D? _spineMesh;
    private MeshInstance3D? _leftPageMesh;
    private MeshInstance3D? _rightPageMesh;

    private Label3D? _leftTitle3D;
    private Label3D? _leftBody3D;
    private Label3D? _rightTitle3D;
    private Label3D? _rightBody3D;

    private Button? _prevButton;
    private Button? _nextButton;

    private IReadOnlyList<BookPage> _pages = Array.Empty<BookPage>();
    private int _spreadStartIndex;

    private Vector2? _dragStart;
    private Vector2 _dragLatest;
    private bool _dragActive;

    private Tween? _turnTween;
    private Vector3 _bookBaseRotation;

    public override void RegisterEvents() { }
    public override void UnregisterEvents() { }

    protected override void OnReady()
    {
        _header = GetNodeOrNull<ScreenHeader>("SafeArea/Root/Header");
        _spreadInfo = GetNodeOrNull<Label>("SafeArea/Root/SpreadInfo");
        _swipeHint = GetNodeOrNull<Label>("SafeArea/Root/Footer/SwipeHint");
        _worldViewport = GetNodeOrNull<SubViewportContainer>("SafeArea/Root/WorldViewport");
        _subViewport = GetNodeOrNull<SubViewport>("SafeArea/Root/WorldViewport/SubViewport");
        _camera = GetNodeOrNull<Camera3D>("SafeArea/Root/WorldViewport/SubViewport/BookWorld/Camera3D");
        _bookRoot = GetNodeOrNull<Node3D>("SafeArea/Root/WorldViewport/SubViewport/BookWorld/BookRoot");

        _tableMesh = GetNodeOrNull<MeshInstance3D>("SafeArea/Root/WorldViewport/SubViewport/BookWorld/BookRoot/Table");
        _coverMesh = GetNodeOrNull<MeshInstance3D>("SafeArea/Root/WorldViewport/SubViewport/BookWorld/BookRoot/Cover");
        _spineMesh = GetNodeOrNull<MeshInstance3D>("SafeArea/Root/WorldViewport/SubViewport/BookWorld/BookRoot/Spine");
        _leftPageMesh = GetNodeOrNull<MeshInstance3D>("SafeArea/Root/WorldViewport/SubViewport/BookWorld/BookRoot/LeftPage");
        _rightPageMesh = GetNodeOrNull<MeshInstance3D>("SafeArea/Root/WorldViewport/SubViewport/BookWorld/BookRoot/RightPage");

        _leftTitle3D = GetNodeOrNull<Label3D>("SafeArea/Root/WorldViewport/SubViewport/BookWorld/BookRoot/LeftTitle3D");
        _leftBody3D = GetNodeOrNull<Label3D>("SafeArea/Root/WorldViewport/SubViewport/BookWorld/BookRoot/LeftBody3D");
        _rightTitle3D = GetNodeOrNull<Label3D>("SafeArea/Root/WorldViewport/SubViewport/BookWorld/BookRoot/RightTitle3D");
        _rightBody3D = GetNodeOrNull<Label3D>("SafeArea/Root/WorldViewport/SubViewport/BookWorld/BookRoot/RightBody3D");

        _prevButton = GetNodeOrNull<Button>("SafeArea/Root/Footer/NavButtons/PrevButton");
        _nextButton = GetNodeOrNull<Button>("SafeArea/Root/Footer/NavButtons/NextButton");

        if (_header != null)
        {
            _header.Title = "Book";
            _header.SetRightText(string.Empty);
            _header.ShowBack(() => SceneNavigator.Go(GetTree(), SceneNavigator.Hub));
        }

        if (_prevButton != null)
            _prevButton.Pressed += () => ChangeSpread(-2);
        if (_nextButton != null)
            _nextButton.Pressed += () => ChangeSpread(2);
        if (_worldViewport != null)
            _worldViewport.GuiInput += OnWorldViewportGuiInput;

        _bookBaseRotation = _bookRoot?.RotationDegrees ?? Vector3.Zero;

        Configure3dBook();
        BuildPages();
        UpdateResponsiveLayout();
        RenderSpread();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationResized)
            UpdateResponsiveLayout();
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
            return;

        if (key.IsAction("ui_left") || key.Keycode == Key.Left)
            ChangeSpread(-2);
        else if (key.IsAction("ui_right") || key.Keycode == Key.Right)
            ChangeSpread(2);
    }

    private void Configure3dBook()
    {
        EnsureBookMesh(_tableMesh, TableSize, TablePosition, ApplyScriptModelLayout);
        EnsureBookMesh(_coverMesh, CoverSize, CoverPosition, ApplyScriptModelLayout);
        EnsureBookMesh(_spineMesh, SpineSize, SpinePosition, ApplyScriptModelLayout);
        EnsureBookMesh(_leftPageMesh, LeftPageSize, LeftPagePosition, ApplyScriptModelLayout);
        EnsureBookMesh(_rightPageMesh, RightPageSize, RightPagePosition, ApplyScriptModelLayout);

        ApplyMaterial(_tableMesh, new Color(0.17f, 0.11f, 0.08f), roughness: 0.95f, metallic: 0.03f);
        ApplyMaterial(_coverMesh, new Color(0.39f, 0.15f, 0.09f), roughness: 0.55f, metallic: 0.08f);
        ApplyMaterial(_spineMesh, new Color(0.57f, 0.40f, 0.19f), roughness: 0.42f, metallic: 0.18f);
        ApplyMaterial(_leftPageMesh, new Color(0.96f, 0.92f, 0.84f), roughness: 0.9f, metallic: 0.02f);
        ApplyMaterial(_rightPageMesh, new Color(0.96f, 0.92f, 0.84f), roughness: 0.9f, metallic: 0.02f);

        // Anchor text at each page's left margin so wrapped lines fill the page area.
        ConfigureLabel3d(
            _leftTitle3D,
            isTitle: true,
            LeftTitlePosition,
            ApplyScriptTextLayout,
            TitleWidth,
            TitleFontSize,
            TitlePixelSize);
        ConfigureLabel3d(
            _leftBody3D,
            isTitle: false,
            LeftBodyPosition,
            ApplyScriptTextLayout,
            BodyWidth,
            BodyFontSize,
            BodyPixelSize);
        ConfigureLabel3d(
            _rightTitle3D,
            isTitle: true,
            RightTitlePosition,
            ApplyScriptTextLayout,
            TitleWidth,
            TitleFontSize,
            TitlePixelSize);
        ConfigureLabel3d(
            _rightBody3D,
            isTitle: false,
            RightBodyPosition,
            ApplyScriptTextLayout,
            BodyWidth,
            BodyFontSize,
            BodyPixelSize);
    }

    private static void EnsureBookMesh(
        MeshInstance3D? target,
        Vector3 size,
        Vector3 position,
        bool applyLayout)
    {
        if (target == null) return;
        target.Mesh = new BoxMesh { Size = size };
        if (applyLayout)
            target.Position = position;
    }

    private static void ApplyMaterial(MeshInstance3D? mesh, Color albedo, float roughness, float metallic)
    {
        if (mesh == null) return;
        mesh.MaterialOverride = new StandardMaterial3D
        {
            AlbedoColor = albedo,
            Roughness = roughness,
            Metallic = metallic,
        };
    }

    private static void ConfigureLabel3d(
        Label3D? label,
        bool isTitle,
        Vector3 position,
        bool applyLayout,
        float width,
        int fontSize,
        float pixelSize)
    {
        if (label == null) return;

        if (applyLayout)
        {
            label.Position = position;
            label.RotationDegrees = new Vector3(-90f, 0f, 0f);
        }
        label.Billboard = BaseMaterial3D.BillboardModeEnum.Disabled;
        label.Shaded = false;
        label.NoDepthTest = false;
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        // Width is in text-pixels, not world units. Use page-scale values so text
        // wraps naturally across each page instead of one-character columns.
        if (applyLayout)
        {
            label.Width = width;
            label.FontSize = fontSize;
            label.PixelSize = pixelSize;
        }
        label.Modulate = new Color(0.12f, 0.08f, 0.05f);
        label.OutlineModulate = new Color(0.02f, 0.02f, 0.02f, 0.75f);
        label.OutlineSize = isTitle ? 6 : 4;
        label.LineSpacing = isTitle ? 2f : 6f;
        label.HorizontalAlignment = HorizontalAlignment.Left;
    }

    private void BuildPages()
    {
        var pages = new List<BookPage>();
        if (TryGetLoreChunks(out var lore))
        {
            _header?.SetRightText($"Entries: {lore.Count}");
            BuildLorePages(lore, pages);
            _pages = pages;
            _spreadStartIndex = 0;
            return;
        }

        if (UseScenePreviewTextWhenNoConfigData && TryBuildPreviewPagesFromSceneText(out pages))
        {
            _header?.SetRightText("Preview");
            _pages = pages;
            _spreadStartIndex = 0;
            return;
        }

        _header?.SetRightText("Entries: 0");
        pages.Add(new BookPage("No Lore Entries", "No lore chunks are currently available in the game config."));
        _pages = pages;
        _spreadStartIndex = 0;
    }

    private static void BuildLorePages(IReadOnlyList<LoreChunk> lore, List<BookPage> pages)
    {
        if (lore.Count == 0)
        {
            pages.Add(new BookPage("No Lore Entries", "No lore chunks are currently available in the game config."));
            return;
        }

        const int titlesPerPage = 9;
        int titlePageCount = (int)Math.Ceiling(lore.Count / (double)titlesPerPage);
        for (int i = 0; i < titlePageCount; i++)
        {
            var slice = lore.Skip(i * titlesPerPage).Take(titlesPerPage);
            var lines = slice.Select((chunk, idx) => $"{(i * titlesPerPage) + idx + 1}. {chunk.Title}");
            pages.Add(new BookPage(
                $"Lore Index {i + 1}/{titlePageCount}",
                string.Join('\n', lines)));
        }

        foreach (var chunk in lore)
        {
            var segments = SplitBodyIntoPageSegments(chunk.Text, 380);
            for (int i = 0; i < segments.Count; i++)
            {
                pages.Add(new BookPage(
                    segments.Count > 1 ? $"{chunk.Title} ({i + 1}/{segments.Count})" : chunk.Title,
                    segments[i]));
            }
        }
    }

    private static bool TryGetLoreChunks(out IReadOnlyList<LoreChunk> lore)
    {
        lore = Array.Empty<LoreChunk>();

        try
        {
            var manager = GameManager.Instance;
            if (manager == null)
                return false;

            var chunkConfigs = manager.Configs.Get<ILoreChunkConfigs>();
            var all = chunkConfigs?.All;
            if (all == null)
                return false;

            lore = all;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private bool TryBuildPreviewPagesFromSceneText(out List<BookPage> pages)
    {
        pages = new List<BookPage>(2);
        AddPreviewPageIfPresent(pages, _leftTitle3D?.Text, _leftBody3D?.Text, "Preview Left Page");
        AddPreviewPageIfPresent(pages, _rightTitle3D?.Text, _rightBody3D?.Text, "Preview Right Page");
        return pages.Count > 0;
    }

    private static void AddPreviewPageIfPresent(List<BookPage> pages, string? heading, string? body, string fallbackHeading)
    {
        bool hasHeading = !string.IsNullOrWhiteSpace(heading);
        bool hasBody = !string.IsNullOrWhiteSpace(body);
        if (!hasHeading && !hasBody)
            return;

        pages.Add(new BookPage(
            hasHeading ? heading!.Trim() : fallbackHeading,
            hasBody ? body!.Trim() : string.Empty));
    }

    private static IReadOnlyList<string> SplitBodyIntoPageSegments(string text, int maxCharsPerPage)
    {
        var normalized = (text ?? string.Empty).Replace("\r\n", "\n").Trim();
        if (string.IsNullOrWhiteSpace(normalized))
            return new[] { string.Empty };

        var result = new List<string>();
        int index = 0;
        while (index < normalized.Length)
        {
            int remaining = normalized.Length - index;
            int take = Math.Min(maxCharsPerPage, remaining);
            int end = index + take;

            if (end < normalized.Length)
            {
                int best = normalized.LastIndexOfAny(new[] { ' ', '\n', '\t' }, end - 1, take);
                if (best > index + (maxCharsPerPage / 2))
                    end = best;
            }

            string segment = normalized.Substring(index, end - index).Trim();
            if (!string.IsNullOrWhiteSpace(segment))
                result.Add(segment);

            index = end;
            while (index < normalized.Length && char.IsWhiteSpace(normalized[index]))
                index++;
        }

        return result.Count == 0 ? new[] { string.Empty } : result;
    }

    private void RenderSpread()
    {
        int spreadCount = Math.Max(1, (int)Math.Ceiling(_pages.Count / 2.0));
        int spreadNumber = (_spreadStartIndex / 2) + 1;
        if (_spreadInfo != null)
            _spreadInfo.Text = $"Spread {spreadNumber}/{spreadCount}";

        RenderPage(GetPage(_spreadStartIndex), _leftTitle3D, _leftBody3D);
        RenderPage(GetPage(_spreadStartIndex + 1), _rightTitle3D, _rightBody3D);

        if (_prevButton != null)
            _prevButton.Disabled = _spreadStartIndex <= 0;
        if (_nextButton != null)
            _nextButton.Disabled = _spreadStartIndex + 2 >= _pages.Count;
    }

    private static void RenderPage(BookPage? page, Label3D? title, Label3D? body)
    {
        if (title == null || body == null) return;

        bool hasPage = page != null;
        title.Visible = hasPage;
        body.Visible = hasPage;

        if (!hasPage)
            return;

        title.Text = page!.Heading;
        body.Text = page.Body;
    }

    private void ChangeSpread(int delta)
    {
        if (_pages.Count == 0 || delta == 0) return;

        int maxStart = Math.Max(0, ((_pages.Count - 1) / 2) * 2);
        int previous = _spreadStartIndex;
        _spreadStartIndex = Math.Clamp(_spreadStartIndex + delta, 0, maxStart);
        if (_spreadStartIndex == previous) return;

        AnimatePageTurn(delta > 0);
        RenderSpread();
    }

    private void AnimatePageTurn(bool forward)
    {
        if (_bookRoot == null) return;

        _turnTween?.Kill();
        var peak = _bookBaseRotation;
        peak.Y += forward ? -4.8f : 4.8f;

        _turnTween = CreateTween();
        _turnTween.TweenProperty(_bookRoot, "rotation_degrees", peak, 0.12f)
            .SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.Out);
        _turnTween.TweenProperty(_bookRoot, "rotation_degrees", _bookBaseRotation, 0.16f)
            .SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.InOut);
    }

    private BookPage? GetPage(int index)
        => index >= 0 && index < _pages.Count ? _pages[index] : null;

    private void OnWorldViewportGuiInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventScreenTouch touch:
                if (touch.Pressed)
                {
                    _dragStart = touch.Position;
                    _dragLatest = touch.Position;
                    _dragActive = true;
                }
                else if (_dragActive && _dragStart.HasValue)
                {
                    EvaluateSwipe(_dragStart.Value, _dragLatest);
                    _dragStart = null;
                    _dragActive = false;
                }
                break;

            case InputEventScreenDrag drag when _dragActive:
                _dragLatest = drag.Position;
                break;

            case InputEventMouseButton mouse when mouse.ButtonIndex == MouseButton.Left:
                if (mouse.Pressed)
                {
                    _dragStart = mouse.Position;
                    _dragLatest = mouse.Position;
                    _dragActive = true;
                }
                else if (_dragActive && _dragStart.HasValue)
                {
                    EvaluateSwipe(_dragStart.Value, _dragLatest);
                    _dragStart = null;
                    _dragActive = false;
                }
                break;

            case InputEventMouseMotion motion when _dragActive:
                _dragLatest = motion.Position;
                break;
        }
    }

    private void EvaluateSwipe(Vector2 start, Vector2 end)
    {
        float dx = end.X - start.X;
        float dy = end.Y - start.Y;
        float threshold = Mathf.Max(74f, GetViewportRect().Size.X * 0.10f);
        if (Mathf.Abs(dx) < threshold || Mathf.Abs(dx) < Mathf.Abs(dy) * 1.25f)
            return;

        ChangeSpread(dx < 0 ? 2 : -2);
    }

    private void UpdateResponsiveLayout()
    {
        Vector2 viewportSize = GetViewportRect().Size;
        bool mobile = viewportSize.X < 920f;
        bool portrait = viewportSize.Y >= viewportSize.X;
        bool mobilePortrait = mobile && portrait;
        Vector3 bookScale = mobilePortrait
            ? PortraitMobileBookScale
            : mobile
                ? MobileBookScale
                : DesktopBookScale;

        if (_worldViewport != null)
            _worldViewport.CustomMinimumSize = mobilePortrait ? new Vector2(0f, 430f) : new Vector2(0f, 360f);

        if (_bookRoot != null && ApplyScriptModelLayout)
            _bookRoot.Scale = bookScale;

        if (_worldViewport != null && _subViewport != null)
        {
            Vector2 size = _worldViewport.GetRect().Size;
            if (size.X < 2f || size.Y < 2f)
                size = viewportSize;
            _subViewport.Size = new Vector2I(Math.Max(1, (int)size.X), Math.Max(1, (int)size.Y));
        }

        /*
        if (_camera != null)
        {
            // Near-front reading angle with mild perspective.
            if (ApplyScriptCameraLayout)
            {
                float targetFov = mobilePortrait ? PortraitMobileFov : mobile ? MobileFov : DesktopFov;
                Vector3 targetPosition = mobilePortrait
                    ? PortraitMobileCameraPosition
                    : mobile
                        ? MobileCameraPosition
                        : DesktopCameraPosition;

                if (AutoFrameBookToViewport)
                {
                    float aspect = viewportSize.X / Math.Max(1f, viewportSize.Y);
                    float distance = Mathf.Max(0.01f, Math.Abs(targetPosition.Z - CameraLookTarget.Z));
                    float halfWidth = Math.Max(0.01f, FrameHalfBookWidth * FramePadding * Math.Abs(bookScale.X));
                    float requiredFov = ComputeVerticalFovForHorizontalSpan(halfWidth, distance, aspect);
                    targetFov = Mathf.Clamp(Mathf.Max(targetFov, requiredFov), 5f, MaxAutoFov);
                }

                _camera.Fov = targetFov;
                _camera.Position = targetPosition;
                _camera.LookAt(CameraLookTarget, Vector3.Up);
            }
        }
        */
        if (_prevButton != null)
            _prevButton.CustomMinimumSize = mobilePortrait
                ? new Vector2(168, 56)
                : mobile
                    ? new Vector2(148, 52)
                    : new Vector2(190, 44);
        if (_nextButton != null)
            _nextButton.CustomMinimumSize = mobilePortrait
                ? new Vector2(168, 56)
                : mobile
                    ? new Vector2(148, 52)
                    : new Vector2(190, 44);
        if (_swipeHint != null)
            _swipeHint.Visible = mobile;

        Vector3 textScale = mobilePortrait ? Vector3.One * 1.38f : mobile ? Vector3.One * 1.06f : Vector3.One;
        if (_leftTitle3D != null) _leftTitle3D.Scale = textScale;
        if (_rightTitle3D != null) _rightTitle3D.Scale = textScale;
        if (_leftBody3D != null) _leftBody3D.Scale = textScale;
        if (_rightBody3D != null) _rightBody3D.Scale = textScale;
    }

    private static float ComputeVerticalFovForHorizontalSpan(float halfWidth, float distance, float aspect)
    {
        float safeAspect = Math.Max(0.1f, aspect);
        float safeDistance = Math.Max(0.01f, distance);
        float halfHorizontalFov = Mathf.Atan(halfWidth / safeDistance);
        float halfVerticalFov = Mathf.Atan(Mathf.Tan(halfHorizontalFov) / safeAspect);
        return Mathf.RadToDeg(halfVerticalFov * 2f);
    }

    private sealed record BookPage(string Heading, string Body);
}
