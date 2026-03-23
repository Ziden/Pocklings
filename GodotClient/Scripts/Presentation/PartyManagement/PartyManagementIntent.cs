namespace Pocklings.GodotClient.Presentation.PartyManagement;

public abstract record PartyManagementIntent
{
    public sealed record PartySlotSelected(int SlotIndex) : PartyManagementIntent;
    public sealed record RosterCreatureSelected(int RosterIndex) : PartyManagementIntent;
    public sealed record BackPressed : PartyManagementIntent;
}
