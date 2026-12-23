using System.Net;
using System.Text;
using System.Text.Json;
using Amazon.S3;
using Amazon.S3.Model;
using Reflag.Internal;

namespace Reflag;

public static class S3FallbackProvider
{
    public static IFlagsFallbackProvider Create(S3FallbackProviderOptions options)
    {
        FallbackProviderSupport.ThrowIfNull(options, nameof(options));
        FallbackProviderSupport.ThrowIfNullOrWhitespace(options.Bucket, nameof(options.Bucket));
        return new S3FlagsFallbackProvider(options);
    }
}

public sealed class S3FallbackProviderOptions
{
    public string Bucket { get; init; } = string.Empty;

    public IAmazonS3? Client { get; init; }

    public string? KeyPrefix { get; init; }
}

internal sealed class S3FlagsFallbackProvider : IFlagsFallbackProvider
{
    private const string DefaultKeyPrefix = "reflag/flags-fallback";
    private readonly string _bucket;
    private readonly IS3ObjectStore _store;
    private readonly string _keyPrefix;

    public S3FlagsFallbackProvider(S3FallbackProviderOptions options)
        : this(options, CreateStore(options))
    {
    }

    internal S3FlagsFallbackProvider(
        S3FallbackProviderOptions options,
        IS3ObjectStore store)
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
        var rawSnapshot = await _store.GetStringAsync(_bucket, BuildObjectKey(context.SecretKeyHash), cancellationToken).ConfigureAwait(false);
        return rawSnapshot is null
            ? null
            : JsonSerializer.Deserialize<FlagsFallbackSnapshot>(rawSnapshot, FallbackProviderSupport.JsonOptions);
    }

    public Task SaveAsync(
        FlagsFallbackProviderContext context,
        FlagsFallbackSnapshot snapshot,
        CancellationToken cancellationToken = default)
    {
        return _store.PutStringAsync(
            _bucket,
            BuildObjectKey(context.SecretKeyHash),
            JsonSerializer.Serialize(snapshot, FallbackProviderSupport.JsonOptions),
            cancellationToken);
    }

    internal string BuildObjectKey(string secretKeyHash)
    {
        return FallbackProviderSupport.BuildObjectName(_keyPrefix, secretKeyHash);
    }

    private static IS3ObjectStore CreateStore(S3FallbackProviderOptions options)
    {
        return new S3ObjectStoreAdapter(options.Client ?? new AmazonS3Client());
    }
}

internal interface IS3ObjectStore
{
    Task<string?> GetStringAsync(string bucket, string key, CancellationToken cancellationToken = default);

    Task PutStringAsync(string bucket, string key, string value, CancellationToken cancellationToken = default);
}

internal sealed class S3ObjectStoreAdapter(IAmazonS3 client) : IS3ObjectStore
{
    public async Task<string?> GetStringAsync(string bucket, string key, CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await client.GetObjectAsync(new GetObjectRequest
            {
                BucketName = bucket,
                Key = key,
            }, cancellationToken).ConfigureAwait(false);

            using var reader = new StreamReader(response.ResponseStream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 1024, leaveOpen: false);
            return await FallbackProviderSupport.ReadToEndAsync(reader, cancellationToken).ConfigureAwait(false);
        }
        catch (AmazonS3Exception error) when (
            error.StatusCode == HttpStatusCode.NotFound ||
            string.Equals(error.ErrorCode, "NoSuchKey", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
    }

    public Task PutStringAsync(string bucket, string key, string value, CancellationToken cancellationToken = default)
    {
        return client.PutObjectAsync(new PutObjectRequest
        {
            BucketName = bucket,
            Key = key,
            ContentBody = value,
            ContentType = "application/json",
        }, cancellationToken);
    }
}
