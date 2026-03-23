using Pocklings.GameLogic.Commands;
using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Events;

/// <summary>
/// Marker interface for all domain events produced by command execution.
///
/// Domain events represent named things that *happened* during a command —
/// as opposed to the resulting state, which describes what *is*.
///
/// Events are returned inside <see cref="CommandOutcome"/>
/// alongside the new <see cref="GameState"/>.
/// The client layer fires them after applying the new state, giving subscribers
/// instant (pre-await) feedback identical to optimistic prediction timing.
/// </summary>
public interface IDomainEvent { }
