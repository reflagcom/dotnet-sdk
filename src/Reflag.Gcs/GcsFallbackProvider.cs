using System.Net;
using System.Text;
using System.Text.Json;
using Google;
using Google.Cloud.Storage.V1;
using Reflag.Internal;

namespace Reflag;

public static class GcsFallbackProvider
{
    public static IFlagsFallbackProvider Create(GcsFallbackProviderOptions options)
    {
        FallbackProviderSupport.ThrowIfNull(options, nameof(options));
        FallbackProviderSupport.ThrowIfNullOrWhitespace(options.Bucket, nameof(options.Bucket));
        return new GcsFlagsFallbackProvider(options);
    }
}

public sealed class GcsFallbackProviderOptions
{
    public string Bucket { get; init; } = string.Empty;

    public StorageClient? Client { get; init; }

    public string? KeyPrefix { get; init; }
}

internal sealed class GcsFlagsFallbackProvider : IFlagsFallbackProvider
{
    private const string DefaultKeyPrefix = "reflag/flags-fallback";
    private readonly string _bucket;
    private readonly IGcsObjectStore _store;
    private readonly string _keyPrefix;

    public GcsFlagsFallbackProvider(GcsFallbackProviderOptions options)
        : this(options, CreateStore(options))
    {
    }

    internal GcsFlagsFallbackProvider(
        GcsFallbackProviderOptions options,
        IGcsObjectStore store)
    {
        FallbackProviderSupport.ThrowIfNull(options, nameof(options));
        FallbackProviderSupport.ThrowIfNull(store, nameof(store));
        FallbackProviderSupport.ThrowIfNullOrWhitespace(options.Bucket, nameof(options.Bucket));

        _bucket = options.Bucket;
        _store = store;
        _keyPrefix = FallbackProviderSupport.NormalizeObjectPrefix(options.KeyPrefix, DefaultKeyPrefix);
    }

    public async Task<FlagsFallbackSnapshot?> LoadAsync(
        FlagsFallbackProviderContext context,
        CancellationToken cancellationToken = default)
    {
        var rawSnapshot = await _store.DownloadStringAsync(_bucket, BuildObjectKey(context.SecretKeyHash), cancellationToken).ConfigureAwait(false);
        return rawSnapshot is null
            ? null
            : JsonSerializer.Deserialize<FlagsFallbackSnapshot>(rawSnapshot, FallbackProviderSupport.JsonOptions);
    }

    public Task SaveAsync(
        FlagsFallbackProviderContext context,
        FlagsFallbackSnapshot snapshot,
        CancellationToken cancellationToken = default)
    {
        return _store.UploadStringAsync(
            _bucket,
            BuildObjectKey(context.SecretKeyHash),
            JsonSerializer.Serialize(snapshot, FallbackProviderSupport.JsonOptions),
            cancellationToken);
    }

    internal string BuildObjectKey(string secretKeyHash)
    {
        return FallbackProviderSupport.BuildObjectName(_keyPrefix, secretKeyHash);
    }

    private static IGcsObjectStore CreateStore(GcsFallbackProviderOptions options)
    {
        return new GcsObjectStoreAdapter(options.Client ?? StorageClient.Create());
    }
}

internal interface IGcsObjectStore
{
    Task<string?> DownloadStringAsync(string bucket, string objectName, CancellationToken cancellationToken = default);

    Task UploadStringAsync(string bucket, string objectName, string content, CancellationToken cancellationToken = default);
}

internal sealed class GcsObjectStoreAdapter(StorageClient client) : IGcsObjectStore
{
    public async Task<string?> DownloadStringAsync(string bucket, string objectName, CancellationToken cancellationToken = default)
    {
        try
        {
            using var stream = new MemoryStream();
            await client.DownloadObjectAsync(bucket, objectName, stream, cancellationToken: cancellationToken).ConfigureAwait(false);
            return Encoding.UTF8.GetString(stream.ToArray());
        }
        catch (GoogleApiException error) when (
            error.HttpStatusCode == HttpStatusCode.NotFound ||
            error.Error?.Code == 404)
        {
            return null;
        }
    }

    public async Task UploadStringAsync(string bucket, string objectName, string content, CancellationToken cancellationToken = default)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(content));
        await client.UploadObjectAsync(bucket, objectName, "application/json", stream, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }
}
