using Godot;
using Pocklings.ClientSdk;
using Pocklings.GodotClient.Presentation.Boot;
using Pocklings.GodotClient.UiFramework.Core;
using Pocklings.GodotClient.UiFramework.Navigation;
using System.Collections.Generic;

namespace Pocklings.GodotClient;

public partial class BootScene : GameScene, IUiView<BootUiState>
{
    private BootPresenter _presenter = new();
    private BootEffectDispatcher? _dispatcher;

    private Label? _statusLabel;

    protected override void OnReady()
    {
        _presenter.Reset();

        _statusLabel = GetNodeOrNull<Label>("VBox/StatusLabel");
        var loginButton = GetNodeOrNull<Button>("VBox/LoginButton");
        var ticketInput = GetNodeOrNull<LineEdit>("VBox/TicketInput");

        var routeMap = new Dictionary<string, string>
        {
            [BootRoutes.Hub] = SceneNavigator.Hub
        };
        var navigation = new GodotSceneNavigationService(GetTree(), routeMap);
        _dispatcher = new BootEffectDispatcher(GameManager.Instance, navigation);

        if (loginButton != null)
        {
            loginButton.Pressed += () =>
            {
                string ticket = ticketInput?.Text ?? string.Empty;
                DispatchIntent(new BootIntent.LoginPressed(ticket));
            };
        }

        Render(_presenter.BuildState(null));
        CallDeferred(MethodName.StartGuestDeferred);
    }

    private void StartGuestDeferred()
    {
        DispatchIntent(new BootIntent.AutoStartGuest());
    }

    public override void RegisterEvents()
    {
        GameManager.Instance.StateChanged += OnSessionReady;
        GameManager.Instance.CommandFailed += OnCommandFailed;
    }

    public override void UnregisterEvents()
    {
        GameManager.Instance.StateChanged -= OnSessionReady;
        GameManager.Instance.CommandFailed -= OnCommandFailed;
    }

    public void Render(BootUiState state)
    {
        if (_statusLabel != null)
            _statusLabel.Text = state.StatusText;
    }

    private async void DispatchIntent(BootIntent intent)
    {
        if (_dispatcher == null) return;

        var effect = _presenter.HandleIntent(null, intent);
        if (effect == null)
        {
            Render(_presenter.BuildState(null));
            return;
        }

        await _dispatcher.DispatchAsync(effect);

        if (IsInsideTree() && GetTree().CurrentScene == this)
            Render(_presenter.BuildState(null));
    }

    private void OnSessionReady()
    {
        var session = GameManager.Instance.SessionState;
        if (session is not SessionState.GuestReady and not SessionState.ServerReady)
            return;

        DispatchIntent(new BootIntent.SessionReady());
    }

    private void OnCommandFailed(string error)
    {
        _presenter.OnEffectFailed(error);
        Render(_presenter.BuildState(null));
    }
}
