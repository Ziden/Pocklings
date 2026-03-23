namespace Pocklings.GodotClient.Presentation.PostFight;

public abstract record PostFightIntent
{
    public sealed record ContinuePressed : PostFightIntent;
    public sealed record HubPressed : PostFightIntent;
    public sealed record ToggleDetailsPressed : PostFightIntent;
}
