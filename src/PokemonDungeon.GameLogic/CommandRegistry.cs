using System.Text.Json;
using System.Text.Json.Serialization;
using Pocklings.GameLogic.Commands;

namespace Pocklings.GameLogic;

/// <summary>
/// Deserializes IGameCommand instances by reflecting over all IGameCommand
/// implementations in this assembly.  Adding a new command class is sufficient —
/// no manual registration required.
/// </summary>
public static class CommandRegistry
{
    private static readonly JsonSerializerOptions _options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters           = { new JsonStringEnumConverter() }
    };

    // Discovered once at startup: maps Type.Name → Type for every IGameCommand.
    private static readonly Dictionary<string, Type> _types =
        typeof(IGameCommand).Assembly.GetTypes()
            .Where(t => !t.IsInterface && !t.IsAbstract &&
                        typeof(IGameCommand).IsAssignableFrom(t))
            .ToDictionary(t => t.Name);

    public static IGameCommand Deserialize(string commandType, string payloadJson)
    {
        if (!_types.TryGetValue(commandType, out var type))
            throw new NotSupportedException($"Unknown command type '{commandType}'.");

        return (IGameCommand)JsonSerializer.Deserialize(payloadJson, type, _options)!;
    }
}
