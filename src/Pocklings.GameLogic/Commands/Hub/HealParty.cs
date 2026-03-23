using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Commands;

/// <summary>Fully heals the party at the cost of gold. Only allowed outside an active run.</summary>
public sealed record HealParty : IGameCommand
{
    public const int HealCostPerMember = 20;

    public IReadOnlySet<Type> RequiredData { get; } =
        new HashSet<Type> { typeof(PlayerState), typeof(Party), typeof(DungeonRun) };

    public CommandOutcome Execute(IGameData data, IGameLogic logic, IGameConfigs configs)
    {
        var dungeonRun = data.Get<DungeonRun>();
        var party      = data.Get<Party>();
        var player     = data.Get<PlayerState>();

        if (dungeonRun.IsInBattle)
            throw new InvalidOperationException("Cannot heal party during an active battle.");

        int totalCost = party.Members.Count * HealCostPerMember;

        var healedMembers = party.Members
            .Select(c => c with
            {
                CurrentHp       = c.MaxHp,
                Status          = StatusEffect.None,
                StatusTurnsLeft = 0
            })
            .ToList();

        data.Set(party.WithMembers(healedMembers));
        data.Set(player.SpendGold(totalCost));

        return CommandOutcome.Pure(data);
    }
}
