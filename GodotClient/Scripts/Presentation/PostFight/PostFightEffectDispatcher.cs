using Pocklings.GameLogic.Commands;
using Pocklings.GodotClient;
using Pocklings.GodotClient.UiFramework.Core;
using Pocklings.GodotClient.UiFramework.Navigation;
using System.Threading.Tasks;

namespace Pocklings.GodotClient.Presentation.PostFight;

public sealed class PostFightEffectDispatcher : IUiEffectDispatcher<PostFightEffect>
{
    private readonly IGameManager _gameManager;
    private readonly IUiNavigationService _navigation;

    public PostFightEffectDispatcher(IGameManager gameManager, IUiNavigationService navigation)
    {
        _gameManager = gameManager;
        _navigation = navigation;
    }

    public async Task DispatchAsync(PostFightEffect effect)
    {
        switch (effect)
        {
            case PostFightEffect.NavigateTo nav:
                _navigation.TryGoTo(nav.RouteId);
                break;

            case PostFightEffect.AdvanceFloorAndNavigate advance:
            {
                var result = await _gameManager.SendCommand(new AdvanceFloor());
                if (!result.PredictionFailed)
                    _navigation.TryGoTo(advance.RouteId);
                break;
            }
        }
    }
}
