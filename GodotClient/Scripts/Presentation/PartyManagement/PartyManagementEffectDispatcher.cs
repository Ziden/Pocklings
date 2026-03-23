using Pocklings.GameLogic.Commands;
using Pocklings.GodotClient;
using Pocklings.GodotClient.UiFramework.Core;
using Pocklings.GodotClient.UiFramework.Navigation;
using System.Threading.Tasks;

namespace Pocklings.GodotClient.Presentation.PartyManagement;

public sealed class PartyManagementEffectDispatcher : IUiEffectDispatcher<PartyManagementEffect>
{
    private readonly IGameManager _gameManager;
    private readonly IUiNavigationService _navigation;

    public PartyManagementEffectDispatcher(IGameManager gameManager, IUiNavigationService navigation)
    {
        _gameManager = gameManager;
        _navigation = navigation;
    }

    public async Task DispatchAsync(PartyManagementEffect effect)
    {
        switch (effect)
        {
            case PartyManagementEffect.NavigateTo nav:
                _navigation.TryGoTo(nav.RouteId);
                break;

            case PartyManagementEffect.SwapPartyMember swap:
                await _gameManager.SendCommand(new SwapPartyMember(swap.SlotIndex, swap.RosterInstanceId));
                break;
        }
    }
}
