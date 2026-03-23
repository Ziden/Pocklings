namespace Pocklings.GameLogic.Commands;

/// <summary>
/// Contract for all game commands.
///
/// Commands are pure functions: read mutable player-state via <paramref name="data"/>,
/// call pure computation via <paramref name="logic"/>, look up read-only definitions
/// via <paramref name="configs"/>, then return a <see cref="CommandOutcome"/> with
/// the updated state and any domain events raised.
///
/// <see cref="RequiredData"/> declares the CLR types of state slices the command
/// reads or writes. The server dispatcher loads only those types from storage;
/// accessing an undeclared type throws at runtime.
///
/// The extension method <see cref="GameCommandExtensions.Execute(IGameCommand, Models.GameState)"/>
/// wraps a full state with the default logic/configs, keeping all existing tests unchanged.
/// </summary>
public interface IGameCommand
{
    /// <summary>
    /// Identifies this command for JSON serialization.
    /// Defaults to the concrete type name — override only when the class name
    /// cannot be used directly (e.g. in test fakes).
    /// </summary>
    string CommandType => GetType().Name;

    /// <summary>CLR types of the data slices this command reads or writes.</summary>
    IReadOnlySet<Type> RequiredData { get; }

    /// <summary>
    /// When <c>true</c> the server dispatcher rejects this command unless it is
    /// running in a Development environment. Defaults to <c>false</c>.
    /// Use this for cheat/debug commands that must never run in production.
    /// </summary>
    bool IsPrivileged => false;

    /// <summary>
    /// Executes the command and returns the outcome.
    /// </summary>
    /// <param name="data">Mutable player-state slices declared in <see cref="RequiredData"/>.</param>
    /// <param name="logic">Pure computation services (battle engine, dungeon generator, …).</param>
    /// <param name="configs">Read-only configuration catalogs (species, moves, shop items, …).</param>
    CommandOutcome Execute(IGameData data, IGameLogic logic, IGameConfigs configs);
}
