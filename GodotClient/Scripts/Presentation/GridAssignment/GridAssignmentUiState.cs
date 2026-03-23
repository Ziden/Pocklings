using System.Collections.Generic;
using Pocklings.GodotClient.UiFramework.Core;

namespace Pocklings.GodotClient.Presentation.GridAssignment;

public enum GridAssignmentNoticeKind
{
    Info,
    PendingRoster,
    PendingSlot,
    Error
}

public sealed record GridAssignmentNotice(
    string Text,
    GridAssignmentNoticeKind Kind);

public sealed record GridSlotViewModel(
    int SlotIndex,
    string Text,
    bool IsOccupied,
    bool IsSelected);

public sealed record RosterCreatureViewModel(
    string InstanceId,
    string Text,
    bool IsSelected);

public sealed record GridAssignmentUiState(
    IReadOnlyList<GridSlotViewModel> Slots,
    IReadOnlyList<RosterCreatureViewModel> Roster,
    GridAssignmentNotice Notice) : IUiState;
