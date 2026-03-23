namespace Pocklings.GodotClient.Presentation.Boot;

public abstract record BootEffect
{
    public sealed record StartGuestSession : BootEffect;
    public sealed record Login(string Ticket) : BootEffect;
    public sealed record NavigateTo(string RouteId) : BootEffect;
}
