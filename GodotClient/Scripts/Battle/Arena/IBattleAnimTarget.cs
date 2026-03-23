using Pocklings.GameLogic.Models;

namespace Pocklings.GodotClient;

/// <summary>
/// Common interface implemented by both <see cref="BattleArena3D"/> and
/// <c>DungeonWorld3D</c>.  A <see cref="RoundFrame"/> groups all log entries
/// from one action; entries within the frame are animated concurrently via
/// <c>Task.WhenAll</c>, frames play sequentially.
/// </summary>
public interface IBattleAnimTarget
{
    Task PlayFrameAsync(RoundFrame frame);
}
