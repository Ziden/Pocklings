using System.Text.Json.Serialization;

namespace Pocklings.GameLogic.Models;

/// <summary>
/// Lore entry describing one monster species for the in-game Species Catalog.
/// </summary>
public sealed record MonsterLoreEntry
{
    public string Name { get; init; } = string.Empty;
    public string Type { get; init; } = string.Empty;
    public string Role { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string Origin { get; init; } = string.Empty;
    public string Purpose { get; init; } = string.Empty;
    public string Nature { get; init; } = string.Empty;

    [JsonPropertyName("bond_hook")]
    public string BondHook { get; init; } = string.Empty;
}
