using Godot;
using Pocklings.GameLogic.Models;
using Pocklings.GodotClient.Presentation.GridAssignment;
using Pocklings.GodotClient.UiFramework.Core;
using System.Linq;

namespace Pocklings.GodotClient;

/// <summary>
/// Grid assignment screen view: forwards input to presenter and renders presenter state.
/// </summary>
public partial class GridAssignmentScene : GameScene, IUiView<GridAssignmentUiState>
{
    public static readonly string[] RowNames = { "LEADER", "FOLLOWERS" };

    private GridAssignmentPresenter? _presenter;
    private GridAssignmentEffectDispatcher? _dispatcher;

    private Label? _selectedLabel;
    private GridContainer? _gridContainer;
    private VBoxContainer? _rosterContainer;
    private BoxContainer? _splitContainer;

    public override void RegisterEvents()
    {
        GameManager.Instance.StateChanged += OnAuthoritativeStateChanged;
        GameManager.Instance.RollbackOccurred += OnAuthoritativeStateChanged;
        GameManager.Instance.CommandFailed += OnCommandFailed;
    }

    public override void UnregisterEvents()
    {
        GameManager.Instance.StateChanged -= OnAuthoritativeStateChanged;
        GameManager.Instance.RollbackOccurred -= OnAuthoritativeStateChanged;
        GameManager.Instance.CommandFailed -= OnCommandFailed;
    }

