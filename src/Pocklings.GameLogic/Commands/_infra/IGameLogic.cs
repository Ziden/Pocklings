namespace Pocklings.GameLogic.Commands;

/// <summary>
/// Injectable container for pure computation services (e.g. IBattleLogic, IDungeonLogic).
///
/// The framework defines this interface; each game provides its own implementation
/// that registers all logic services needed by that game's commands.
///
/// Commands call <c>logic.Get&lt;IBattleLogic&gt;()</c> instead of directly invoking
/// static classes, making the logic mockable and the game portable.
/// </summary>
public interface IGameLogic
{
    /// <summary>Returns the registered logic service of type <typeparamref name="T"/>.</summary>
    T Get<T>() where T : class;
}
