using Pocklings.GameLogic.Commands;
using Pocklings.GodotClient.UiFramework.Core;
using Pocklings.GodotClient.UiFramework.Navigation;
using System.Threading.Tasks;

namespace Pocklings.GodotClient.Presentation.Hub;

public sealed class HubEffectDispatcher : IUiEffectDispatcher<HubEffect>
{
    private readonly IGameManager _gameManager;
    private readonly IUiNavigationService _navigation;

    public HubEffectDispatcher(IGameManager gameManager, IUiNavigationService navigation)
    {
        _gameManager = gameManager;
        _navigation = navigation;
    }

    public async Task DispatchAsync(HubEffect effect)
    {
        switch (effect)
        {
            case HubEffect.NavigateTo nav:
                _navigation.TryGoTo(nav.RouteId);
                break;

            case HubEffect.OpenGambits open:
                RuleSheetEditorScene.PendingInstanceId = open.CreatureInstanceId;
                _navigation.TryGoTo(open.RouteId);
                break;

            case HubEffect.SendCommand cmd:
                await _gameManager.SendCommand(cmd.Command);
                break;

            case HubEffect.StartRunAndNavigate start:
            {
                var result = await _gameManager.SendCommand(new StartDungeonRun(start.Seed));
                if (!result.PredictionFailed)
                    _navigation.TryGoTo(start.RouteId);
                break;
            }
        }
    }
}
