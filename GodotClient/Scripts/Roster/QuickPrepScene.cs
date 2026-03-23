using Godot;
using Pocklings.GameLogic.Models;
using Pocklings.GodotClient.Presentation.QuickPrep;
using Pocklings.GodotClient.UiFramework.Core;
using Pocklings.GodotClient.UiFramework.Navigation;
using System.Collections.Generic;

namespace Pocklings.GodotClient;

/// <summary>
/// Quick prep screen view: renders presenter state and forwards intents.
/// </summary>
public partial class QuickPrepScene : GameScene, IUiView<QuickPrepUiState>
{
    private QuickPrepPresenter? _presenter;

    private ScreenHeader? _header;
    private BoxContainer? _contentRow;
    private Label? _floorLabel;
    private GridContainer? _enemyGrid;
    private GridContainer? _partyGrid;
    private Label? _tacticsHint;
    private Button? _startBattleButton;
    private Button? _abandonButton;

    private QuickPrepEffectDispatcher? _dispatcher;
    private bool _navigating;

    private static readonly PackedScene CreatureCardScene =
        GD.Load<PackedScene>("res://Scenes/UI/CreatureCard.tscn");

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
        _header = GetNodeOrNull<ScreenHeader>("Root/Header");
        _contentRow = GetNodeOrNull<BoxContainer>("Root/ContentScroll/ContentVBox/ContentRow");
        _floorLabel = GetNodeOrNull<Label>("Root/ContentScroll/ContentVBox/FloorLabel");
        _enemyGrid = GetNodeOrNull<GridContainer>("Root/ContentScroll/ContentVBox/ContentRow/EnemyPanel/EnemyVBox/EnemyGrid");
        _partyGrid = GetNodeOrNull<GridContainer>("Root/ContentScroll/ContentVBox/ContentRow/PartyPanel/PartyVBox/PartyGrid");
        _tacticsHint = GetNodeOrNull<Label>("Root/ContentScroll/ContentVBox/ContentRow/TacticsPanel/TacticsVBox/TacticsHint");
        _startBattleButton = GetNodeOrNull<Button>("Root/Footer/StartBattleButton");
        _abandonButton = GetNodeOrNull<Button>("Root/Footer/AbandonButton");

        var routeMap = new Dictionary<string, string>
        {
            [QuickPrepRoutes.Hub] = SceneNavigator.Hub,
            [QuickPrepRoutes.Dungeon] = SceneNavigator.Dungeon
        };
        var navigation = new GodotSceneNavigationService(GetTree(), routeMap);
        _presenter = new QuickPrepPresenter(GameManager.Instance.Configs);
        _dispatcher = new QuickPrepEffectDispatcher(GameManager.Instance, navigation);

        if (_header != null)
        {
            _header.Title = "Quick Prep";
            _header.ShowBack(() => SceneNavigator.Go(GetTree(), SceneNavigator.Hub));
        }

        if (_startBattleButton != null)
            _startBattleButton.Pressed += () => DispatchIntent(new QuickPrepIntent.StartBattlePressed());

        if (_abandonButton != null)
            _abandonButton.Pressed += () => DispatchIntent(new QuickPrepIntent.AbandonPressed());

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
        float width = GetViewportRect().Size.X;

        if (_contentRow != null)
            _contentRow.Vertical = width < 980f;

        int columns = width < 760f ? 2 : 3;
        if (_enemyGrid != null) _enemyGrid.Columns = columns;
        if (_partyGrid != null) _partyGrid.Columns = columns;
    }

    private void OnAuthoritativeStateChanged()
    {
        if (_presenter == null) return;
        if (_navigating) return;

        _presenter.Reset();
        var state = GameManager.Instance.CurrentData;
        if (state == null) return;
        RenderState(state);
    }

    private void RenderState(GameData state)
    {
        if (_presenter == null) return;
        var ui = _presenter.BuildState(state);
        Render(ui);
    }

    public void Render(QuickPrepUiState state)
    {
        if (_floorLabel != null)
            _floorLabel.Text = state.FloorText;

        if (_tacticsHint != null)
            _tacticsHint.Text = state.TacticsText;

        BuildEnemyGrid(state.EnemySlots);
        BuildPartyGrid(state.PartySlots);
    }

    private void BuildEnemyGrid(IReadOnlyList<QuickPrepEnemySlotViewModel> enemies)
    {
        if (_enemyGrid == null) return;
        foreach (Node child in _enemyGrid.GetChildren().ToArray())
            child.QueueFree();

        foreach (var enemy in enemies)
        {
            if (enemy.IsEmpty)
            {
                var label = new Label
                {
                    Text = "-",
                    HorizontalAlignment = HorizontalAlignment.Center,
                    CustomMinimumSize = new Vector2(100, 72)
                };
                _enemyGrid.AddChild(label);
                continue;
            }

            var card = CreatureCardScene.Instantiate<CreatureCard>();
            card.CustomMinimumSize = new Vector2(100, 72);
            _enemyGrid.AddChild(card);
            card.BindPreview(enemy.Name, enemy.RoleTag, enemy.Creature);
        }
    }

    private void BuildPartyGrid(IReadOnlyList<QuickPrepPartySlotViewModel> slots)
    {
        if (_partyGrid == null) return;
        foreach (Node child in _partyGrid.GetChildren().ToArray())
            child.QueueFree();

        foreach (var slot in slots)
        {
            if (slot.IsEmpty || slot.Creature == null)
            {
                var label = new Label
                {
                    Text = "-",
                    HorizontalAlignment = HorizontalAlignment.Center,
                    CustomMinimumSize = new Vector2(100, 88)
                };
                _partyGrid.AddChild(label);
                continue;
            }

            var wrapper = new VBoxContainer { CustomMinimumSize = new Vector2(100, 88) };
            _partyGrid.AddChild(wrapper);

            var card = CreatureCardScene.Instantiate<CreatureCard>();
            card.CustomMinimumSize = new Vector2(100, 72);
            wrapper.AddChild(card);
            card.Bind(slot.Creature);
            if (!string.IsNullOrWhiteSpace(slot.GambitSummary))
            {
                wrapper.AddChild(new Label
                {
                    Text = slot.GambitSummary,
                    CustomMinimumSize = new Vector2(100, 20),
                    AutowrapMode = TextServer.AutowrapMode.Word,
                    Modulate = new Color(0.78f, 0.86f, 0.92f),
                });
            }
        }
    }

    private async void DispatchIntent(QuickPrepIntent intent)
    {
        if (_presenter == null || _dispatcher == null || _navigating) return;

        var state = GameManager.Instance.CurrentData;
        if (state == null) return;

        var effect = _presenter.HandleIntent(state, intent);
        if (effect == null)
        {
            RenderState(state);
            return;
        }

        bool mayNavigate = effect is QuickPrepEffect.NavigateTo or QuickPrepEffect.AbandonRunAndNavigate;
        if (mayNavigate)
            _navigating = true;

        await _dispatcher.DispatchAsync(effect);

        if (mayNavigate)
        {
            if (IsInsideTree() && GetTree().CurrentScene == this)
                _navigating = false;
            return;
        }

        var latest = GameManager.Instance.CurrentData ?? state;
        RenderState(latest);
    }

    private void OnCommandFailed(string error)
    {
        _presenter?.OnEffectFailed(error);
        _navigating = false;
        GD.PrintErr("[QuickPrep] Effect error: " + error);
    }
}
