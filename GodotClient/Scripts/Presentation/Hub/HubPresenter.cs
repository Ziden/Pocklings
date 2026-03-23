using Pocklings.GameLogic.Commands;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;
using Pocklings.GodotClient.UiFramework.Core;
using System.Collections.Generic;
using System.Linq;

namespace Pocklings.GodotClient.Presentation.Hub;

public sealed class HubPresenter : IUiPresenter<GameData, HubIntent, HubUiState, HubEffect>
{
    private readonly IShopCatalog _shopCatalog;
    private readonly ISpeciesCatalog _speciesCatalog;

    private string? _lastError;

    public HubPresenter(IGameConfigs configs)
    {
        _shopCatalog = configs.Get<IShopCatalog>();
        _speciesCatalog = configs.Get<ISpeciesCatalog>();
    }

    public void Reset()
    {
        _lastError = null;
    }

    public HubUiState BuildState(GameData state)
    {
        var player = state.Get<PlayerState>();
        var run = state.Get<DungeonRun>();
        var party = state.Get<Party>();
        bool runActive = run.IsActive && run.Status == RunStatus.Active;

        var partySlots = BuildPartySlots(party);
        var shopItems = BuildShopItems(state, runActive);

        return new HubUiState(
            HeaderRightText: $"Gold: {player.Gold}   Best floor: {player.MaxFloorReached}",
            StartRunButtonText: run.IsActive ? "Resume Run" : "Start Run",
            StatusText: string.IsNullOrWhiteSpace(_lastError) ? string.Empty : $"Error: {_lastError}",
            PartySlots: partySlots,
            ShopItems: shopItems);
    }

    public HubEffect? HandleIntent(GameData state, HubIntent intent)
    {
        return intent switch
        {
            HubIntent.ManageGridPressed => new HubEffect.NavigateTo(HubRoutes.GridAssignment),
            HubIntent.EditGambitsPressed edit => new HubEffect.OpenGambits(
                edit.CreatureInstanceId,
                HubRoutes.RuleSheetEditor),
            HubIntent.HealPressed => new HubEffect.SendCommand(new HealParty()),
            HubIntent.BuyItemPressed buy => new HubEffect.SendCommand(new BuyItem(buy.ItemId)),
            HubIntent.BookPressed => new HubEffect.NavigateTo(HubRoutes.Book),
            HubIntent.SpeciesCatalogPressed => new HubEffect.NavigateTo(HubRoutes.SpeciesCatalog),
            HubIntent.StartRunPressed => BuildStartRunEffect(state),
            _ => null
        };
    }

    public void OnEffectFailed(string error)
    {
        _lastError = error;
    }

    private static HubEffect BuildStartRunEffect(GameData state)
    {
        if (state.Get<DungeonRun>().IsActive)
            return new HubEffect.NavigateTo(HubRoutes.QuickPrep);

        int seed = (int)(System.DateTimeOffset.UtcNow.ToUnixTimeSeconds() & 0x7FFFFFFF);
        return new HubEffect.StartRunAndNavigate(seed, HubRoutes.QuickPrep);
    }

    private static IReadOnlyList<HubPartySlotViewModel> BuildPartySlots(Party party)
    {
        var slots = new List<HubPartySlotViewModel>(Party.TotalSlots);
        for (int i = 0; i < Party.TotalSlots; i++)
        {
            var creature = party.GetSlot(i);
            slots.Add(new HubPartySlotViewModel(i, creature, creature?.RuleSheet.Slots.Count ?? 0));
        }

        return slots;
    }

    private IReadOnlyList<HubShopItemViewModel> BuildShopItems(GameData state, bool runActive)
    {
        int gold = state.Get<PlayerState>().Gold;
        var party = state.Get<Party>();
        var items = new List<HubShopItemViewModel>();

        foreach (var item in _shopCatalog.All)
        {
            bool extraCondition = item.Meta switch
            {
                HealMeta    => !party.Members.Any(c => !c.IsFainted),
                CureStatusMeta => !party.Members.Any(c => c.Status != StatusEffect.None),
                _           => false,
            };

            items.Add(new HubShopItemViewModel(
                item.Id,
                item.Meta is HealMeta { Magnitude: > 0 } h
                    ? $"{item.Name}  +{h.Magnitude} {item.Description}  {item.Cost}g"
                    : $"{item.Name}  {item.Description}  {item.Cost}g",
                runActive || gold < item.Cost || extraCondition));
        }

        return items;
    }
}
