using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.GameLogic.Commands;

/// <summary>
/// Convenience overloads for <see cref="IGameCommand"/>.
/// </summary>
public static class GameCommandExtensions
{
    /// <summary>
    /// Executes the command against an existing <see cref="GameData"/> context.
    /// Uses the provided <paramref name="runtime"/> composition.
    /// Forks the data first so the original <paramref name="data"/> snapshot is never
    /// mutated by the command's <c>Set</c> calls - callers can safely compare the
    /// before/after states.
    /// </summary>
    public static CommandOutcome Execute(this IGameCommand command, GameData data, IGameRuntime runtime)
        => command.Execute(
            data.Fork(),
            runtime.Logic,
            runtime.Configs);

    /// <summary>
    /// Backward-compatible overload that routes through <see cref="PocklingGameRuntime.Default"/>.
    /// Prefer <see cref="Execute(IGameCommand, GameData, IGameRuntime)"/> in new code.
    /// </summary>
    public static CommandOutcome Execute(this IGameCommand command, GameData data)
        => command.Execute(data, PocklingGameRuntime.Default);
}
