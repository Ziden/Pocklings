using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Pocklings.GameLogic;
using Pocklings.GameLogic.Models;

namespace Pocklings.ClientSdk;

/// <summary>
/// Production HTTP client that talks to the backend REST API.
/// Thread-safe; share a single instance per application lifetime.
/// </summary>
public sealed class BackendHttpClient : IBackendClient
{
    private readonly HttpClient _http;
    private string? _jwt;

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters           = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public BackendHttpClient(HttpClient http)
    {
        _http = http;
    }

    public async Task LoginAsync(string sessionTicket, CancellationToken ct = default)
    {
        var response = await _http.PostAsJsonAsync("/session/login",
            new { sessionTicket }, _jsonOptions, ct);

        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadFromJsonAsync<LoginResponse>(_jsonOptions, ct);
        _jwt = body?.Token ?? throw new InvalidOperationException("No token in login response.");

        _http.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", _jwt);
    }

    public async Task<StateResult> GetStateAsync(CancellationToken ct = default)
    {
        var response = await _http.GetAsync("/game/state", ct);
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadFromJsonAsync<StateResponseEnvelope>(_jsonOptions, ct)
            ?? throw new InvalidOperationException("Empty state response.");

        var data = DeserializeData(body.State);
        return new StateResult(data, body.ServerHash);
    }

    public async Task<CommandServerResult> SendCommandAsync(
        string commandType,
        string payloadJson,
        string clientHash,
        CancellationToken ct = default)
    {
        var response = await _http.PostAsJsonAsync("/game/command",
            new { commandType, payloadJson, clientHash }, _jsonOptions, ct);

        if (response.StatusCode == HttpStatusCode.Conflict)
        {
            var conflict = await response.Content
                .ReadFromJsonAsync<ConflictEnvelope>(_jsonOptions, ct)
                ?? throw new InvalidOperationException("Empty conflict response.");

            var conflictData = DeserializeData(conflict.FullState);
            return new CommandServerResult(false, conflict.ServerHash, conflictData);
        }

        response.EnsureSuccessStatusCode();

        var ok = await response.Content
            .ReadFromJsonAsync<CommandResponseEnvelope>(_jsonOptions, ct)
            ?? throw new InvalidOperationException("Empty command response.");

        return new CommandServerResult(true, ok.ServerHash, null);
    }

    public async Task<bool> DevLoginAsync(CancellationToken ct = default)
    {
        HttpResponseMessage response;
        try
        {
            response = await _http.PostAsync("/dev/login", null, ct);
        }
        catch
        {
            return false;   // server unreachable or endpoint doesn't exist
        }

        if (!response.IsSuccessStatusCode)
            return false;

        var body = await response.Content.ReadFromJsonAsync<LoginResponse>(_jsonOptions, ct);
        _jwt = body?.Token;
        if (_jwt is null) return false;

        _http.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", _jwt);
        return true;
    }

    public async Task<BatchCommitClientResult> BatchCommitAsync(
        string startHash,
        IReadOnlyList<(string CommandType, string PayloadJson)> commands,
        string endHash,
        CancellationToken ct = default)
    {
        var payload = new
        {
            startHash,
            commands = commands.Select(c => new { commandType = c.CommandType, payloadJson = c.PayloadJson }).ToList(),
            endHash
        };

        var response = await _http.PostAsJsonAsync("/game/batch-commit", payload, _jsonOptions, ct);

        if (response.StatusCode == System.Net.HttpStatusCode.Conflict)
        {
            var conflict = await response.Content
                .ReadFromJsonAsync<BatchDesyncEnvelope>(_jsonOptions, ct)
                ?? throw new InvalidOperationException("Empty batch desync response.");

            var conflictData = DeserializeData(conflict.FullState);
            return new BatchCommitClientResult(false, conflict.ServerHash, conflictData);
        }

        response.EnsureSuccessStatusCode();

        var ok = await response.Content
            .ReadFromJsonAsync<BatchCommitOkEnvelope>(_jsonOptions, ct)
            ?? throw new InvalidOperationException("Empty batch commit response.");

        return new BatchCommitClientResult(true, ok.ServerHash, null);
    }

    private static GameData DeserializeData(JsonElement element)
    {
        var json = element.GetRawText();
        return GameStateSerializer.Deserialize(json);
    }

    // ── Response envelope types ──────────────────────────────────────────────

    private sealed record LoginResponse(string Token);
    private sealed record StateResponseEnvelope(JsonElement State, string ServerHash);
    private sealed record CommandResponseEnvelope(string ServerHash, IReadOnlyList<string> UpdatedSlices);
    private sealed record ConflictEnvelope(string Error, string ServerHash, JsonElement FullState);
    private sealed record BatchCommitOkEnvelope(string ServerHash, bool IsDesync);
    private sealed record BatchDesyncEnvelope(string Error, string ServerHash, JsonElement FullState);
}
