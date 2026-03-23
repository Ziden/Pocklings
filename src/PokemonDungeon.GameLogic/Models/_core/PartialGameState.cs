using System.Collections.Frozen;
using System.Text.Json;
using Pocklings.GameLogic.Commands;
using Pocklings.GameLogic.Services;

namespace Pocklings.GameLogic.Models;

// ── Slice registry ────────────────────────────────────────────────────────────

/// <summary>
/// Describes one top-level <see cref="GameData"/> slice: how to identify it,
/// (de)serialize it, and whether it is persisted to the backend store.
/// </summary>
/// <param name="StorageKey">PlayFab data-key name (PascalCase, matches the convenience property on <see cref="GameData"/>).</param>
/// <param name="SliceType">Runtime <see cref="Type"/> used for type-keyed access and JSON serialization.</param>
/// <param name="NullDefault">Value returned by <see cref="GameData.Get{T}"/> when the raw slice is null (FloorMap only).</param>
/// <param name="Persisted">False for slices not written to the backend store (e.g. FloorMap which is regenerated per-floor).</param>
public sealed record GameSlice(
    string  StorageKey,
    Type    SliceType,
    object? NullDefault = null,
    bool    Persisted   = true);

// ── GameData ──────────────────────────────────────────────────────────────────

/// <summary>
/// Standard implementation of <see cref="IGameData"/>.
///
/// Self-standing: holds all slice values in a plain <c>Dictionary&lt;Type, object?&gt;</c>.
/// Slices are identified by CLR type — <c>typeof(Party)</c> is the key for the
/// Party slice — so no game-specific enum crosses the command boundary.
///
/// <see cref="FromFull(Dictionary{Type,object?})"/> is used by the load/deserialize path
/// (all slices accessible). <see cref="Restrict"/> is used by the server dispatcher
/// (only the types declared in <see cref="IGameCommand.RequiredData"/> are accessible).
///
/// All writes are tracked in <see cref="WrittenTypes"/>. <see cref="ToWireDict"/>
/// produces the JSON-serializable representation used for HTTP transport and hashing.
/// </summary>
public sealed class GameData : IGameData
{
    private readonly Dictionary<Type, object?> _data;       // current snapshot of all slice values
    private readonly IReadOnlySet<Type>         _accessible;
    private readonly Dictionary<Type, object>   _writes = new();

    // ── Slice registry ────────────────────────────────────────────────────────

    /// <summary>
    /// Single source of truth for all top-level state slices.
    /// Adding a new slice requires only: a new named convenience property below, and a new
    /// entry here. <see cref="GameData"/>, <see cref="Backend.Services.CommandDispatcher"/> and
    /// <c>PlayFabService</c> all derive their behaviour from this list automatically.
    /// </summary>
    public static readonly IReadOnlyList<GameSlice> Slices =
    [
        new(nameof(Player),     typeof(PlayerState)),
        new(nameof(Party),      typeof(Party)),
        new(nameof(Roster),     typeof(Roster)),
        new(nameof(DungeonRun), typeof(DungeonRun)),
        new(nameof(FloorMap),   typeof(DungeonFloorMap),
            NullDefault: new DungeonFloorMap(), Persisted: false),
    ];

    /// <summary>Look up a slice by its CLR data type.</summary>
    public static readonly IReadOnlyDictionary<Type, GameSlice> SliceByType =
        Slices.ToDictionary(s => s.SliceType);

    private static readonly FrozenSet<Type> _allTypes =
        Slices.Select(s => s.SliceType).ToFrozenSet();

    // ── Constructor ───────────────────────────────────────────────────────────

    private GameData(Dictionary<Type, object?> data, IReadOnlySet<Type> accessible)
    {
        _data       = data;
        _accessible = accessible;
    }

    // ── Convenience slice properties ──────────────────────────────────────────

    /// <summary>Typed shortcut to the <see cref="PlayerState"/> slice.</summary>
    public PlayerState     Player     => Get<PlayerState>();
    /// <summary>Typed shortcut to the <see cref="Models.Party"/> slice.</summary>
    public Party           Party      => Get<Party>();
    /// <summary>Typed shortcut to the <see cref="Models.Roster"/> slice.</summary>
    public Roster          Roster     => Get<Roster>();
    /// <summary>Typed shortcut to the <see cref="Models.DungeonRun"/> slice.</summary>
    public DungeonRun      DungeonRun => Get<DungeonRun>();
    /// <summary>Typed shortcut to the <see cref="DungeonFloorMap"/> slice (never null; returns empty map if not set).</summary>
    public DungeonFloorMap FloorMap   => Get<DungeonFloorMap>();

    // ── Factory helpers ───────────────────────────────────────────────────────

    /// <summary>
    /// Builds a <see cref="GameData"/> from a pre-computed type-keyed dictionary —
    /// all data types are accessible. Used by deserialization and tests.
    /// </summary>
    public static GameData FromFull(Dictionary<Type, object?> data)
        => new(data, _allTypes);

