using Godot;
using Pocklings.GameLogic.Models;
using Pocklings.GodotClient.Presentation.PostFight;
using Pocklings.GodotClient.UiFramework.Core;
using Pocklings.GodotClient.UiFramework.Navigation;
using System.Collections.Generic;

namespace Pocklings.GodotClient;

/// <summary>
/// Post-fight results view: renders presenter state and forwards intents.
/// </summary>
public partial class PostFightScene : GameScene, IUiView<PostFightUiState>
{
    private readonly PostFightPresenter _presenter = new();

    private ScreenHeader? _header;
    private Label? _floorLabel;
    private Label? _outcomeLabel;
    private Label? _keyMomentLabel;
    private Label? _suggestionLabel;
    private Label? _rewardsLabel;
    private Button? _continueButton;
    private Button? _hubButton;
    private Button? _detailsButton;
    private PanelContainer? _logPanel;
    private VBoxContainer? _logVBox;

    private PostFightEffectDispatcher? _dispatcher;
    private bool _busy;

    public override void RegisterEvents()
    {
        GameManager.Instance.CommandFailed += OnCommandFailed;
    }

    public override void UnregisterEvents()
    {
        GameManager.Instance.CommandFailed -= OnCommandFailed;
    }

    protected override void OnReady()
    {
        _header = GetNodeOrNull<ScreenHeader>("Root/Header");
        _floorLabel = GetNodeOrNull<Label>("Root/ContentScroll/ContentVBox/FloorLabel");
        _outcomeLabel = GetNodeOrNull<Label>("Root/ContentScroll/ContentVBox/OutcomeLabel");
        _keyMomentLabel = GetNodeOrNull<Label>("Root/ContentScroll/ContentVBox/SummaryPanel/SummaryVBox/KeyMomentLabel");
        _suggestionLabel = GetNodeOrNull<Label>("Root/ContentScroll/ContentVBox/SummaryPanel/SummaryVBox/SuggestionLabel");
        _rewardsLabel = GetNodeOrNull<Label>("Root/ContentScroll/ContentVBox/SummaryPanel/SummaryVBox/RewardsLabel");
        _continueButton = GetNodeOrNull<Button>("Root/Footer/ContinueButton");
        _hubButton = GetNodeOrNull<Button>("Root/Footer/HubButton");
        _detailsButton = GetNodeOrNull<Button>("Root/Footer/DetailsButton");
        _logPanel = GetNodeOrNull<PanelContainer>("Root/ContentScroll/ContentVBox/LogPanel");
        _logVBox = GetNodeOrNull<VBoxContainer>("Root/ContentScroll/ContentVBox/LogPanel/LogScroll/LogVBox");

        var routeMap = new Dictionary<string, string>
        {
            [PostFightRoutes.Hub] = SceneNavigator.Hub,
            [PostFightRoutes.QuickPrep] = SceneNavigator.QuickPrep
        };
        var navigation = new GodotSceneNavigationService(GetTree(), routeMap);
        _dispatcher = new PostFightEffectDispatcher(GameManager.Instance, navigation);

        if (_header != null)
        {
            _header.Title = "Battle Results";
            _header.ShowBack(() => SceneNavigator.Go(GetTree(), SceneNavigator.Hub));
        }

        if (_continueButton != null)
            _continueButton.Pressed += () => DispatchIntent(new PostFightIntent.ContinuePressed());
        if (_hubButton != null)
            _hubButton.Pressed += () => DispatchIntent(new PostFightIntent.HubPressed());
        if (_detailsButton != null)
            _detailsButton.Pressed += () => DispatchIntent(new PostFightIntent.ToggleDetailsPressed());

        _presenter.Reset();
        RenderFromCurrentState();
    }

    private void RenderFromCurrentState()
    {
        var state = GameManager.Instance.CurrentData;
        if (state == null) return;
        Render(_presenter.BuildState(state));
    }

    public void Render(PostFightUiState state)
    {
        if (_floorLabel != null)
            _floorLabel.Text = state.FloorText;

        if (_outcomeLabel != null)
        {
            _outcomeLabel.Text = state.OutcomeText;
            _outcomeLabel.Modulate = state.OutcomeTone switch
            {
                PostFightOutcomeTone.Victory => new Color(0.55f, 1.0f, 0.65f),
                PostFightOutcomeTone.Defeat => new Color(1.0f, 0.45f, 0.45f),
                _ => Colors.White
            };
        }

        if (_keyMomentLabel != null)
            _keyMomentLabel.Text = state.KeyMomentText;

        if (_suggestionLabel != null)
        {
            _suggestionLabel.Visible = state.ShowSuggestion;
            _suggestionLabel.Text = state.SuggestionText;
        }

        if (_rewardsLabel != null)
            _rewardsLabel.Text = state.RewardsText;

        if (_continueButton != null)
        {
            _continueButton.Visible = state.ShowContinueButton;
            _continueButton.Disabled = _busy && state.ShowContinueButton;
        }

        if (_hubButton != null)
            _hubButton.Visible = true;

        if (_detailsButton != null)
        {
            _detailsButton.Visible = state.ShowDetailsButton;
            _detailsButton.Text = state.DetailsButtonText;
        }

        if (_logPanel != null)
            _logPanel.Visible = state.ShowLogPanel;

        if (_logVBox != null)
        {
            foreach (Node child in _logVBox.GetChildren().ToArray())
                child.QueueFree();
            foreach (var line in state.LogLines)
            {
                _logVBox.AddChild(new Label
                {
                    Text = line,
                    AutowrapMode = TextServer.AutowrapMode.Word
                });
            }
        }
    }

    private async void DispatchIntent(PostFightIntent intent)
    {
        if (_dispatcher == null || _busy) return;

        var state = GameManager.Instance.CurrentData;
        if (state == null) return;

        var effect = _presenter.HandleIntent(state, intent);
        if (effect == null)
        {
            Render(_presenter.BuildState(state));
            return;
        }

        if (effect is PostFightEffect.AdvanceFloorAndNavigate)
        {
            _busy = true;
            Render(_presenter.BuildState(state));
        }

        await _dispatcher.DispatchAsync(effect);

        if (IsInsideTree() && GetTree().CurrentScene == this)
        {
            _busy = false;
            RenderFromCurrentState();
        }
    }

    private void OnCommandFailed(string error)
    {
        _busy = false;
        _presenter.OnEffectFailed(error);
        GD.PrintErr("[PostFight] Effect error: " + error);
        RenderFromCurrentState();
    }
}
