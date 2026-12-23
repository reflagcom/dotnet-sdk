using System.Text.Json;
using Azure;
using Azure.Storage.Blobs;
using Reflag.Internal;

namespace Reflag;

public static class AzureBlobFallbackProvider
{
    public static IFlagsFallbackProvider Create(AzureBlobFallbackProviderOptions options)
    {
        FallbackProviderSupport.ThrowIfNull(options, nameof(options));
        return new AzureBlobFlagsFallbackProvider(options);
    }
}

public sealed class AzureBlobFallbackProviderOptions
{
    public BlobContainerClient? ContainerClient { get; init; }

    public string? ConnectionString { get; init; }

    public string? ContainerName { get; init; }

    public string? BlobNamePrefix { get; init; }
}

internal sealed class AzureBlobFlagsFallbackProvider : IFlagsFallbackProvider
{
    private const string DefaultBlobNamePrefix = "reflag/flags-fallback";
    private readonly IAzureBlobContainerClient _containerClient;
    private readonly string _blobNamePrefix;

    public AzureBlobFlagsFallbackProvider(AzureBlobFallbackProviderOptions options)
        : this(options, CreateContainerClient(options))
    {
    }

    internal AzureBlobFlagsFallbackProvider(
        AzureBlobFallbackProviderOptions options,
        IAzureBlobContainerClient containerClient)
    {
        FallbackProviderSupport.ThrowIfNull(options, nameof(options));
        FallbackProviderSupport.ThrowIfNull(containerClient, nameof(containerClient));

        _containerClient = containerClient;
        _blobNamePrefix = FallbackProviderSupport.NormalizeObjectPrefix(options.BlobNamePrefix, DefaultBlobNamePrefix);
    }

    public async Task<FlagsFallbackSnapshot?> LoadAsync(
        FlagsFallbackProviderContext context,
        CancellationToken cancellationToken = default)
    {
        var blobName = BuildBlobName(context.SecretKeyHash);
        var rawSnapshot = await _containerClient.DownloadStringAsync(blobName, cancellationToken).ConfigureAwait(false);
        return rawSnapshot is null
            ? null
            : JsonSerializer.Deserialize<FlagsFallbackSnapshot>(rawSnapshot, FallbackProviderSupport.JsonOptions);
    }

    public async Task SaveAsync(
        FlagsFallbackProviderContext context,
        FlagsFallbackSnapshot snapshot,
        CancellationToken cancellationToken = default)
    {
        var blobName = BuildBlobName(context.SecretKeyHash);
        var rawSnapshot = JsonSerializer.Serialize(snapshot, FallbackProviderSupport.JsonOptions);
        await _containerClient.UploadStringAsync(blobName, rawSnapshot, cancellationToken).ConfigureAwait(false);
    }

    internal string BuildBlobName(string secretKeyHash)
    {
        return FallbackProviderSupport.BuildObjectName(_blobNamePrefix, secretKeyHash);
    }

    private static IAzureBlobContainerClient CreateContainerClient(AzureBlobFallbackProviderOptions options)
    {
        if (options.ContainerClient is not null)
        {
            return new AzureBlobContainerClientAdapter(options.ContainerClient);
        }

        if (string.IsNullOrWhiteSpace(options.ContainerName))
        {
            throw new ArgumentException("ContainerName must be provided when ContainerClient is not supplied.", nameof(options));
        }

        var connectionString = options.ConnectionString ?? Environment.GetEnvironmentVariable("AZURE_STORAGE_CONNECTION_STRING");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("Azure Blob fallback provider requires ConnectionString or AZURE_STORAGE_CONNECTION_STRING when ContainerClient is not supplied.");
        }

        return new AzureBlobContainerClientAdapter(new BlobContainerClient(connectionString, options.ContainerName));
    }
}

internal interface IAzureBlobContainerClient
{
    Task<string?> DownloadStringAsync(string blobName, CancellationToken cancellationToken = default);

    Task UploadStringAsync(string blobName, string content, CancellationToken cancellationToken = default);
}

internal sealed class AzureBlobContainerClientAdapter(BlobContainerClient containerClient) : IAzureBlobContainerClient
{
    public async Task<string?> DownloadStringAsync(string blobName, CancellationToken cancellationToken = default)
    {
        try
        {
            var blobClient = containerClient.GetBlobClient(blobName);
            var response = await blobClient.DownloadContentAsync(cancellationToken).ConfigureAwait(false);
            return response.Value.Content.ToString();
        }
        catch (RequestFailedException error) when (error.Status == 404)
        {
            return null;
        }
    }

    public async Task UploadStringAsync(string blobName, string content, CancellationToken cancellationToken = default)
    {
        await containerClient.CreateIfNotExistsAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        var blobClient = containerClient.GetBlobClient(blobName);
        await blobClient.UploadAsync(
            BinaryData.FromString(content),
            overwrite: true,
            cancellationToken).ConfigureAwait(false);
    }
}
