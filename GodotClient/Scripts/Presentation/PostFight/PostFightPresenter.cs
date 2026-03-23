using Pocklings.GameLogic.Models;
using Pocklings.GodotClient.UiFramework.Core;
using System.Collections.Generic;

namespace Pocklings.GodotClient.Presentation.PostFight;

public sealed class PostFightPresenter
    : IUiPresenter<GameData, PostFightIntent, PostFightUiState, PostFightEffect>
{
    private bool _logVisible;

    public void Reset()
    {
        _logVisible = false;
    }

    public PostFightUiState BuildState(GameData state)
    {
        var run = state.Get<DungeonRun>();
        var map = state.Get<DungeonFloorMap>();
        int floor = run.CurrentFloor;
        bool won = run.Status == RunStatus.Won;
        bool lost = run.Status == RunStatus.Lost;

        string floorText = $"Floor {floor} - Results";
        string outcomeText = won ? $"Win! Floor {floor} cleared." : "Defeat.";
        var tone = won ? PostFightOutcomeTone.Victory : lost ? PostFightOutcomeTone.Defeat : PostFightOutcomeTone.Neutral;

        string keyMoment = ExtractKeyMoment(map.LastRoundLog);
        string suggestion = BuildSuggestion(state, won);
        string rewards = $"Gold earned this run: {run.GoldEarnedThisRun}";

        bool showContinue = won;
        bool showDetails = state.Player.MaxFloorReached >= 1;
        string detailsText = _logVisible ? "Hide Details" : "Details";

        var logLines = new List<string>(map.LastRoundLog.Count);
        foreach (var entry in map.LastRoundLog)
            logLines.Add(entry.Description);

        return new PostFightUiState(
            floorText,
            outcomeText,
            tone,
            keyMoment,
            !string.IsNullOrEmpty(suggestion),
            suggestion,
            rewards,
            showContinue,
            showDetails,
            detailsText,
            _logVisible,
            logLines);
    }

    public PostFightEffect? HandleIntent(GameData state, PostFightIntent intent)
    {
        return intent switch
        {
            PostFightIntent.ContinuePressed when state.Get<DungeonRun>().Status == RunStatus.Won
                => new PostFightEffect.AdvanceFloorAndNavigate(PostFightRoutes.QuickPrep),
            PostFightIntent.HubPressed
                => new PostFightEffect.NavigateTo(PostFightRoutes.Hub),
            PostFightIntent.ToggleDetailsPressed
                => ToggleDetails(),
            _ => null
        };
    }

    public void OnEffectFailed(string error)
    {
        // No presenter state mutation needed currently.
    }

    private PostFightEffect? ToggleDetails()
    {
        _logVisible = !_logVisible;
        return null;
    }

    private static string ExtractKeyMoment(IReadOnlyList<BattleLogEntry> log)
    {
        for (int i = log.Count - 1; i >= 0; i--)
        {
            var entry = log[i];
            if (entry.EventType is BattleEventType.Fainted or BattleEventType.StatusApplied)
                return entry.Description;
        }

        for (int i = log.Count - 1; i >= 0; i--)
        {
            if (log[i].EventType == BattleEventType.Attack)
                return log[i].Description;
        }

        return log.Count > 0 ? log[^1].Description : "No events recorded.";
    }

    private static string BuildSuggestion(GameData state, bool won)
    {
        int woundedCount = 0;
        for (int i = 0; i < Party.TotalSlots; i++)
        {
            var creature = state.Get<Party>().GetSlot(i);
            if (creature != null && !creature.IsFainted && creature.CurrentHp < creature.MaxHp / 2)
                woundedCount++;
        }

        if (!won) return "Tip: heal your party at the Shop before the next run.";
        if (woundedCount >= 2) return "Tip: consider a safer preset for low-HP allies.";
        return "";
    }
}
