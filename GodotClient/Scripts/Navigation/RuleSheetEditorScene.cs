using Godot;
using Pocklings.GodotClient.Presentation.RuleSheetEditor;
using Pocklings.GodotClient.UiFramework.Core;

namespace Pocklings.GodotClient;

/// <summary>
/// Read-only gambit viewer: shows a creature's gambits in execution order.
/// All display logic lives in <see cref="RuleSheetPresenter"/>; this class
/// is a thin Godot view that only builds nodes from pre-computed view models.
/// </summary>
public partial class RuleSheetEditorScene : GameScene, IUiView<RuleSheetUiState>
{
    public static string? PendingInstanceId { get; set; }

    private string? _instanceId;
    private RuleSheetPresenter? _presenter;
    private Label? _title;
    private VBoxContainer? _content;

    public override void RegisterEvents() { }
    public override void UnregisterEvents() { }

    protected override void OnReady()
    {
        _presenter  = new RuleSheetPresenter(GameManager.Instance.Configs);
        _instanceId = PendingInstanceId;
        PendingInstanceId = null;

        BuildLayout();
        Render(_presenter.BuildState(GameManager.Instance.CurrentData, _instanceId));
    }

    private void BuildLayout()
    {
        var root = new MarginContainer();
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        root.AddThemeConstantOverride("margin_left", 20);
        root.AddThemeConstantOverride("margin_right", 20);
        root.AddThemeConstantOverride("margin_top", 14);
        root.AddThemeConstantOverride("margin_bottom", 14);
        AddChild(root);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 10);
        root.AddChild(vbox);

        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", 10);
        vbox.AddChild(top);

        var back = new Button { Text = "Back" };
        back.Pressed += () => SceneNavigator.Go(GetTree(), SceneNavigator.Hub);
        top.AddChild(back);

        _title = new Label
        {
            Text = "Gambits",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        top.AddChild(_title);

        var subtitle = new Label
        {
            Text = "Each gambit is shown as Condition -> Action (for example: Ally low HP -> Heal).",
            AutowrapMode = TextServer.AutowrapMode.Word
        };
        subtitle.Modulate = new Color(0.75f, 0.82f, 0.9f);
        vbox.AddChild(subtitle);

        var scroll = new ScrollContainer();
        scroll.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        vbox.AddChild(scroll);

        _content = new VBoxContainer();
        _content.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(_content);
    }

    public void Render(RuleSheetUiState state)
    {
        if (_content == null) return;

        foreach (Node child in _content.GetChildren())
            child.QueueFree();

        if (_title != null)
            _title.Text = state.Title;

        if (state.EmptyMessage is not null)
        {
            _content.AddChild(new Label { Text = state.EmptyMessage });
            return;
        }

        foreach (var card in state.GambitCards)
            _content.AddChild(BuildGambitCard(card));
    }

    private static Control BuildGambitCard(GambitCardViewModel vm)
    {
        var panel = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };

        var body = new VBoxContainer();
        body.AddThemeConstantOverride("separation", 4);
        panel.AddChild(body);

        // Header row: index, name, event tag.
        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 8);
        body.AddChild(header);

        var indexLabel = new Label
        {
            Text = $"{vm.Index}.",
            CustomMinimumSize = new Vector2(24, 0)
        };
        indexLabel.Modulate = new Color(0.62f, 0.77f, 0.95f);
        header.AddChild(indexLabel);

        header.AddChild(new Label
        {
            Text = vm.Name,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        });

        var eventTag = new Label
        {
            Text = vm.EventLabel,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        eventTag.Modulate = new Color(0.72f, 0.82f, 0.98f);
        header.AddChild(eventTag);

        // Condition -> Action.
        body.AddChild(new Label
        {
            Text = $"{vm.ConditionText} -> {vm.ActionText}",
            AutowrapMode = TextServer.AutowrapMode.Word
        });

        // Priority / chain metadata.
        var meta = new Label { Text = vm.MetaText };
        meta.Modulate = new Color(0.70f, 0.76f, 0.84f);
        body.AddChild(meta);

        // Optional description.
        if (vm.Description is not null)
        {
            var desc = new Label
            {
                Text = vm.Description,
                AutowrapMode = TextServer.AutowrapMode.Word
            };
            desc.Modulate = new Color(0.75f, 0.82f, 0.9f);
            body.AddChild(desc);
        }

        return panel;
    }
}
