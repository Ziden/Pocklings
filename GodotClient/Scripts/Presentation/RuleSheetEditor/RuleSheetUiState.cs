using Pocklings.GodotClient.UiFramework.Core;
using System.Collections.Generic;

namespace Pocklings.GodotClient.Presentation.RuleSheetEditor;

/// <summary>
/// Fully-formatted view model for a single gambit card.
/// All display strings are pre-computed by <see cref="RuleSheetPresenter"/>
/// so the scene never touches game-logic types.
/// </summary>
public sealed record GambitCardViewModel(
    /// <summary>1-based display position in the execution-order list.</summary>
    int         Index,
    string      Name,
    string      EventLabel,
    string      ConditionText,
    string      ActionText,
    string      MetaText,
    /// <summary>Null when the gambit has no description, so the scene can skip the label.</summary>
    string?     Description
);

/// <summary>Immutable state for the gambit viewer screen.</summary>
public sealed record RuleSheetUiState(
    string                          Title,
    /// <summary>Gambits sorted in execution order (priority desc, then list position).</summary>
    IReadOnlyList<GambitCardViewModel> GambitCards,
    string?                         EmptyMessage = null
) : IUiState;
