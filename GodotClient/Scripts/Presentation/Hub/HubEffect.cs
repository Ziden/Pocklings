using Pocklings.GameLogic.Commands;

namespace Pocklings.GodotClient.Presentation.Hub;

public abstract record HubEffect
{
    public sealed record NavigateTo(string RouteId) : HubEffect;
    public sealed record OpenGambits(string CreatureInstanceId, string RouteId) : HubEffect;
    public sealed record SendCommand(IGameCommand Command) : HubEffect;
    public sealed record StartRunAndNavigate(int Seed, string RouteId) : HubEffect;
}
