namespace Pocklings.GodotClient.Presentation.PostFight;

public abstract record PostFightEffect
{
    public sealed record NavigateTo(string RouteId) : PostFightEffect;
    public sealed record AdvanceFloorAndNavigate(string RouteId) : PostFightEffect;
}
