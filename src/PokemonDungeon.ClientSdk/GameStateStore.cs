using Pocklings.GameLogic.Models;

namespace Pocklings.ClientSdk;

/// <summary>
/// Reactive projection of <see cref="GameState"/> broken into per-slice
/// <see cref="ReactiveProperty{T}"/> fields.
///
/// Scenes subscribe only to the slices they need — a command that only
/// modifies <see cref="Party"/> will not wake up anything subscribed to
/// <see cref="DungeonRun"/>.
///
/// <see cref="Apply"/> is <c>internal</c>; only <see cref="GameClient"/>
/// (same assembly) can push updates.
/// </summary>
public sealed class GameStateStore
{
    public ReactiveProperty<PlayerState> Player    { get; } = new(new PlayerState());
    public ReactiveProperty<Party>       Party     { get; } = new(new Party());
    public ReactiveProperty<Roster>      Roster    { get; } = new(new Roster());
    public ReactiveProperty<DungeonRun>  DungeonRun { get; } = new(new DungeonRun());

    /// <summary>
    /// Pushes new slice values from <paramref name="data"/> into every reactive property.
    /// Each <see cref="ReactiveProperty{T}"/> fires <c>Changed</c> only if
    /// its slice actually differs from the previous value.
    /// </summary>
    internal void Apply(GameData data)
    {
        Player.Value     = data.Get<PlayerState>();
        Party.Value      = data.Get<Party>();
        Roster.Value     = data.Get<Roster>();
        DungeonRun.Value = data.Get<DungeonRun>();
    }
}
