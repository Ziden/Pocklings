using Pocklings.GameLogic.Commands;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;
using Pocklings.GodotClient.UiFramework.Core;
using System.Collections.Generic;
using System.Linq;

namespace Pocklings.GodotClient.Presentation.GridAssignment;

/// <summary>
/// Presenter for GridAssignment: pure interaction + UI-state logic.
/// It does not call GameManager directly; it returns effects for the view to dispatch.
/// </summary>
public sealed class GridAssignmentPresenter
    : IUiPresenter<GameData, GridAssignmentIntent, GridAssignmentUiState, GridAssignmentEffect>
{
    private readonly ISpeciesCatalog _speciesCatalog;
    private readonly IGambitCatalog _gambitCatalog;

    private string? _pendingRosterInstanceId;
    private int _pendingGridSlot = -1;
    private string? _lastError;

    public GridAssignmentPresenter(IGameConfigs configs)
    {
        _speciesCatalog = configs.Get<ISpeciesCatalog>();
        _gambitCatalog = configs.Get<IGambitCatalog>();
    }

    public void Reset()
    {
        _pendingRosterInstanceId = null;
        _pendingGridSlot = -1;
        _lastError = null;
    }

    public void ResetFromAuthoritativeState() => Reset();

    public void ClearSelection()
    {
        Reset();
    }

    public GridAssignmentEffect? HandleIntent(GameData state, GridAssignmentIntent intent)
    {
        return intent switch
        {
            GridAssignmentIntent.GridSlotPressed grid => HandleGridSlotPressed(state, grid.SlotIndex),
            GridAssignmentIntent.RosterPressed roster => HandleRosterPressed(state, roster.InstanceId),
            GridAssignmentIntent.ClearSelection => HandleClearSelection(),
            _ => null
        };
    }

    public GridAssignmentEffect? OnGridSlotPressed(GameData state, int slotIndex) =>
        HandleGridSlotPressed(state, slotIndex);

    public GridAssignmentEffect? OnRosterPressed(GameData state, string instanceId) =>
        HandleRosterPressed(state, instanceId);

    private GridAssignmentEffect? HandleClearSelection()
    {
        Reset();
        return null;
    }

    private GridAssignmentEffect? HandleGridSlotPressed(GameData state, int slotIndex)
    {
        _lastError = null;
        var existing = state.Get<Party>().GetSlot(slotIndex);

        if (_pendingRosterInstanceId != null)
        {
            string rosterId = _pendingRosterInstanceId;
            _pendingRosterInstanceId = null;
            _pendingGridSlot = -1;
            return new GridAssignmentEffect.Assign(new AssignGridSlot(slotIndex, rosterId));
        }

        if (existing != null)
        {
            _pendingRosterInstanceId = null;
            _pendingGridSlot = -1;
            return new GridAssignmentEffect.Assign(new AssignGridSlot(slotIndex, null));
        }

        _pendingGridSlot = slotIndex;
        return null;
    }

    private GridAssignmentEffect? HandleRosterPressed(GameData state, string instanceId)
    {
        _lastError = null;

        if (_pendingGridSlot >= 0)
        {
            int slot = _pendingGridSlot;
            _pendingRosterInstanceId = null;
            _pendingGridSlot = -1;
            return new GridAssignmentEffect.Assign(new AssignGridSlot(slot, instanceId));
        }

        _pendingRosterInstanceId = instanceId;
        _pendingGridSlot = -1;
        return null;
    }

    public void OnEffectFailed(string error)
    {
        _lastError = error;
    }

    public GridAssignmentUiState BuildState(GameData state)
    {
        var slots = BuildSlots(state.Get<Party>());
        var roster = BuildRoster(state.Get<Roster>());
        var notice = BuildNotice(state);
        return new GridAssignmentUiState(slots, roster, notice);
    }

    private List<GridSlotViewModel> BuildSlots(Party party)
    {
        var items = new List<GridSlotViewModel>(Party.TotalSlots);
        for (int slot = 0; slot < Party.TotalSlots; slot++)
        {
            var creature = party.GetSlot(slot);
            bool occupied = creature != null;
            string text = occupied
                ? $"{creature!.Nickname}  [{GetTypeName(creature.SpeciesId)}]\n" +
                  $"HP {creature.CurrentHp}/{creature.MaxHp}\n" +
                  BuildAbilityLine(creature)
                : "-- empty --";
            items.Add(new GridSlotViewModel(slot, text, occupied, slot == _pendingGridSlot));
        }

        return items;
    }

    private List<RosterCreatureViewModel> BuildRoster(Roster roster)
    {
        if (roster.Creatures.Count == 0)
            return new List<RosterCreatureViewModel>();

        return roster.Creatures
            .Select(c => new RosterCreatureViewModel(
                c.InstanceId,
                $"{c.Nickname}  [{GetTypeName(c.SpeciesId)}]\n" +
                $"HP {c.CurrentHp}/{c.MaxHp}\n" +
                BuildAbilityLine(c),
                c.InstanceId == _pendingRosterInstanceId))
            .ToList();
    }

    private GridAssignmentNotice BuildNotice(GameData state)
    {
        if (!string.IsNullOrEmpty(_lastError))
            return new GridAssignmentNotice($"Error: {_lastError}", GridAssignmentNoticeKind.Error);

        if (_pendingRosterInstanceId != null)
        {
            var creature = state.Get<Roster>().Creatures.FirstOrDefault(c => c.InstanceId == _pendingRosterInstanceId);
            if (creature != null)
            {
                return new GridAssignmentNotice(
                    $"Selected: {creature.Nickname} - tap a grid slot to place",
                    GridAssignmentNoticeKind.PendingRoster);
            }

            return new GridAssignmentNotice(
                "Selected - tap a grid slot to place",
                GridAssignmentNoticeKind.PendingRoster);
        }

        if (_pendingGridSlot >= 0)
        {
            string slotName = _pendingGridSlot == Party.LeaderSlot
                ? "LEADER"
                : $"FOLLOWER {_pendingGridSlot}";
            return new GridAssignmentNotice(
                $"{slotName} slot selected - tap a roster creature to fill it",
                GridAssignmentNoticeKind.PendingSlot);
        }

        return new GridAssignmentNotice(
            "Tap a creature from the Roster, then tap a grid slot",
            GridAssignmentNoticeKind.Info);
    }

    private string GetTypeName(string speciesId)
    {
        if (_speciesCatalog.TryGet(speciesId, out var species) && species != null)
            return species.RoleTag;
        return "?";
    }

    /// <summary>
    /// Returns a one-line ability summary for the card, e.g.
    /// "[Attack] Blaze Claw  ·  [On Kill] Collapse Shock"
    /// </summary>
    private string BuildAbilityLine(CreatureInstance creature)
    {
        var parts = creature.RuleSheet.Slots
            .Where(s => !s.GambitRef.StartsWith('_'))
            .Take(3)
            .Select(s => _gambitCatalog.Get(s.GambitRef))
            .Where(g => g.Id != "none")
            .Select(g => $"[{EventShortLabel(g.Event)}] {g.Name}")
            .ToArray();
        return parts.Length > 0 ? string.Join("  \u00b7  ", parts) : string.Empty;
    }

    private static string EventShortLabel(GambitEvent ev) => ev switch
    {
        GambitEvent.OnAttack    => "Attack",
        GambitEvent.OnLowHp     => "Low HP",
        GambitEvent.OnKill      => "Kill",
        GambitEvent.OnAllyHit   => "Ally Hit",
        GambitEvent.OnTurnStart => "Turn",
        GambitEvent.OnMove      => "Move",
        _                       => ev.ToString()
    };
}
