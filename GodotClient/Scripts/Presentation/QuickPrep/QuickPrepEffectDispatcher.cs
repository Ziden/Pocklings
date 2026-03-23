using Pocklings.GameLogic.Commands;
using Pocklings.GodotClient;
using Pocklings.GodotClient.UiFramework.Core;
using Pocklings.GodotClient.UiFramework.Navigation;
using System.Threading.Tasks;

namespace Pocklings.GodotClient.Presentation.QuickPrep;

public sealed class QuickPrepEffectDispatcher : IUiEffectDispatcher<QuickPrepEffect>
{
    private readonly IGameManager _gameManager;
    private readonly IUiNavigationService _navigation;

    public QuickPrepEffectDispatcher(IGameManager gameManager, IUiNavigationService navigation)
    {
        _gameManager = gameManager;
        _navigation = navigation;
    }

    public async Task DispatchAsync(QuickPrepEffect effect)
    {
        switch (effect)
        {
            case QuickPrepEffect.NavigateTo nav:
                _navigation.TryGoTo(nav.RouteId);
                break;

            case QuickPrepEffect.AbandonRunAndNavigate abandon:
                await _gameManager.SendCommand(new AbandonRun());
                _navigation.TryGoTo(abandon.RouteId);
                break;
        }
    }
}
