using Godot;
using Pocklings.GameLogic.Models;
using Pocklings.GodotClient.Presentation.Hub;
using Pocklings.GodotClient.UiFramework.Core;
using Pocklings.GodotClient.UiFramework.Navigation;
using System.Collections.Generic;

namespace Pocklings.GodotClient;

/// <summary>
/// Main hub screen, the player's home base between runs.
/// Tabs: Party | Shop.
/// </summary>
public partial class HubScene : GameScene, IUiView<HubUiState>
{
    private HubPresenter? _presenter;
    private HubEffectDispatcher? _dispatcher;

    private ScreenHeader? _header;
    private Label? _statusLabel;
    private Button? _bookButton;
    private Button? _speciesCatalogButton;
    private Button? _startRunButton;

    private GridContainer? _partyGrid;
    private VBoxContainer? _shopItems;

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
        _header = GetNodeOrNull<ScreenHeader>("SafeArea/Root/Header");
        _statusLabel = GetNodeOrNull<Label>("SafeArea/Root/BottomBar/BottomPadding/BottomRow/StatusLabel");
        _bookButton = GetNodeOrNull<Button>("SafeArea/Root/BottomBar/BottomPadding/BottomRow/BookButton");
        _speciesCatalogButton = GetNodeOrNull<Button>("SafeArea/Root/BottomBar/BottomPadding/BottomRow/CatalogButton");
        _startRunButton = GetNodeOrNull<Button>("SafeArea/Root/BottomBar/BottomPadding/BottomRow/StartRunButton");
        _partyGrid = GetNodeOrNull<GridContainer>("SafeArea/Root/ContentScroll/ContentPadding/Tabs/Party/PartyGrid");
        _shopItems = GetNodeOrNull<VBoxContainer>("SafeArea/Root/ContentScroll/ContentPadding/Tabs/Shop/ShopItems");

        if (_header != null)
        {
            _header.Title = "Town Hub";
            _header.HideBack();
        }

        _presenter = new HubPresenter(GameManager.Instance.Configs);

        var routeMap = new Dictionary<string, string>
        {
            [HubRoutes.GridAssignment] = SceneNavigator.GridAssignment,
            [HubRoutes.QuickPrep] = SceneNavigator.QuickPrep,
            [HubRoutes.RuleSheetEditor] = SceneNavigator.RuleSheetEditor,
            [HubRoutes.Book] = SceneNavigator.Book,
            [HubRoutes.SpeciesCatalog] = SceneNavigator.SpeciesCatalog
        };
        var navigation = new GodotSceneNavigationService(GetTree(), routeMap);
        _dispatcher = new HubEffectDispatcher(GameManager.Instance, navigation);

        var manageBtn = GetNodeOrNull<Button>("SafeArea/Root/ContentScroll/ContentPadding/Tabs/Party/ManageGridButton");
        if (manageBtn != null)
            manageBtn.Pressed += () => DispatchIntent(new HubIntent.ManageGridPressed());

        var healBtn = GetNodeOrNull<Button>("SafeArea/Root/ContentScroll/ContentPadding/Tabs/Shop/HealPartyButton");
        if (healBtn != null)
            healBtn.Pressed += () => DispatchIntent(new HubIntent.HealPressed());

        if (_startRunButton != null)
            _startRunButton.Pressed += () => DispatchIntent(new HubIntent.StartRunPressed());

        if (_bookButton != null)
            _bookButton.Pressed += () => DispatchIntent(new HubIntent.BookPressed());
        if (_speciesCatalogButton != null)
            _speciesCatalogButton.Pressed += () => DispatchIntent(new HubIntent.SpeciesCatalogPressed());

