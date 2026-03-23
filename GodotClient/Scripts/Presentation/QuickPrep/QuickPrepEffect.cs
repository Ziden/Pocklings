namespace Pocklings.GodotClient.Presentation.QuickPrep;

public abstract record QuickPrepEffect
{
    public sealed record NavigateTo(string RouteId) : QuickPrepEffect;
    public sealed record AbandonRunAndNavigate(string RouteId) : QuickPrepEffect;
}
