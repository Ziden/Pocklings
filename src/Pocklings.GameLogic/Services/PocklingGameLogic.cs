using Pocklings.GameLogic.Battle;
using Pocklings.GameLogic.Commands;
using Pocklings.GameLogic.Battle.Registries;
using Pocklings.GameLogic.Configs;
using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Services;

/// <summary>
/// Default <see cref="IGameLogic"/> for this game.
/// Each inner adapter is a thin shim over the existing static classes so those
/// classes need not change today; they can be rewritten or swapped without
/// touching any command.
///
/// Use <see cref="Default"/> as the singleton in production/tests.
/// Inject a custom instance in unit tests to control BattleEngine behaviour.
/// </summary>
public sealed class PocklingGameLogic : IGameLogic
{
    public static readonly PocklingGameLogic Default = new(
        BuiltInEffectHandlers.CreateRegistry(),
        BuiltInTurnPhases.CreateRegistry(),
        BuiltInConditionEvaluators.CreateRegistry(),
        BuiltInTargetSelectors.CreateRegistry());

    private readonly Dictionary<Type, object> _services;

    /// <summary>
    /// Creates a logic container with the provided registries.
    /// Use the parameterless <see cref="Default"/> singleton for production.
    /// Inject custom registries in unit tests that need to override engine behaviour.
    /// </summary>
    public PocklingGameLogic(
        IEffectHandlerRegistry effectHandlerRegistry,
        ITurnPhaseRegistry turnPhaseRegistry,
        IConditionEvaluatorRegistry conditionEvaluatorRegistry,
        ITargetSelectorRegistry targetSelectorRegistry)
    {
        _services = new()
        {
            [typeof(IBattleLogic)]  = new BattleLogicAdapter(
                effectHandlerRegistry, turnPhaseRegistry,
                conditionEvaluatorRegistry, targetSelectorRegistry),
            [typeof(IDungeonLogic)] = new DungeonLogicAdapter(),
            [typeof(IFloorLogic)]   = new FloorLogicAdapter(),
            [typeof(IStarterLogic)] = new StarterLogicAdapter(),
            // Also register raw registries so tests can observe or swap them via Get<T>().
            [typeof(IEffectHandlerRegistry)]      = effectHandlerRegistry,
            [typeof(ITurnPhaseRegistry)]           = turnPhaseRegistry,
            [typeof(IConditionEvaluatorRegistry)]  = conditionEvaluatorRegistry,
            [typeof(ITargetSelectorRegistry)]      = targetSelectorRegistry,
        };
    }

    public T Get<T>() where T : class
    {
        if (_services.TryGetValue(typeof(T), out var s)) return (T)s;
        throw new InvalidOperationException(
            $"Logic service '{typeof(T).Name}' not registered in PocklingGameLogic.");
    }

    // ── Adapters ──────────────────────────────────────────────────────────────

    private sealed class BattleLogicAdapter : IBattleLogic
    {
        private readonly IEffectHandlerRegistry     _effectHandlers;
        private readonly ITurnPhaseRegistry          _phaseRegistry;
        private readonly IConditionEvaluatorRegistry _conditionEvaluators;
        private readonly ITargetSelectorRegistry     _targetSelectors;

        public BattleLogicAdapter(
            IEffectHandlerRegistry effectHandlers,
            ITurnPhaseRegistry phaseRegistry,
            IConditionEvaluatorRegistry conditionEvaluators,
            ITargetSelectorRegistry targetSelectors)
        {
            _effectHandlers      = effectHandlers;
            _phaseRegistry       = phaseRegistry;
            _conditionEvaluators = conditionEvaluators;
            _targetSelectors     = targetSelectors;
        }

        public RoundResult ExecuteRound(
            Party playerParty, Party enemyParty,
            int rngSeed, int rngCounter, IGameConfigs configs,
            IReadOnlyDictionary<string, GridPos>? combatPositions = null)
            => BattleEngine.ExecuteRound(
                playerParty,
                enemyParty,
                rngSeed,
                rngCounter,
                configs.Get<IGambitCatalog>(),
                _effectHandlers,
                _phaseRegistry,
                _conditionEvaluators,
                _targetSelectors,
                combatPositions);
    }

    private sealed class DungeonLogicAdapter : IDungeonLogic
    {
        public Party GenerateEnemyParty(int floor, int seed, IGameConfigs configs)
            => DungeonGenerator.GenerateEnemyParty(floor, seed, configs.Get<ISpeciesCatalog>(), configs.Get<IGambitCatalog>());

        public int GoldRewardForFloor(int floor)
            => DungeonGenerator.GoldRewardForFloor(floor);
    }

    private sealed class FloorLogicAdapter : IFloorLogic
    {
        public GeneratedFloor Generate(int seed, int floor, IGameConfigs configs)
            => FloorGenerator.Generate(seed, floor, configs.Get<ISpeciesCatalog>(), configs.Get<IFloorPresetCatalog>(), configs.Get<IGambitCatalog>());
    }

    private sealed class StarterLogicAdapter : IStarterLogic
    {
        public CreatureInstance CreateCreature(string speciesId, IGameConfigs configs, int instanceIndex = 0)
            => StarterFactory.CreateCreature(speciesId, configs.Get<ISpeciesCatalog>(), configs.Get<IGambitCatalog>(), instanceIndex);
    }
}
