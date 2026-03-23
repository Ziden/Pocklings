using Pocklings.GameLogic.Commands;

namespace Pocklings.GodotClient.Presentation.GridAssignment;

public abstract record GridAssignmentEffect
{
    public sealed record Assign(AssignGridSlot Command) : GridAssignmentEffect;
}
