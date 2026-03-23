using Pocklings.GameLogic.Models;
using Pocklings.GodotClient.UiFramework.Core;
using System.Collections.Generic;

namespace Pocklings.GodotClient.Presentation.Hub;

public sealed record HubPartySlotViewModel(
    int SlotIndex,
    CreatureInstance? Creature,
    int GambitCount);

public sealed record HubShopItemViewModel(
    string ItemId,
    string Label,
    bool IsDisabled);

public sealed record HubUiState(
    string HeaderRightText,
    string StartRunButtonText,
    string StatusText,
    IReadOnlyList<HubPartySlotViewModel> PartySlots,
    IReadOnlyList<HubShopItemViewModel> ShopItems) : IUiState;
