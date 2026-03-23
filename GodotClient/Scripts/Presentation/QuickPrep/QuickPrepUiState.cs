using Pocklings.GameLogic.Models;
using Pocklings.GodotClient.UiFramework.Core;
using System.Collections.Generic;

namespace Pocklings.GodotClient.Presentation.QuickPrep;

public sealed record QuickPrepEnemySlotViewModel(
    bool IsEmpty,
    string Name,
    string RoleTag,
    string GambitSummary,
    CreatureInstance? Creature);

public sealed record QuickPrepPartySlotViewModel(
    int SlotIndex,
    bool IsEmpty,
    CreatureInstance? Creature,
    string GambitSummary);

public sealed record QuickPrepUiState(
    string FloorText,
    string TacticsText,
    IReadOnlyList<QuickPrepEnemySlotViewModel> EnemySlots,
    IReadOnlyList<QuickPrepPartySlotViewModel> PartySlots) : IUiState;
