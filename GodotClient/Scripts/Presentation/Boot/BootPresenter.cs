using Pocklings.GodotClient.UiFramework.Core;

namespace Pocklings.GodotClient.Presentation.Boot;

public sealed class BootPresenter
    : IUiPresenter<object?, BootIntent, BootUiState, BootEffect>
{
    private bool _navigated;
    private string _statusText = "Starting guest session...";

    public void Reset()
    {
        _navigated = false;
        _statusText = "Starting guest session...";
    }

    public BootUiState BuildState(object? context)
    {
        return new BootUiState(_statusText);
    }

    public BootEffect? HandleIntent(object? context, BootIntent intent)
    {
        return intent switch
        {
            BootIntent.AutoStartGuest => HandleAutoStartGuest(),
            BootIntent.LoginPressed login => HandleLoginPressed(login.Ticket),
            BootIntent.SessionReady => HandleSessionReady(),
            _ => null
        };
    }

    public void OnEffectFailed(string error)
    {
        _navigated = false;
        _statusText = "Error: " + error;
    }

    private BootEffect HandleAutoStartGuest()
    {
        _statusText = "Starting guest session...";
        return new BootEffect.StartGuestSession();
    }

    private BootEffect HandleLoginPressed(string ticket)
    {
        _navigated = false;
        if (string.IsNullOrWhiteSpace(ticket))
        {
            _statusText = "Starting guest session...";
            return new BootEffect.StartGuestSession();
        }

        _statusText = "Logging in...";
        return new BootEffect.Login(ticket.Trim());
    }

    private BootEffect? HandleSessionReady()
    {
        if (_navigated) return null;
        _navigated = true;
        return new BootEffect.NavigateTo(BootRoutes.Hub);
    }
}
