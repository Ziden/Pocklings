namespace Pocklings.GameLogic.Models;

/// <summary>Top-level player account state.</summary>
public sealed record PlayerState
{
    public string AccountId     { get; init; } = string.Empty;
    public int    Gold          { get; init; }
    public int    MaxFloorReached { get; init; }
    public int    TotalRunsCompleted { get; init; }


    // ── Helpers ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Validates the player can afford <paramref name="cost"/> and returns a new
    /// <see cref="PlayerState"/> with that amount deducted.  Throws
    /// <see cref="InvalidOperationException"/> if funds are insufficient.
    /// </summary>
    public PlayerState SpendGold(int cost)
    {
        if (Gold < cost)
            throw new InvalidOperationException($"Not enough gold. Need {cost}, have {Gold}.");
        return this with { Gold = Gold - cost };
    }
}
