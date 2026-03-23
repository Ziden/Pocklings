using Pocklings.GameLogic.Models;
using Pocklings.GodotClient.UiFramework.Core;
using System.Collections.Generic;
using System.Linq;

namespace Pocklings.GodotClient.Presentation.PartyManagement;

public sealed class PartyManagementPresenter
    : IUiPresenter<GameData, PartyManagementIntent, PartyManagementUiState, PartyManagementEffect>
{
    private int _selectedPartySlot = -1;
    private int _selectedRosterIndex = -1;
    private string? _lastError;

    public void Reset()
    {
        _selectedPartySlot = -1;
        _selectedRosterIndex = -1;
        _lastError = null;
    }

    public PartyManagementUiState BuildState(GameData state)
    {
        var party = state.Get<Party>();
        var roster = state.Get<Roster>();

        var partyEntries = new List<PartyManagementPartyEntry>();
        for (int i = 0; i < party.Members.Count; i++)
        {
            var member = party.Members[i];
            partyEntries.Add(new PartyManagementPartyEntry(
                i,
                $"[{i}] {member.Nickname} HP:{member.CurrentHp}/{member.MaxHp}"));
        }

        var rosterEntries = new List<PartyManagementRosterEntry>();
        for (int i = 0; i < roster.Creatures.Count; i++)
        {
            var creature = roster.Creatures[i];
            bool inParty = party.Members.Any(m => m.InstanceId == creature.InstanceId);
            rosterEntries.Add(new PartyManagementRosterEntry(
                i,
                $"[{i}] {creature.Nickname} HP:{creature.CurrentHp}/{creature.MaxHp}" +
                (inParty ? " (in party)" : string.Empty),
                inParty));
        }

        string statusText = !string.IsNullOrWhiteSpace(_lastError)
            ? $"Error: {_lastError}"
            : BuildSelectionStatus();

        return new PartyManagementUiState(partyEntries, rosterEntries, statusText);
    }

    public PartyManagementEffect? HandleIntent(GameData state, PartyManagementIntent intent)
    {
        _lastError = null;

        return intent switch
        {
            PartyManagementIntent.PartySlotSelected party => HandlePartySelected(state, party.SlotIndex),
            PartyManagementIntent.RosterCreatureSelected roster => HandleRosterSelected(state, roster.RosterIndex),
            PartyManagementIntent.BackPressed => new PartyManagementEffect.NavigateTo(PartyManagementRoutes.Hub),
            _ => null
        };
    }

    public void OnEffectFailed(string error)
    {
        _lastError = error;
    }

    private PartyManagementEffect? HandlePartySelected(GameData state, int slotIndex)
    {
        _selectedPartySlot = slotIndex;
        return TryBuildSwapEffect(state);
    }

    private PartyManagementEffect? HandleRosterSelected(GameData state, int rosterIndex)
    {
        _selectedRosterIndex = rosterIndex;
        return TryBuildSwapEffect(state);
    }

    private PartyManagementEffect? TryBuildSwapEffect(GameData state)
    {
        if (_selectedPartySlot < 0 || _selectedRosterIndex < 0)
            return null;

        var roster = state.Get<Roster>();
        if (_selectedRosterIndex >= roster.Creatures.Count)
            return null;

        string rosterInstanceId = roster.Creatures[_selectedRosterIndex].InstanceId;
        int slot = _selectedPartySlot;
        _selectedPartySlot = -1;
        _selectedRosterIndex = -1;
        return new PartyManagementEffect.SwapPartyMember(slot, rosterInstanceId);
    }

    private string BuildSelectionStatus()
    {
        if (_selectedPartySlot >= 0 && _selectedRosterIndex < 0)
            return $"Party slot {_selectedPartySlot} selected. Now pick a roster creature.";
        if (_selectedRosterIndex >= 0 && _selectedPartySlot < 0)
            return $"Roster creature {_selectedRosterIndex} selected. Now pick a party slot.";
        return "Select a party slot, then a roster creature to swap.";
    }
}
