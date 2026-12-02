using Xunit;

namespace Reflag.Tests;

public sealed class FileFallbackProviderTests : IDisposable
{
    private static readonly FlagsFallbackProviderContext Context = new()
    {
        SecretKeyHash = "0123456789abcdef-fedcba9876543210",
    };

    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("reflag-fallback-");

    [Fact]
    public async Task SaveAsync_keeps_newer_versions_even_when_older_snapshots_have_later_timestamps()
    {
        var provider = CreateProvider();
        var other = CreateProvider();
        var savedAt = DateTimeOffset.UtcNow;
        await provider.SaveAsync(Context, Snapshot(3, savedAt));
        await other.SaveAsync(Context, Snapshot(2, savedAt.AddMinutes(1)));
        await other.SaveAsync(Context, Snapshot(null, savedAt.AddMinutes(1)));

        var loaded = Assert.IsType<FlagsFallbackSnapshot>(await provider.LoadAsync(Context));
        Assert.Equal(3, loaded.FlagStateVersion);
        Assert.Equal(savedAt, loaded.SavedAt);

        await other.SaveAsync(Context, Snapshot(3, savedAt.AddMinutes(2)));
        Assert.Equal(savedAt.AddMinutes(2), (await provider.LoadAsync(Context))!.SavedAt);
    }

    [Fact]
    public async Task Concurrent_writers_keep_the_highest_version_without_a_gap_for_readers()
    {
        var provider = CreateProvider();
        await provider.SaveAsync(Context, Snapshot(0));
        using var stop = new CancellationTokenSource();
        var reader = Task.Run(async () =>
        {
            var latest = 0;
            while (!stop.IsCancellationRequested)
            {
                var loaded = Assert.IsType<FlagsFallbackSnapshot>(await provider.LoadAsync(Context));
                Assert.True(loaded.FlagStateVersion >= latest);
                latest = loaded.FlagStateVersion!.Value;
            }
        });

        try
        {
            await Task.WhenAll(Enumerable.Range(1, 20).Reverse().Select(version =>
                Task.Run(() => CreateProvider().SaveAsync(Context, Snapshot(version)))));
        }
        finally
        {
            stop.Cancel();
            await reader;
        }

        Assert.Equal(20, (await provider.LoadAsync(Context))!.FlagStateVersion);
        Assert.Empty(_directory.EnumerateFiles("*.tmp-*"));
    }

    [Fact]
    public async Task SaveAsync_replaces_a_corrupt_snapshot()
    {
        var provider = CreateProvider();
        await provider.SaveAsync(Context, Snapshot(10));
        var path = Assert.Single(_directory.EnumerateFiles("*.json")).FullName;
        await File.WriteAllTextAsync(path, "{broken");
        await provider.SaveAsync(Context, Snapshot(1));
        Assert.Equal(1, (await provider.LoadAsync(Context))!.FlagStateVersion);
    }

    private IFlagsFallbackProvider CreateProvider() =>
        ReflagFallbackProviders.File(new FileFallbackProviderOptions { Directory = _directory.FullName });

    private static FlagsFallbackSnapshot Snapshot(int? version, DateTimeOffset? savedAt = null) => new()
    {
        SchemaVersion = FlagsFallbackSnapshot.CurrentSchemaVersion,
        FlagStateVersion = version,
        SavedAt = savedAt ?? DateTimeOffset.UtcNow,
    };

    public void Dispose() => _directory.Delete(recursive: true);
}
