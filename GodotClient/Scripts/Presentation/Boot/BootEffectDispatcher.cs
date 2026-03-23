using Pocklings.GodotClient;
using Pocklings.GodotClient.UiFramework.Core;
using Pocklings.GodotClient.UiFramework.Navigation;
using System.Threading.Tasks;

namespace Pocklings.GodotClient.Presentation.Boot;

public sealed class BootEffectDispatcher : IUiEffectDispatcher<BootEffect>
{
    private readonly IGameManager _gameManager;
    private readonly IUiNavigationService _navigation;

    public BootEffectDispatcher(IGameManager gameManager, IUiNavigationService navigation)
    {
        _gameManager = gameManager;
        _navigation = navigation;
    }

    public Task DispatchAsync(BootEffect effect)
    {
        switch (effect)
        {
            case BootEffect.StartGuestSession:
                _gameManager.StartGuestSession();
                break;

            case BootEffect.Login login:
                _gameManager.Login(login.Ticket);
                break;

            case BootEffect.NavigateTo nav:
                _navigation.TryGoTo(nav.RouteId);
                break;
        }

        return Task.CompletedTask;
    }
}
