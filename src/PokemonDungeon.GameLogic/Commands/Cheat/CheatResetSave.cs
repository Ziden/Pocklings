using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Commands;

/// <summary>
/// Dev-only privileged command: wipes the current account and returns a
/// brand-new game state (same as first login).
///
/// <see cref="IGameCommand.IsPrivileged"/> is <c>true</c> — the server dispatcher
/// rejects this in non-Development environments before touching PlayFab.
///
/// Client-side prediction calls <see cref="GameData.CreateNew"/> with the
/// existing AccountId, which is deterministic, so no rollback is expected.
/// </summary>
public sealed record CheatResetSave : IGameCommand
{
    public bool IsPrivileged => true;

    public IReadOnlySet<Type> RequiredData { get; } =
        new HashSet<Type>(GameData.Slices.Where(s => s.Persisted).Select(s => s.SliceType));

    public CommandOutcome Execute(IGameData data, IGameLogic logic, IGameConfigs configs)
    {
        var accountId = data.Get<PlayerState>().AccountId;
        var fresh     = GameData.CreateNew(accountId, configs);

        // Write every persisted slice so the dispatcher saves all of them.
        foreach (var slice in GameData.Slices.Where(s => s.Persisted))
            data.SetUntyped(slice.SliceType, fresh.GetRaw(slice.SliceType)!);

        return CommandOutcome.Pure(data);
    }
}
