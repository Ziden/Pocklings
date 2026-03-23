using Pocklings.GameLogic.Events;

namespace Pocklings.ClientSdk;

/// <summary>
/// Routes <see cref="IDomainEvent"/> instances to strongly-typed handlers
/// without requiring callers to write <c>if (e is T)</c> chains.
///
/// Typical scene usage:
/// <code>
/// private DomainEventRouter _router = null!;
///
/// public override void _Ready()
/// {
///     _router = new DomainEventRouter()
///         .On&lt;PocklingFainted&gt;(e => PlayFaintAnimation(e.Nickname))
///         .On&lt;WaveCleared&gt;(e   => ShowVictoryBanner(e.Floor))
///         .On&lt;DungeonRunLost&gt;(_ => ShowDefeatScreen());
///
///     _gm.DomainEventFired += _router.Dispatch;
/// }
///
/// public override void _ExitTree()
/// {
///     _gm.DomainEventFired -= _router.Dispatch;
/// }
/// </code>
/// </summary>
public sealed class DomainEventRouter
{
    private readonly Dictionary<Type, List<Action<IDomainEvent>>> _handlers = new();

    /// <summary>
    /// Registers a typed handler for domain events of type <typeparamref name="T"/>.
    /// Multiple handlers for the same type are all called in registration order.
    /// Returns <c>this</c> for fluent chaining.
    /// </summary>
    public DomainEventRouter On<T>(Action<T> handler) where T : IDomainEvent
    {
        if (!_handlers.TryGetValue(typeof(T), out var list))
            _handlers[typeof(T)] = list = [];

        list.Add(e => handler((T)e));
        return this;
    }

    /// <summary>
    /// Dispatches an event to all handlers registered for its concrete type.
    /// Events with no registered handler are silently ignored.
    /// Pass this method directly to <c>DomainEventFired +=</c>.
    /// </summary>
    public void Dispatch(IDomainEvent e)
    {
        if (_handlers.TryGetValue(e.GetType(), out var list))
            foreach (var handler in list)
                handler(e);
    }
}
