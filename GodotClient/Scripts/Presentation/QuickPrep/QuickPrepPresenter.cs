using Pocklings.GameLogic.Battle;
using Pocklings.GameLogic.Commands;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;
using Pocklings.GodotClient.UiFramework.Core;
using System.Collections.Generic;
using System.Linq;

namespace Pocklings.GodotClient.Presentation.QuickPrep;

public sealed class QuickPrepPresenter
    : IUiPresenter<GameData, QuickPrepIntent, QuickPrepUiState, QuickPrepEffect>
{
    private readonly IGambitCatalog _gambitCatalog;
    private readonly ISpeciesCatalog _speciesCatalog;

    public QuickPrepPresenter(IGameConfigs configs)
    {
        _gambitCatalog = configs.Get<IGambitCatalog>();
        _speciesCatalog = configs.Get<ISpeciesCatalog>();
    }

    public void Reset()
    {
    }

    public QuickPrepUiState BuildState(GameData state)
    {
        var run = state.Get<DungeonRun>();
        var map = state.Get<DungeonFloorMap>();

        string floorText = $"Floor {run.CurrentFloor} - Quick Prep";

        int bestFloor = state.Get<PlayerState>().MaxFloorReached;
        string gambitTip = bestFloor >= 2
            ? "Each ally runs its 3-slot loadout: Core, Trait, and Trigger gambits."
            : "Tip: gambits define each ally's battle behavior.";
        string tacticsText = gambitTip;

        var enemies = BuildEnemySlots(run, map);
        var party = BuildPartySlots(state);

        return new QuickPrepUiState(
            floorText,
            tacticsText,
            enemies,
            party);
    }

    public QuickPrepEffect? HandleIntent(GameData state, QuickPrepIntent intent)
    {
        return intent switch
        {
            QuickPrepIntent.StartBattlePressed => new QuickPrepEffect.NavigateTo(QuickPrepRoutes.Dungeon),
            QuickPrepIntent.AbandonPressed => new QuickPrepEffect.AbandonRunAndNavigate(QuickPrepRoutes.Hub),
            _ => null
        };
    }

    public void OnEffectFailed(string error)
    {
    }

    private List<QuickPrepEnemySlotViewModel> BuildEnemySlots(DungeonRun run, DungeonFloorMap map)
    {
        var enemyParty = map.EnemyParty;
        if (enemyParty.Members.Count == 0 && run.IsActive)
            enemyParty = DungeonGenerator.GenerateEnemyParty(run.CurrentFloor, run.RngSeed, _speciesCatalog, _gambitCatalog);

        var result = new List<QuickPrepEnemySlotViewModel>(Party.TotalSlots);
        foreach (var enemy in enemyParty.Members)
        {
            result.Add(new QuickPrepEnemySlotViewModel(
                false,
                enemy.Nickname,
                ComputeRoleTag(enemy),
                BuildGambitSummary(enemy),
                enemy));
        }

        for (int i = result.Count; i < Party.TotalSlots; i++)
            result.Add(new QuickPrepEnemySlotViewModel(true, "-", string.Empty, string.Empty, null));

        return result;
    }

    private List<QuickPrepPartySlotViewModel> BuildPartySlots(GameData state)
    {
        var result = new List<QuickPrepPartySlotViewModel>(Party.TotalSlots);
        for (int slot = 0; slot < Party.TotalSlots; slot++)
        {
            var creature = state.Get<Party>().GetSlot(slot);
            if (creature == null)
            {
                result.Add(new QuickPrepPartySlotViewModel(
                    slot,
                    true,
                    null,
                    string.Empty));
                continue;
            }

            result.Add(new QuickPrepPartySlotViewModel(
                slot,
                false,
                creature,
                BuildGambitSummary(creature)));
        }

        return result;
    }

    private string BuildGambitSummary(CreatureInstance creature)
    {
        if (creature.RuleSheet.Slots.Count == 0)
            return "No abilities";

        var lines = creature.RuleSheet.Slots
            .Where(s => !s.GambitRef.StartsWith('_'))
            .Take(3)
            .Select(s => _gambitCatalog.Get(s.GambitRef))
            .Where(g => g.Id != "none")
            .Select(g => $"[{EventLabel(g.Event)}] {g.Name}")
            .ToArray();

        return lines.Length == 0 ? "No abilities" : string.Join("  \u00b7  ", lines);
    }

    private static string EventLabel(GambitEvent ev) => ev switch
    {
        GambitEvent.OnAttack   => "Attack",
        GambitEvent.OnLowHp    => "Low HP",
        GambitEvent.OnKill     => "On Kill",
        GambitEvent.OnAllyHit  => "Ally Hit",
        GambitEvent.OnTurnStart => "Turn Start",
        GambitEvent.OnMove     => "On Move",
        _                      => ev.ToString()
    };

    private string ComputeRoleTag(CreatureInstance creature)
    {
        if (_speciesCatalog.TryGet(creature.SpeciesId, out var species) && species != null
            && !string.IsNullOrEmpty(species.RoleTag))
            return species.RoleTag;

        return "Fighter";
    }
}

