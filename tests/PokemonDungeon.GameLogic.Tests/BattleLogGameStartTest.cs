using Xunit;
using Pocklings.GameLogic.Battle;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.GameLogic.Tests
{
    public class BattleLogGameStartTest
    {
        [Fact]
        public void Log_ShouldNotContainUnrelatedFainting_OnGameStart()
        {
            // Use the same starter party and enemy generation as the game
            var (starterParty, _) = StarterFactory.CreateStarterParty();
            var enemyParty = DungeonGenerator.GenerateEnemyParty(floor: 1, seed: 42);

            // Simulate a round as at game start
            var result = BattleEngine.ExecuteRound(
                starterParty,
                enemyParty,
                rngSeed: 42,
                rngCounter: 0);

            // Check log for unrelated fainting (e.g., Tetherclaw)
            var log = result.Log;
            var unrelatedFaint = log.FirstOrDefault(entry => entry.EventType == BattleEventType.Fainted && entry.ActorId == "tetherclaw");
            Assert.Null(unrelatedFaint);
        }
    }
}
