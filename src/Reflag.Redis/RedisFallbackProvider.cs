using System.Text.Json;
using Reflag.Internal;
using StackExchange.Redis;

namespace Reflag;

public static class RedisFallbackProvider
{
    public static IFlagsFallbackProvider Create(RedisFallbackProviderOptions? options = null)
    {
        return new RedisFlagsFallbackProvider(options ?? new RedisFallbackProviderOptions());
    }
}

public sealed class RedisFallbackProviderOptions
{
    public IDatabase? Database { get; init; }

    public IConnectionMultiplexer? ConnectionMultiplexer { get; init; }

    public string? ConnectionString { get; init; }

    public string? KeyPrefix { get; init; }
}

internal sealed class RedisFlagsFallbackProvider : IFlagsFallbackProvider
{
    private const string DefaultKeyPrefix = "reflag:flags-fallback";
    private readonly IRedisStringStore _store;
    private readonly string _keyPrefix;

    public RedisFlagsFallbackProvider(RedisFallbackProviderOptions options)
        : this(options, CreateStore(options))
    {
    }

    internal RedisFlagsFallbackProvider(
        RedisFallbackProviderOptions options,
        IRedisStringStore store)
    {
        FallbackProviderSupport.ThrowIfNull(options, nameof(options));
        FallbackProviderSupport.ThrowIfNull(store, nameof(store));

        _store = store;
        _keyPrefix = FallbackProviderSupport.NormalizeRedisPrefix(options.KeyPrefix, DefaultKeyPrefix);
    }

    public async Task<FlagsFallbackSnapshot?> LoadAsync(
        FlagsFallbackProviderContext context,
        CancellationToken cancellationToken = default)
    {
        var rawSnapshot = await _store.GetStringAsync(BuildRedisKey(context.SecretKeyHash), cancellationToken).ConfigureAwait(false);
        return string.IsNullOrEmpty(rawSnapshot)
            ? null
            : JsonSerializer.Deserialize<FlagsFallbackSnapshot>(rawSnapshot!, FallbackProviderSupport.JsonOptions);
    }

    public Task SaveAsync(
        FlagsFallbackProviderContext context,
        FlagsFallbackSnapshot snapshot,
        CancellationToken cancellationToken = default)
    {
        return _store.SaveSnapshotAsync(
            BuildRedisKey(context.SecretKeyHash),
            JsonSerializer.Serialize(snapshot, FallbackProviderSupport.JsonOptions),
            snapshot.FlagStateVersion ?? -1,
            cancellationToken);
    }

    internal string BuildRedisKey(string secretKeyHash)
    {
        return $"{_keyPrefix}:v2:{FallbackProviderSupport.GetSecretKeyHashPrefix(secretKeyHash)}";
    }

    private static IRedisStringStore CreateStore(RedisFallbackProviderOptions options)
    {
        if (options.Database is not null)
        {
            return new RedisDatabaseAdapter(options.Database);
        }

        if (options.ConnectionMultiplexer is not null)
        {
            return new RedisDatabaseAdapter(options.ConnectionMultiplexer.GetDatabase());
        }

        var connectionString = options.ConnectionString ?? Environment.GetEnvironmentVariable("REDIS_URL");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("Redis fallback provider requires ConnectionString or REDIS_URL when Database/ConnectionMultiplexer is not supplied.");
        }

        return new LazyRedisStringStore(connectionString);
    }
}

internal interface IRedisStringStore
{
    Task<string?> GetStringAsync(string key, CancellationToken cancellationToken = default);

    Task SaveSnapshotAsync(string key, string value, int flagStateVersion, CancellationToken cancellationToken = default);
}

internal sealed class RedisDatabaseAdapter(IDatabase database) : IRedisStringStore
{
    // Compare and write on the server so different SDK processes cannot race.
    private const string SaveSnapshotScript = """
        local current = redis.call('GET', KEYS[1])
        if current then
            local ok, snapshot = pcall(cjson.decode, current)
            if ok and type(snapshot) == 'table' and snapshot.schemaVersion == 2 then
                local version = snapshot.flagStateVersion
                if type(version) == 'number' and version >= 0
                    and version <= 2147483647 and version % 1 == 0
                    and version > tonumber(ARGV[2]) then
                    return 0
                end
            end
        end
        redis.call('SET', KEYS[1], ARGV[1])
        return 1
        """;

    public async Task<string?> GetStringAsync(string key, CancellationToken cancellationToken = default)
    {
        var result = await database.StringGetAsync(key).ConfigureAwait(false);
        return result.IsNull ? null : result.ToString();
    }

    public Task SaveSnapshotAsync(string key, string value, int flagStateVersion, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return database.ScriptEvaluateAsync(SaveSnapshotScript, [key], [value, flagStateVersion], CommandFlags.NoScriptCache);
    }
}

internal sealed class LazyRedisStringStore(string connectionString) : IRedisStringStore
{
    private readonly object _gate = new();
    private Task<RedisConnectionHandle>? _connectionTask;

    public async Task<string?> GetStringAsync(string key, CancellationToken cancellationToken = default)
    {
        var handle = await GetHandleAsync().ConfigureAwait(false);
        return await handle.Store.GetStringAsync(key, cancellationToken).ConfigureAwait(false);
    }

    public async Task SaveSnapshotAsync(string key, string value, int flagStateVersion, CancellationToken cancellationToken = default)
    {
        var handle = await GetHandleAsync().ConfigureAwait(false);
        await handle.Store.SaveSnapshotAsync(key, value, flagStateVersion, cancellationToken).ConfigureAwait(false);
    }

    private Task<RedisConnectionHandle> GetHandleAsync()
    {
        lock (_gate)
        {
            return _connectionTask ??= ConnectAsync(connectionString);
        }
    }

    private static async Task<RedisConnectionHandle> ConnectAsync(string connectionString)
    {
        var multiplexer = await ConnectionMultiplexer.ConnectAsync(connectionString).ConfigureAwait(false);
        return new RedisConnectionHandle(multiplexer, new RedisDatabaseAdapter(multiplexer.GetDatabase()));
    }

    private sealed record RedisConnectionHandle(IConnectionMultiplexer Multiplexer, IRedisStringStore Store);
}
