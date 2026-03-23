using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Commands;

/// <summary>
/// Execution context for a game command: the mutable player-state slice the command
/// Writes are tracked so the dispatcher knows which PlayFab keys to persist
/// and the client knows which slices were mutated for optimistic rollback.
///
/// Slices are identified by their CLR type — <c>typeof(Party)</c> is the key for the
/// Party slice — so no game-specific enum is needed in the framework.
///
/// The server dispatcher uses <see cref="WrittenTypes"/> to know which PlayFab keys
/// to persist. The client uses it for optimistic rollback.
/// </summary>
public interface IGameData
{
    /// <summary>Returns the data slice of type <typeparamref name="T"/>.</summary>
    T Get<T>() where T : class;

    /// <summary>Records an updated data slice of type <typeparamref name="T"/>.</summary>
    void Set<T>(T value) where T : class;

    /// <summary>
    /// Non-generic write, used when the slice type is only known at runtime
    /// (e.g. when iterating <see cref="GameData.Slices"/> in CheatResetSave).
    /// </summary>
    void SetUntyped(Type type, object value);

    /// <summary>CLR types of all slices written during this command's execution.</summary>
    IReadOnlySet<Type> WrittenTypes { get; }

    /// <summary>
    /// Non-generic read — returns the raw value for <paramref name="type"/> without
    /// an accessibility check. Used by persistence helpers that iterate all slices.
    /// Returns the pending write if present, otherwise the snapshot value.
    /// </summary>
    object? GetRaw(Type type);

}
