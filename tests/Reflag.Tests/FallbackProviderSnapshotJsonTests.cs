using System.Text.Json;
using Reflag.Internal;
using Xunit;

namespace Reflag.Tests;

/// <summary>
/// The provider packages serialize snapshots without access to the SDK's internal JSON options.
/// </summary>
public sealed class FallbackProviderSnapshotJsonTests
{
    private static readonly FlagsFallbackProviderContext Context = new()
    {
        SecretKeyHash = "0123456789abcdef-fedcba9876543210",
    };

    private static readonly Lazy<JsonDocument> Parity = new(() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "evaluator-v2-parity.json"))));

    public static TheoryData<string, string> ProvidersAndSuites()
    {
        var data = new TheoryData<string, string>();
        foreach (var provider in new[] { "azure-blob", "redis", "s3", "gcs" })
        {
            foreach (var suite in Parity.Value.RootElement.GetProperty("suites").EnumerateArray())
            {
                data.Add(provider, suite.GetProperty("name").GetString()!);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(ProvidersAndSuites))]
    public async Task Provider_snapshots_match_the_sdk_snapshot_json(string providerName, string suiteName)
    {
        var collection = Parity.Value.RootElement.GetProperty("suites").EnumerateArray()
            .Single(item => item.GetProperty("name").GetString() == suiteName)
            .GetProperty("collection");
        var snapshot = new FlagsFallbackSnapshot
        {
            SchemaVersion = FlagsFallbackSnapshot.CurrentSchemaVersion,
            FlagStateVersion = 7,
            SavedAt = new DateTimeOffset(2026, 4, 16, 12, 0, 0, TimeSpan.Zero),
            Flags = JsonSerializer.Deserialize<FlagDefinition[]>(collection.GetProperty("flags").GetRawText(), ReflagJson.Options)!,
            Segments = JsonSerializer.Deserialize<SegmentDefinition[]>(collection.GetProperty("segments").GetRawText(), ReflagJson.Options)!,
        };
        var expected = JsonSerializer.Serialize(snapshot, ReflagJson.Options);
        var store = new MemoryStore();
        var provider = CreateProvider(providerName, store);

        await provider.SaveAsync(Context, snapshot);
        var loaded = await provider.LoadAsync(Context);

        Assert.Equal(expected, store.Content);
        Assert.Equal(expected, JsonSerializer.Serialize(loaded, ReflagJson.Options));
    }

    private static IFlagsFallbackProvider CreateProvider(string providerName, MemoryStore store)
    {
        return providerName switch
        {
            "azure-blob" => new AzureBlobFlagsFallbackProvider(new AzureBlobFallbackProviderOptions(), store),
            "redis" => new RedisFlagsFallbackProvider(new RedisFallbackProviderOptions(), store),
            "s3" => new S3FlagsFallbackProvider(new S3FallbackProviderOptions { Bucket = "bucket" }, store),
            "gcs" => new GcsFlagsFallbackProvider(new GcsFallbackProviderOptions { Bucket = "bucket" }, store),
            _ => throw new ArgumentOutOfRangeException(nameof(providerName)),
        };
    }

    private sealed class MemoryStore : IAzureBlobContainerClient, IRedisStringStore, IS3ObjectStore, IGcsObjectStore
    {
        public string? Content { get; private set; }

        Task<string?> IAzureBlobContainerClient.DownloadStringAsync(string blobName, CancellationToken cancellationToken)
        {
            return Task.FromResult(Content);
        }

        Task IAzureBlobContainerClient.UploadStringAsync(string blobName, string content, CancellationToken cancellationToken)
        {
            return Save(content);
        }

        Task<string?> IRedisStringStore.GetStringAsync(string key, CancellationToken cancellationToken)
        {
            return Task.FromResult(Content);
        }

        Task IRedisStringStore.SaveSnapshotAsync(string key, string value, int flagStateVersion, CancellationToken cancellationToken)
        {
            return Save(value);
        }

        Task<string?> IS3ObjectStore.GetStringAsync(string bucket, string key, CancellationToken cancellationToken)
        {
            return Task.FromResult(Content);
        }

        Task IS3ObjectStore.PutStringAsync(string bucket, string key, string value, CancellationToken cancellationToken)
        {
            return Save(value);
        }

        Task<string?> IGcsObjectStore.DownloadStringAsync(string bucket, string objectName, CancellationToken cancellationToken)
        {
            return Task.FromResult(Content);
        }

        Task IGcsObjectStore.UploadStringAsync(string bucket, string objectName, string content, CancellationToken cancellationToken)
        {
            return Save(content);
        }

        private Task Save(string content)
        {
            Content = content;
            return Task.CompletedTask;
        }
    }
}
