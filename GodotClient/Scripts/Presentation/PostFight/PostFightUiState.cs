using Pocklings.GodotClient.UiFramework.Core;
using System.Collections.Generic;

namespace Pocklings.GodotClient.Presentation.PostFight;

public enum PostFightOutcomeTone
{
    Neutral,
    Victory,
    Defeat
}

public sealed record PostFightUiState(
    string FloorText,
    string OutcomeText,
    PostFightOutcomeTone OutcomeTone,
    string KeyMomentText,
    bool ShowSuggestion,
    string SuggestionText,
    string RewardsText,
    bool ShowContinueButton,
    bool ShowDetailsButton,
    string DetailsButtonText,
    bool ShowLogPanel,
    IReadOnlyList<string> LogLines) : IUiState;
