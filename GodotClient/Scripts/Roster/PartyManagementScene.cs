using Godot;
using Pocklings.GameLogic.Models;
using Pocklings.GodotClient.Presentation.PartyManagement;
using Pocklings.GodotClient.UiFramework.Core;
using Pocklings.GodotClient.UiFramework.Navigation;
using System.Collections.Generic;

namespace Pocklings.GodotClient;

/// <summary>
/// Party management scene: pick a party slot, then pick a roster creature to swap in.
/// </summary>
public partial class PartyManagementScene : GameScene, IUiView<PartyManagementUiState>
{
    private PartyManagementPresenter? _presenter;
    private PartyManagementEffectDispatcher? _dispatcher;

    private ScreenHeader? _header;
    private BoxContainer? _splitContainer;
    private VBoxContainer? _partyContainer;
    private VBoxContainer? _rosterContainer;
    private Label? _statusLabel;
    private Button? _backButton;

    public override void RegisterEvents()
    {
        GameManager.Instance.StateChanged += OnAuthoritativeStateChanged;
        GameManager.Instance.CommandFailed += OnCommandFailed;
        GameManager.Instance.RollbackOccurred += OnAuthoritativeStateChanged;
    }

    public override void UnregisterEvents()
    {
        GameManager.Instance.StateChanged -= OnAuthoritativeStateChanged;
        GameManager.Instance.CommandFailed -= OnCommandFailed;
        GameManager.Instance.RollbackOccurred -= OnAuthoritativeStateChanged;
    }

    protected override void OnReady()
    {
        _presenter = new PartyManagementPresenter();

        var routeMap = new Dictionary<string, string>
        {
            [PartyManagementRoutes.Hub] = SceneNavigator.Hub
        };
        var navigation = new GodotSceneNavigationService(GetTree(), routeMap);
        _dispatcher = new PartyManagementEffectDispatcher(GameManager.Instance, navigation);

        _header = GetNodeOrNull<ScreenHeader>("VBox/Header");
        _splitContainer = GetNodeOrNull<BoxContainer>("VBox/HBox");
        _partyContainer = GetNodeOrNull<VBoxContainer>("VBox/HBox/PartyPanel/PartyVBox/PartyScroll/PartyContainer");
        _rosterContainer = GetNodeOrNull<VBoxContainer>("VBox/HBox/RosterPanel/RosterVBox/RosterScroll/RosterContainer");
        _statusLabel = GetNodeOrNull<Label>("VBox/StatusLabel");
        _backButton = GetNodeOrNull<Button>("VBox/BackButton");

        if (_header != null)
        {
            _header.Title = "Party Management";
            _header.ShowBack(() => DispatchIntent(new PartyManagementIntent.BackPressed()));
        }

        if (_backButton != null)
            _backButton.Pressed += () => DispatchIntent(new PartyManagementIntent.BackPressed());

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
        if (_splitContainer == null) return;
        float width = GetViewportRect().Size.X;
        _splitContainer.Vertical = width < 920f;
    }

    private void OnAuthoritativeStateChanged()
    {
        if (_presenter == null) return;
        _presenter.Reset();

        var state = GameManager.Instance.CurrentData;
        if (state == null) return;

        Render(_presenter.BuildState(state));
    }

    public void Render(PartyManagementUiState state)
    {
        BuildPartyList(state.PartyEntries);
        BuildRosterList(state.RosterEntries);

        if (_statusLabel != null)
            _statusLabel.Text = state.StatusText;
    }

    private void BuildPartyList(IReadOnlyList<PartyManagementPartyEntry> entries)
    {
        if (_partyContainer == null) return;
        foreach (Node child in _partyContainer.GetChildren().ToArray())
            child.QueueFree();

        foreach (var entry in entries)
        {
            var button = new Button
            {
                Text = entry.Text,
                CustomMinimumSize = new Vector2(0, 44),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                AutowrapMode = TextServer.AutowrapMode.Word
            };

            int capturedSlot = entry.SlotIndex;
            button.Pressed += () => DispatchIntent(new PartyManagementIntent.PartySlotSelected(capturedSlot));
            _partyContainer.AddChild(button);
        }
    }

    private void BuildRosterList(IReadOnlyList<PartyManagementRosterEntry> entries)
    {
        if (_rosterContainer == null) return;
        foreach (Node child in _rosterContainer.GetChildren().ToArray())
            child.QueueFree();

        foreach (var entry in entries)
        {
            var button = new Button
            {
                Text = entry.Text,
                CustomMinimumSize = new Vector2(0, 44),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                AutowrapMode = TextServer.AutowrapMode.Word,
                Disabled = entry.IsDisabled
            };

            int capturedIndex = entry.RosterIndex;
            button.Pressed += () => DispatchIntent(new PartyManagementIntent.RosterCreatureSelected(capturedIndex));
            _rosterContainer.AddChild(button);
        }
    }

    private async void DispatchIntent(PartyManagementIntent intent)
    {
        if (_presenter == null || _dispatcher == null) return;

        var state = GameManager.Instance.CurrentData;
        if (state == null) return;

        var effect = _presenter.HandleIntent(state, intent);
        if (effect == null)
        {
            Render(_presenter.BuildState(state));
            return;
        }

        await _dispatcher.DispatchAsync(effect);

        if (IsInsideTree() && GetTree().CurrentScene == this)
        {
            var latest = GameManager.Instance.CurrentData ?? state;
            Render(_presenter.BuildState(latest));
        }
    }

    private void OnCommandFailed(string error)
    {
        _presenter?.OnEffectFailed(error);

        var state = GameManager.Instance.CurrentData;
        if (state != null && _presenter != null)
            Render(_presenter.BuildState(state));
        else if (_statusLabel != null)
            _statusLabel.Text = $"Error: {error}";
    }
}