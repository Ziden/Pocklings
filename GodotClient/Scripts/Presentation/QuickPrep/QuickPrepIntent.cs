namespace Pocklings.GodotClient.Presentation.QuickPrep;

public abstract record QuickPrepIntent
{
    public sealed record StartBattlePressed : QuickPrepIntent;
    public sealed record AbandonPressed : QuickPrepIntent;
}