    protected override void OnReady()
    {
        _presenter = new GridAssignmentPresenter(GameManager.Instance.Configs);
        _dispatcher = new GridAssignmentEffectDispatcher(GameManager.Instance);

        _selectedLabel = GetNodeOrNull<Label>("VBox/SelectedLabel");
        _gridContainer = GetNodeOrNull<GridContainer>("VBox/HBox/GridPanel/GridContainer");
        _rosterContainer = GetNodeOrNull<VBoxContainer>("VBox/HBox/RosterPanel/RosterScroll/RosterContainer");
        _splitContainer = GetNodeOrNull<BoxContainer>("VBox/HBox");

        var header = GetNodeOrNull<ScreenHeader>("VBox/Header");
        if (header != null)
        {
            header.Title = "Grid Assignment";
            header.ShowBack(() => SceneNavigator.Go(GetTree(), SceneNavigator.Hub));
        }

        var backBtn = GetNodeOrNull<Button>("VBox/Footer/BackButton");
        if (backBtn != null)
            backBtn.Pressed += () => SceneNavigator.Go(GetTree(), SceneNavigator.Hub);

        var clearBtn = GetNodeOrNull<Button>("VBox/Footer/ClearButton");
        if (clearBtn != null)
            clearBtn.Pressed += OnClearSelection;

        UpdateResponsiveLayout();
        OnAuthoritativeStateChanged();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationResized)
            UpdateResponsiveLayout();
    }

    private void UpdateResponsiveLayout()
    {
        if (_splitContainer == null || _rosterContainer == null) return;
        float width = GetViewportRect().Size.X;
        _splitContainer.Vertical = width < 960f;
        _rosterContainer.CustomMinimumSize = new Vector2(_splitContainer.Vertical ? 0 : 280, 0);
    }

    private void OnAuthoritativeStateChanged()
    {
        if (_presenter == null) return;
        _presenter.Reset();
        var state = GameManager.Instance.CurrentData;
        if (state == null) return;
        RenderState(state);
    }

    private void RenderState(GameData state)
    {
        if (_presenter == null) return;
        Render(_presenter.BuildState(state));
    }

    public void Render(GridAssignmentUiState ui)
    {
        BuildGridPanel(ui);
        BuildRosterPanel(ui);
        ApplyNotice(ui.Notice);
    }

    private void BuildGridPanel(GridAssignmentUiState ui)
    {
        if (_gridContainer == null) return;
        foreach (Node child in _gridContainer.GetChildren().ToArray())
            child.QueueFree();

        var slots = ui.Slots.ToDictionary(s => s.SlotIndex);

        AddRowLabel(RowNames[0]);
        AddSlotButton(slots[Party.LeaderSlot]);
        _gridContainer.AddChild(new Control());
        _gridContainer.AddChild(new Control());

        AddRowLabel(RowNames[1]);
        for (int slot = 1; slot <= Party.FollowerCount; slot++)
            AddSlotButton(slots[slot]);
    }

    private void AddRowLabel(string text)
    {
        _gridContainer!.AddChild(new Button
        {
            Text = text,
            CustomMinimumSize = new Vector2(72, 88),
            Disabled = true,
            FocusMode = FocusModeEnum.None,
            Modulate = new Color(0.7f, 0.85f, 1.0f)
        });
    }

    private void AddSlotButton(GridSlotViewModel slot)
    {
        var button = new Button
        {
            CustomMinimumSize = new Vector2(148, 88),
            Text = slot.Text
        };

        if (slot.IsSelected)
            button.Modulate = new Color(1.0f, 0.88f, 0.2f);
        else if (slot.IsOccupied)
            button.Modulate = new Color(1.0f, 1.0f, 1.0f);
        else
            button.Modulate = new Color(0.55f, 0.55f, 0.55f);

        int capturedSlot = slot.SlotIndex;
        button.Pressed += () => OnGridSlotPressed(capturedSlot);
        _gridContainer!.AddChild(button);
    }

    private void BuildRosterPanel(GridAssignmentUiState ui)
    {
        if (_rosterContainer == null) return;
        foreach (Node child in _rosterContainer.GetChildren().ToArray())
            child.QueueFree();

        if (ui.Roster.Count == 0)
        {
            _rosterContainer.AddChild(new Label { Text = "(Roster is empty)" });
            return;
        }

        foreach (var creature in ui.Roster)
        {
            var button = new Button
            {
                CustomMinimumSize = new Vector2(0, 80),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                Text = creature.Text
            };

            if (creature.IsSelected)
                button.Modulate = new Color(0.3f, 1.0f, 0.3f);

            string capturedId = creature.InstanceId;
            button.Pressed += () => OnRosterPressed(capturedId);
            _rosterContainer.AddChild(button);
        }
    }

    private void ApplyNotice(GridAssignmentNotice notice)
    {
        if (_selectedLabel == null) return;
        _selectedLabel.Text = notice.Text;
        _selectedLabel.Modulate = notice.Kind switch
        {
            GridAssignmentNoticeKind.PendingRoster => new Color(0.3f, 1.0f, 0.3f),
            GridAssignmentNoticeKind.PendingSlot => new Color(1.0f, 0.9f, 0.2f),
            GridAssignmentNoticeKind.Error => new Color(1.0f, 0.3f, 0.3f),
            _ => new Color(0.4f, 1.0f, 0.4f)
        };
    }

    private async void OnGridSlotPressed(int slotIndex)
    {
        if (_presenter == null || _dispatcher == null) return;
        var state = GameManager.Instance.CurrentData;
        if (state == null) return;

        var effect = _presenter.HandleIntent(state, new GridAssignmentIntent.GridSlotPressed(slotIndex));
        if (effect != null)
        {
            await _dispatcher.DispatchAsync(effect);
            state = GameManager.Instance.CurrentData ?? state;
        }

        RenderState(state);
    }

    private async void OnRosterPressed(string instanceId)
    {
        if (_presenter == null || _dispatcher == null) return;
        var state = GameManager.Instance.CurrentData;
        if (state == null) return;

        var effect = _presenter.HandleIntent(state, new GridAssignmentIntent.RosterPressed(instanceId));
        if (effect != null)
        {
            await _dispatcher.DispatchAsync(effect);
            state = GameManager.Instance.CurrentData ?? state;
        }

        RenderState(state);
    }

    private void OnClearSelection()
    {
        if (_presenter == null) return;
        var state = GameManager.Instance.CurrentData;
        if (state == null) return;

        _ = _presenter.HandleIntent(state, new GridAssignmentIntent.ClearSelection());
        RenderState(state);
    }

    private void OnCommandFailed(string error)
    {
        _presenter?.OnEffectFailed(error);
        var state = GameManager.Instance.CurrentData;
        if (state != null && _presenter != null)
            RenderState(state);
        else if (_selectedLabel != null)
        {
            _selectedLabel.Text = $"Error: {error}";
            _selectedLabel.Modulate = new Color(1.0f, 0.3f, 0.3f);
        }
    }
}