    /// <summary>
    /// Convenience overload that routes through <see cref="PocklingGameRuntime.Default"/>.
    /// </summary>
    public static GameData CreateNew(string accountId)
        => PocklingGameRuntime.Default.CreateNewData(accountId);

    /// <summary>
    /// Bootstraps a brand-new game for <paramref name="accountId"/>.
    /// </summary>
    public static GameData CreateNew(string accountId, IGameConfigs configs)
    {
        var starter = StarterFactory.CreateStarterParty(configs.Get<ISpeciesCatalog>(), configs.Get<IGambitCatalog>());
        var data = new Dictionary<Type, object?>
        {
            [typeof(PlayerState)]     = new PlayerState { AccountId = accountId },
            [typeof(Party)]           = starter.party,
            [typeof(Roster)]          = starter.roster,
            [typeof(DungeonRun)]      = new DungeonRun { IsActive = false },
            [typeof(DungeonFloorMap)] = null
        };
        return new(data, _allTypes);
    }

    /// <summary>
    /// Creates a new <see cref="GameData"/> with all current writes merged into the
    /// base data and a fresh write set. Used by <see cref="ClientSdk.GameClient"/>
    /// to fork the local state before passing it to a command.
    /// </summary>
    public GameData Fork()
    {
        if (_writes.Count == 0)
            return new GameData(_data, _accessible);

        var merged = new Dictionary<Type, object?>(_data);
        foreach (var (k, v) in _writes) merged[k] = v;
        return new GameData(merged, _accessible);
    }

    /// <summary>
    /// Returns a new <see cref="GameData"/> with the given slice value replaced.
    /// All types remain accessible. Useful for constructing test states without
    /// C# record <c>with</c> expressions.
    /// </summary>
    public GameData With<T>(T value) where T : class
    {
        var merged = new Dictionary<Type, object?>(_data);
        foreach (var (k, v) in _writes) merged[k] = v;
        merged[typeof(T)] = value;
        return new GameData(merged, _allTypes);
    }

    // ── Wire format ───────────────────────────────────────────────────────────

    /// <summary>
    /// Builds a camelCase-keyed dictionary of all slice values, including nulls,
    /// suitable for JSON serialization as the HTTP response body or hash input.
    /// Keys match the old <c>GameState</c> JSON shape exactly (e.g. <c>"player"</c>,
    /// <c>"floorMap"</c>), so the hash algorithm is backward-compatible.
    /// </summary>
    public Dictionary<string, object?> ToWireDict()
    {
        var merged = new Dictionary<Type, object?>(_data);
        foreach (var (k, v) in _writes) merged[k] = v;

        var dict = new Dictionary<string, object?>(Slices.Count);
        foreach (var slice in Slices)
        {
            var key = JsonNamingPolicy.CamelCase.ConvertName(slice.StorageKey);
            dict[key] = merged.GetValueOrDefault(slice.SliceType);
        }
        return dict;
    }

    // ── IGameData ─────────────────────────────────────────────────────────────

    public T Get<T>() where T : class
    {
        var type = typeof(T);
        if (!_accessible.Contains(type))
            throw new InvalidOperationException(
                $"'{type.Name}' was not declared in RequiredData — add it before accessing.");

        if (_writes.TryGetValue(type, out var written))
            return (T)written;

        if (!_data.TryGetValue(type, out var value))
            throw new InvalidOperationException(
                $"No GameData slice registered for type '{type.Name}'.");

        // For nullable slices (e.g. FloorMap), return NullDefault instead of null
        // so callers always get a safe non-null value from a typed Get<T>() call.
        if (value is null && SliceByType.TryGetValue(type, out var sliceDef) && sliceDef.NullDefault is T nd)
            return nd;

        return (T)value!;
    }

    public void Set<T>(T value) where T : class => SetUntyped(typeof(T), value);

    public void SetUntyped(Type type, object value)
    {
        if (!_accessible.Contains(type))
            throw new InvalidOperationException(
                $"'{type.Name}' is not accessible — add it to RequiredData before writing.");
        _writes[type] = value;
    }

    public IReadOnlySet<Type> WrittenTypes => new HashSet<Type>(_writes.Keys);

    /// <inheritdoc/>
    public object? GetRaw(Type type)
    {
        if (_writes.TryGetValue(type, out var w)) return w;
        _data.TryGetValue(type, out var d);
        return d;
    }

    /// <summary>
    /// Returns a view of this <see cref="GameData"/> restricted to
    /// <paramref name="accessibleTypes"/>. The underlying snapshot is shared
    /// (no copy); writes still go into a fresh write-set.
    /// Used by server dispatchers to enforce <see cref="IGameCommand.RequiredData"/>.
    /// </summary>
    public GameData Restrict(IReadOnlySet<Type> accessibleTypes)
        => new(_data, accessibleTypes);
}
