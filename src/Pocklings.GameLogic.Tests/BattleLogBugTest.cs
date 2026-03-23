using NUnit.Framework;
using Pocklings.GameLogic.Battle;
using Pocklings.GameLogic.Models;
using System.Collections.Generic;

namespace Pocklings.GameLogic.Tests
{
    [TestFixture]
    public class BattleLogBugTest
    {
        [Test]
        public void Log_ShouldNotContainUnrelatedFainting()
        {
            // Setup: 3 monsters, only one in combat
            var playerParty = Party.Create(new[] {
                CreatureInstance.Create("player", "Hero", 100),
            });
            var enemyParty = Party.Create(new[] {
                CreatureInstance.Create("grub", "Grub", 50),
                CreatureInstance.Create("tetherclaw", "Tetherclaw", 50),
                CreatureInstance.Create("other", "Other", 50),
            });

            // Only "grub" should be in combat
            var combatPositions = new Dictionary<string, GridPos> {
                { "player", new GridPos(0,0) },
                { "grub", new GridPos(1,0) },
            };

            // Simulate a round
            var result = BattleEngine.ExecuteRound(
                playerParty,
                enemyParty,
                rngSeed: 42,
                rngCounter: 0,
                gambitCatalog: GambitCatalog.Default,
                effectHandlers: EffectHandlerRegistry.Default,
                phaseRegistry: TurnPhaseRegistry.Default,
                conditionEvaluators: ConditionEvaluatorRegistry.Default,
                targetSelectors: TargetSelectorRegistry.Default,
                combatPositions: combatPositions
            );

            // Check log for unrelated fainting
            var log = result.Log;
            Assert.False(log.Exists(entry => entry.ActorId == "tetherclaw" && entry.EventType == BattleEventType.Fainted),
                "Log should not contain unrelated Tetherclaw fainted event.");
        }
    }
}
