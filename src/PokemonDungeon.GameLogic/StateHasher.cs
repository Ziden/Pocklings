using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Pocklings.GameLogic.Commands;
using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic;

/// <summary>
/// Produces a deterministic hash of a <see cref="GameData"/> for client-server sync validation.
/// Serialises the state into the same JSON shape as the old <c>GameState</c> record so that
/// hash values remain comparable across the migration.
/// Uses SHA-256 via System.Security.Cryptography — available on all .NET and Godot/Mono targets.
/// </summary>
public static class StateHasher
{
    private static readonly JsonSerializerOptions _options = new()
    {
        WriteIndented        = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters           = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    /// <summary>
    /// Hashes the full game data. Builds a camelCase-keyed dictionary from all slices
    /// (including null entries) then SHA-256s the resulting JSON.
    /// </summary>
    public static string Hash(IGameData data)
    {
        // Build a dict with the same shape as the old serialised GameState record:
        // { "player":{...}, "party":{...}, ..., "floorMap": null }
        // Null values ARE included (no WhenWritingNull) to match the old behaviour.
        var obj = new Dictionary<string, object?>(GameData.Slices.Count);
        foreach (var slice in GameData.Slices)
        {
            var key = JsonNamingPolicy.CamelCase.ConvertName(slice.StorageKey);
            obj[key] = data.GetRaw(slice.SliceType);
        }
        var json  = JsonSerializer.Serialize(obj, _options);
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(json));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
