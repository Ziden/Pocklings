using Pocklings.GameLogic;
using Pocklings.GameLogic.Commands;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.Backend.Services;

/// <summary>
/// Development-only drop-in for <see cref="IPlayFabService"/> that persists game
/// state as JSON files on disk instead of calling the real PlayFab Server API.
///
/// Files are written to <c>{ContentRootPath}/dev-save/{playFabId}/{Key}.json</c>.
///
/// <see cref="AuthenticateSessionTicketAsync"/> accepts any ticket value and always
/// returns <see cref="DevPlayerId"/> — no PlayFab credentials required.
/// </summary>
public sealed class LocalFilePlayFabService : IPlayFabService
{
    /// <summary>Fixed player ID used for all local dev sessions.</summary>
    public const string DevPlayerId = "dev-player-001";

    private readonly string                               _saveDir;
    private readonly ILogger<LocalFilePlayFabService>     _logger;
    private readonly IGameRuntime                         _runtime;

    public LocalFilePlayFabService(
        IWebHostEnvironment env,
        ILogger<LocalFilePlayFabService> logger,
        IGameRuntime? runtime = null)
    {
        _saveDir = Path.Combine(env.ContentRootPath, "dev-save");
        _logger  = logger;
        _runtime = runtime ?? PocklingGameRuntime.Default;
        Directory.CreateDirectory(_saveDir);
    }

    // ── IPlayFabService ───────────────────────────────────────────────────────

    /// <summary>Accepts any session ticket; always resolves to <see cref="DevPlayerId"/>.</summary>
    public Task<string> AuthenticateSessionTicketAsync(string sessionTicket)
        => Task.FromResult(DevPlayerId);

    public Task<GameData> LoadGameDataAsync(string playFabId)
    {
        var dir  = PlayerDir(playFabId);
        var data = _runtime.CreateNewData(playFabId);
        if (!Directory.Exists(dir))
        {
            _logger.LogInformation("[DevSave] No existing save for '{Id}' — returning defaults.", playFabId);
            return Task.FromResult(data);
        }

        foreach (var slice in GameData.Slices.Where(s => s.Persisted))
        {
            var file = SliceFile(playFabId, slice.StorageKey);
            if (!File.Exists(file)) continue;
            var json = File.ReadAllText(file);
            data.SetUntyped(slice.SliceType, GameStateSerializer.Deserialize(json, slice.SliceType));
        }

        _logger.LogInformation("[DevSave] Loaded state for '{Id}'.", playFabId);
        return Task.FromResult(data.Fork());
    }

    public Task SaveChangedSlicesAsync(string playFabId, GameData data, IReadOnlySet<Type> changedSlices)
    {
        Directory.CreateDirectory(PlayerDir(playFabId));

        foreach (var slice in GameData.Slices.Where(s => s.Persisted && changedSlices.Contains(s.SliceType)))
        {
            var json = GameStateSerializer.SerializeSlice(data.GetRaw(slice.SliceType), slice.SliceType);
            File.WriteAllText(SliceFile(playFabId, slice.StorageKey), json);
            _logger.LogDebug("[DevSave] Wrote slice '{Key}' for '{Id}'.", slice.StorageKey, playFabId);
        }

        return Task.CompletedTask;
    }

    public async Task<GameData> CreateNewGameDataAsync(string playFabId)
    {
        // Wipe any existing save so the fresh state is a clean write.
        var dir = PlayerDir(playFabId);
        if (Directory.Exists(dir))
            Directory.Delete(dir, recursive: true);

        var data         = _runtime.CreateNewData(playFabId);
        var allPersisted = GameData.Slices.Where(s => s.Persisted).Select(s => s.SliceType).ToHashSet();
        await SaveChangedSlicesAsync(playFabId, data, allPersisted);

        _logger.LogInformation("[DevSave] Created new save for '{Id}'.", playFabId);
        return data;
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private string PlayerDir(string playFabId)
        => Path.Combine(_saveDir, playFabId);

    private string SliceFile(string playFabId, string key)
        => Path.Combine(PlayerDir(playFabId), $"{key}.json");
}
