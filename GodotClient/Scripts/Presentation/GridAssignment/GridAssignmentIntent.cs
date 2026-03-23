namespace Pocklings.GodotClient.Presentation.GridAssignment;

public abstract record GridAssignmentIntent
{
    public sealed record GridSlotPressed(int SlotIndex) : GridAssignmentIntent;
    public sealed record RosterPressed(string InstanceId) : GridAssignmentIntent;
    public sealed record ClearSelection : GridAssignmentIntent;
}
