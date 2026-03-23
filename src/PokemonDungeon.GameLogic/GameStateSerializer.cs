using System.Text.Json;
using System.Text.Json.Serialization;
using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic;

/// <summary>Centralised JSON serialization for GameData and its sub-models.</summary>
public static class GameStateSerializer
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented          = false,
        PropertyNamingPolicy   = JsonNamingPolicy.CamelCase,
        Converters             = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    /// <summary>
    /// Deserializes a wire-format JSON string (produced by <see cref="GameData.ToWireDict"/>)
    /// directly into a fully-accessible <see cref="GameData"/>.
    /// </summary>
    public static GameData Deserialize(string json)
    {
        var doc  = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var dict = new Dictionary<Type, object?>();
        foreach (var slice in GameData.Slices)
        {
            var key = JsonNamingPolicy.CamelCase.ConvertName(slice.StorageKey);
            if (root.TryGetProperty(key, out var prop) && prop.ValueKind != JsonValueKind.Null)
                dict[slice.SliceType] = Deserialize(prop.GetRawText(), slice.SliceType);
        }
        return GameData.FromFull(dict);
    }

    /// <summary>Serializes any model slice to JSON using the shared options.</summary>
    public static string Serialize<T>(T model) => JsonSerializer.Serialize(model, Options);

    /// <summary>Deserializes a JSON string to a model slice using the shared options.</summary>
    public static T Deserialize<T>(string json) => JsonSerializer.Deserialize<T>(json, Options)!;

    /// <summary>
    /// Non-generic deserialize — used by slice-driven loops that only know the
    /// <see cref="GameSlice.SliceType"/> at runtime.
    /// </summary>
    public static object Deserialize(string json, Type type)
        => JsonSerializer.Deserialize(json, type, Options)!;

    /// <summary>
    /// Serializes a slice value whose concrete type is only known at runtime.
    /// Passes <paramref name="type"/> explicitly so polymorphic properties are
    /// emitted correctly (avoids T=object fallback).
    /// </summary>
    public static string SerializeSlice(object? value, Type type)
        => JsonSerializer.Serialize(value, type, Options);
}
