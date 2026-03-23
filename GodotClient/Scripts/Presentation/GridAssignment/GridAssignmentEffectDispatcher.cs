using Pocklings.GodotClient;
using Pocklings.GodotClient.UiFramework.Core;
using System.Threading.Tasks;

namespace Pocklings.GodotClient.Presentation.GridAssignment;

public sealed class GridAssignmentEffectDispatcher : IUiEffectDispatcher<GridAssignmentEffect>
{
    private readonly IGameManager _gameManager;

    public GridAssignmentEffectDispatcher(IGameManager gameManager)
    {
        _gameManager = gameManager;
    }

    public async Task DispatchAsync(GridAssignmentEffect effect)
    {
        if (effect is GridAssignmentEffect.Assign assign)
            await _gameManager.SendCommand(assign.Command);
    }
}
