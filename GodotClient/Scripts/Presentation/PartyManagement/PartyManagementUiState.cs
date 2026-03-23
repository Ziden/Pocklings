using Pocklings.GodotClient.UiFramework.Core;
using System.Collections.Generic;

namespace Pocklings.GodotClient.Presentation.PartyManagement;

public sealed record PartyManagementPartyEntry(
    int SlotIndex,
    string Text);

public sealed record PartyManagementRosterEntry(
    int RosterIndex,
    string Text,
    bool IsDisabled);

public sealed record PartyManagementUiState(
    IReadOnlyList<PartyManagementPartyEntry> PartyEntries,
    IReadOnlyList<PartyManagementRosterEntry> RosterEntries,
    string StatusText) : IUiState;
