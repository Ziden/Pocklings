namespace Pocklings.GodotClient.Presentation.Boot;

public abstract record BootIntent
{
    public sealed record AutoStartGuest : BootIntent;
    public sealed record LoginPressed(string Ticket) : BootIntent;
    public sealed record SessionReady : BootIntent;
}
