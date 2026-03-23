namespace Pocklings.ClientSdk;

/// <summary>
/// A single observable value that fires <see cref="Changed"/> only when the stored
/// value is replaced with a non-equal one.
///
/// Write access is <c>internal</c> so only <see cref="GameStateStore"/> (same assembly)
/// can mutate it — scenes and tests can only subscribe and read.
///
/// Equality is determined by <see cref="EqualityComparer{T}.Default"/>, which uses
/// record / value-equality for the GameLogic model records automatically.
/// </summary>
public sealed class ReactiveProperty<T>
{
    private T _value;

    /// <summary>The current value.</summary>
    public T Value
    {
        get => _value;
        internal set
        {
            if (EqualityComparer<T>.Default.Equals(_value, value)) return;
            _value = value;
            Changed?.Invoke(value);
        }
    }

    /// <summary>Fires with the new value whenever <see cref="Value"/> changes.</summary>
    public event Action<T>? Changed;

    public ReactiveProperty(T initial) => _value = initial;
}
