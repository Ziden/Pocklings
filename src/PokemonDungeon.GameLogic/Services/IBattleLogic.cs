using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Commands;
using Pocklings.GameLogic.Battle;

namespace Pocklings.GameLogic.Services;

/// <summary>Pure battle round computation. Wraps <see cref="BattleEngine"/>.</summary>
public interface IBattleLogic
{
    RoundResult ExecuteRound(
        Party     playerParty,
        Party     enemyParty,
        int       rngSeed,
        int       rngCounter,
        IGameConfigs configs,
        IReadOnlyDictionary<string, GridPos>? combatPositions = null);
}
