using Pocklings.GameLogic.Events;
using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Commands;

/// <summary>
/// The result of executing a game command: the mutated data context and any
/// domain events raised during execution.
///
/// Use <see cref="Pure"/> for commands that produce no observable events.
/// </summary>
public sealed record CommandOutcome(IGameData Result, IReadOnlyList<IDomainEvent> Events)
{
    /// <summary>Typed access to the <see cref="GameData"/> result (cast of <see cref="Result"/>).</summary>
    public GameData Data => (GameData)Result;

    /// <summary>Shorthand for commands that produce no domain events.</summary>
    public static CommandOutcome Pure(IGameData result)
        => new(result, Array.Empty<IDomainEvent>());
}
