namespace Pocklings.GodotClient.Presentation.PartyManagement;

public abstract record PartyManagementEffect
{
    public sealed record NavigateTo(string RouteId) : PartyManagementEffect;
    public sealed record SwapPartyMember(int SlotIndex, string RosterInstanceId) : PartyManagementEffect;
}
