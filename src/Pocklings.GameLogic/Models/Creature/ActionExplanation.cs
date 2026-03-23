namespace Pocklings.GameLogic.Models;

/// <summary>
/// Explains which gambit drove an action.
/// </summary>
public sealed record ActionExplanation(
    string GambitId,
    string GambitName,
    string GambitDescription,
    GambitEvent TriggerEvent
);