        UpdateResponsiveLayout();
        OnAuthoritativeStateChanged();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationResized)
            UpdateResponsiveLayout();
    }

    private void OnAuthoritativeStateChanged()
    {
        if (_presenter == null) return;

        _presenter.Reset();
        var state = GameManager.Instance.CurrentData;
        if (state == null) return;
        Render(_presenter.BuildState(state));
    }

    public void Render(HubUiState state)
    {
        if (_header != null)
            _header.SetRightText(state.HeaderRightText);

        if (_startRunButton != null)
            _startRunButton.Text = state.StartRunButtonText;

        if (_statusLabel != null)
            _statusLabel.Text = state.StatusText;

        RenderPartyGrid(state.PartySlots);
        RenderShop(state.ShopItems);
        UpdateResponsiveLayout();
    }

    private void RenderPartyGrid(IReadOnlyList<HubPartySlotViewModel> slots)
    {
        if (_partyGrid == null) return;
        foreach (Node child in _partyGrid.GetChildren().ToArray())
            child.QueueFree();

        foreach (var slot in slots)
        {
            var creature = slot.Creature;
            if (creature != null)
            {
                var cell = new VBoxContainer
                {
                    CustomMinimumSize = new Vector2(110, 0)
                };
                cell.AddThemeConstantOverride("separation", 4);
                _partyGrid.AddChild(cell);

                var card = CreatureCardScene.Instantiate<CreatureCard>();
                cell.AddChild(card);
                card.Bind(creature);

                var editBtn = new Button
                {
                    Text = slot.GambitCount > 0 ? $"Gambits ({slot.GambitCount})" : "Gambits",
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
                };
                string capturedId = creature.InstanceId;
                editBtn.Pressed += () => DispatchIntent(new HubIntent.EditGambitsPressed(capturedId));
                cell.AddChild(editBtn);
            }
            else
            {
                var empty = new Label { Text = "-" };
                empty.HorizontalAlignment = HorizontalAlignment.Center;
                empty.CustomMinimumSize = new Vector2(110, 80);
                _partyGrid.AddChild(empty);
            }
        }
    }

    private void RenderShop(IReadOnlyList<HubShopItemViewModel> items)
    {
        if (_shopItems == null) return;
        foreach (Node child in _shopItems.GetChildren().ToArray())
            child.QueueFree();

        foreach (var item in items)
        {
            var btn = new Button
            {
                Text = item.Label,
                AutowrapMode = TextServer.AutowrapMode.Word,
                Disabled = item.IsDisabled
            };
            var captured = item.ItemId;
            btn.Pressed += () => DispatchIntent(new HubIntent.BuyItemPressed(captured));
            _shopItems.AddChild(btn);
        }
    }

    private async void DispatchIntent(HubIntent intent)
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

    private void UpdateResponsiveLayout()
    {
        float width = GetViewportRect().Size.X;
        bool mobile = width < 920f;
        bool compact = width < 760f;

        if (_partyGrid != null)
            _partyGrid.Columns = width >= 1100f ? 4 : width >= 800f ? 3 : 2;

        if (_bookButton != null)
            _bookButton.CustomMinimumSize = mobile ? new Vector2(86f, 48f) : new Vector2(120f, 44f);

        if (_speciesCatalogButton != null)
        {
            _speciesCatalogButton.CustomMinimumSize = mobile ? new Vector2(108f, 48f) : new Vector2(136f, 44f);
            _speciesCatalogButton.Text = compact ? "Catalog" : "Species Catalog";
        }

        if (_startRunButton != null)
            _startRunButton.CustomMinimumSize = mobile ? new Vector2(116f, 48f) : new Vector2(160f, 44f);

        if (_statusLabel != null)
            _statusLabel.Visible = !compact || !string.IsNullOrWhiteSpace(_statusLabel.Text);
    }

    private void OnCommandFailed(string error)
    {
        _presenter?.OnEffectFailed(error);
        var state = GameManager.Instance.CurrentData;
        if (state != null && _presenter != null)
            Render(_presenter.BuildState(state));
        else if (_statusLabel != null)
            _statusLabel.Text = "Error: " + error;
    }
}
