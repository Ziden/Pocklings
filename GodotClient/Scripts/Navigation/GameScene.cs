using Godot;

namespace Pocklings.GodotClient;

/// <summary>
/// Contract for <see cref="GameScene"/> subclasses.
/// Implement <c>RegisterEvents</c> to subscribe to <see cref="GameManager"/> events,
/// and <c>UnregisterEvents</c> to mirror every subscription with a removal.
/// The base class guarantees <c>RegisterEvents</c> is called in <c>_Ready</c> and
/// <c>UnregisterEvents</c> is called in <c>_ExitTree</c>.
/// </summary>
public interface IGameSceneEvents
{
    /// <summary>Subscribe to any <see cref="GameManager"/> events needed by this scene.</summary>
    void RegisterEvents();

    /// <summary>Mirror every subscription made in <see cref="RegisterEvents"/> with a removal.</summary>
    void UnregisterEvents();
}

/// <summary>
/// Base class for every scene root that reacts to <see cref="GameManager"/> events.
///
/// Seals <c>_Ready</c> and <c>_ExitTree</c> so subscribe/unsubscribe is always
/// balanced � subclasses can never orphan a handler.
///
/// Usage:
/// <code>
/// public partial class MyScene : GameScene
/// {
///     protected override void OnReady() { /* init nodes, wire buttons */ }
///
///     public override void RegisterEvents()
///     {
///         GameManager.Instance.StateChanged  += Refresh;
///         GameManager.Instance.CommandFailed += OnError;
///     }
///     public override void UnregisterEvents()
///     {
///         GameManager.Instance.StateChanged  -= Refresh;
///         GameManager.Instance.CommandFailed -= OnError;
///     }
/// }
/// </code>
/// </summary>
public abstract partial class GameScene : Control, IGameSceneEvents
{
    // -- Sealed Godot lifecycle -------------------------------------------------

    public sealed override void _Ready()
    {
        RegisterEvents();
        OnReady();
    }

    public sealed override void _ExitTree()
    {
        UnregisterEvents();
    }

    // -- Override points --------------------------------------------------------

    /// <summary>Called after <see cref="RegisterEvents"/>. Wire buttons, cache node refs, populate initial UI.</summary>
    protected virtual void OnReady() { }

    // Abstract so every subclass is forced to think about both sides.
    public abstract void RegisterEvents();
    public abstract void UnregisterEvents();
}
