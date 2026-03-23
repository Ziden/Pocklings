using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.GameLogic.Commands;

/// <summary>
/// Unified hub-shop purchase command.
/// All item costs, effects and magnitudes are read from <see cref="ShopCatalog"/>,
/// so adding a new shop item requires no changes here — only a new catalog row.
/// </summary>
public sealed record BuyItem(string ItemId) : IGameCommand
{
    public IReadOnlySet<Type> RequiredData { get; } =
        new HashSet<Type> { typeof(PlayerState), typeof(Party), typeof(DungeonRun) };

    public CommandOutcome Execute(IGameData data, IGameLogic logic, IGameConfigs configs)
    {
        var def    = configs.Get<IShopCatalog>().Get(ItemId);
        var run    = data.Get<DungeonRun>();
        var party  = data.Get<Party>();
        var player = data.Get<PlayerState>();

        if (run.IsInBattle)
            throw new InvalidOperationException("Cannot use items during an active battle.");

        var updatedParty = def.Meta switch
        {
            HealMeta { Target: HealTarget.BestTarget } h => HealBestTarget(party, h.Magnitude),
            HealMeta h                                   => HealAllAlive(party, h.Magnitude),
            CureStatusMeta                               => CureAllStatuses(party),
            _                                            => throw new NotSupportedException($"Unknown shop item meta '{def.Meta.GetType().Name}'."),
        };

        data.Set(updatedParty);
        data.Set(player.SpendGold(def.Cost));

        return CommandOutcome.Pure(data);
    }

    // -----------------------------------------------------------------------
    // Effect helpers
    // -----------------------------------------------------------------------

    private static Party HealBestTarget(Party party, int amount)
    {
        var target = party.Members
            .Where(c => !c.IsFainted)
            .OrderByDescending(c => c.MaxHp - c.CurrentHp)
            .FirstOrDefault()
            ?? throw new InvalidOperationException("No valid target: all party members are fainted.");

        return party.WithMembers([target with { CurrentHp = Math.Min(target.MaxHp, target.CurrentHp + amount) }]);
    }

    private static Party HealAllAlive(Party party, int amount)
    {
        var healed = party.Members
            .Select(c => c.IsFainted ? c : c with { CurrentHp = Math.Min(c.MaxHp, c.CurrentHp + amount) })
            .ToList();
        return party.WithMembers(healed);
    }

    private static Party CureAllStatuses(Party party)
    {
        if (!party.Members.Any(c => c.Status != StatusEffect.None))
            throw new InvalidOperationException("No party member has a status condition to cure.");

        var cleansed = party.Members
            .Select(c => c with { Status = StatusEffect.None, StatusTurnsLeft = 0 })
            .ToList();
        return party.WithMembers(cleansed);
    }
}
