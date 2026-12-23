using System.Text.Json;
using Reflag.Internal;

namespace Reflag;

public static class ReflagFallbackProviders
{
    /// <summary>A value-only fallback for Boolean flags. Static values do not identify authored variants.</summary>
    public static IFlagsFallbackProvider Static(IReadOnlyDictionary<string, bool> flags)
    {
        ThrowHelpers.ThrowIfNull(flags, nameof(flags));
        return new StaticFlagsFallbackProvider(FlagValueConversion.ToJsonOverrides(flags));
    }

    /// <summary>A value-only fallback with arbitrary JSON-serializable values.</summary>
    public static IFlagsFallbackProvider Static(IReadOnlyDictionary<string, object?> flags)
    {
        ThrowHelpers.ThrowIfNull(flags, nameof(flags));
        return new StaticFlagsFallbackProvider(FlagValueConversion.ToJsonOverrides(flags));
    }

    public static IFlagsFallbackProvider File(FileFallbackProviderOptions? options = null)
    {
        return new FileFlagsFallbackProvider(options ?? new FileFallbackProviderOptions());
    }

    private sealed class StaticFlagsFallbackProvider(IReadOnlyDictionary<string, JsonElement> flags) : IFlagsFallbackProvider
    {
        public Task<FlagsFallbackSnapshot?> LoadAsync(
            FlagsFallbackProviderContext context,
            CancellationToken cancellationToken = default)
        {
            var snapshot = new FlagsFallbackSnapshot
            {
                SchemaVersion = FlagsFallbackSnapshot.CurrentSchemaVersion,
                Source = "static",
                SavedAt = DateTimeOffset.UtcNow,
                Flags = flags.Select(pair => new FlagDefinition
                {
                    Key = pair.Key,
                    SourceVersionId = $"static:{pair.Key}",
                    Variants = new Dictionary<string, JsonElement>(StringComparer.Ordinal)
                    {
                        ["default"] = pair.Value,
                    },
                    Rules =
                    [
                        new FlagRuleDefinition
                        {
                            Id = "default",
                            Filter = new FlagConstantFilterDefinition { Value = true },
                            Result = new FlagVariantRuleResultDefinition { VariantKey = "default" },
                        },
                    ],
                }).ToArray(),
            };

            return Task.FromResult<FlagsFallbackSnapshot?>(snapshot);
        }

        public Task SaveAsync(
            FlagsFallbackProviderContext context,
            FlagsFallbackSnapshot snapshot,
            CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }
    }

    private sealed class FileFlagsFallbackProvider(FileFallbackProviderOptions options) : IFlagsFallbackProvider
    {
        private readonly string _directory = options.Directory ?? Path.Combine(Environment.CurrentDirectory, ".reflag");

        public async Task<FlagsFallbackSnapshot?> LoadAsync(
            FlagsFallbackProviderContext context,
            CancellationToken cancellationToken = default)
        {
            var path = BuildPath(context.SecretKeyHash);
            try
            {
                // Windows readers must allow the writer to replace the open file.
                using var stream = global::System.IO.File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
                return await JsonSerializer.DeserializeAsync<FlagsFallbackSnapshot>(stream, ReflagJson.Options, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (FileNotFoundException)
            {
                return null;
            }
            catch (DirectoryNotFoundException)
            {
                return null;
            }
        }

        public async Task SaveAsync(
            FlagsFallbackProviderContext context,
            FlagsFallbackSnapshot snapshot,
            CancellationToken cancellationToken = default)
        {
            Directory.CreateDirectory(_directory);
            var path = BuildPath(context.SecretKeyHash);
            var tempPath = $"{path}.tmp-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}-{Guid.NewGuid():N}";

            try
            {
                using (var stream = global::System.IO.File.Create(tempPath))
                {
                    await JsonSerializer.SerializeAsync(stream, snapshot, ReflagJson.Options, cancellationToken)
                        .ConfigureAwait(false);
                }

                using var writerLock = await AcquireWriterLockAsync($"{path}.write-lock", cancellationToken).ConfigureAwait(false);
                FlagsFallbackSnapshot? current;
                try
                {
                    current = await LoadAsync(context, cancellationToken).ConfigureAwait(false);
                }
                catch (JsonException)
                {
                    current = null; // A corrupt file must not block recovery.
                }

                if (current is { SchemaVersion: FlagsFallbackSnapshot.CurrentSchemaVersion, FlagStateVersion: >= 0 } &&
                    (snapshot.FlagStateVersion ?? -1) < current.FlagStateVersion.Value)
                {
                    return;
                }

                cancellationToken.ThrowIfCancellationRequested();
                if (global::System.IO.File.Exists(path))
                {
                    global::System.IO.File.Replace(tempPath, path, destinationBackupFileName: null);
                }
                else
                {
                    global::System.IO.File.Move(tempPath, path);
                }
            }
            finally
            {
                global::System.IO.File.Delete(tempPath);
            }
        }

        private static async Task<FileStream> AcquireWriterLockAsync(string lockPath, CancellationToken cancellationToken)
        {
            for (var attempt = 0; ; attempt++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    // Leave the lock file in place; closing the handle releases the lock.
                    return global::System.IO.File.Open(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                }
                catch (IOException) when (attempt < 100)
                {
                    await Task.Delay(20, cancellationToken).ConfigureAwait(false);
                }
            }
        }

        private string BuildPath(string secretKeyHash)
        {
            return Path.Combine(_directory, BuildSnapshotFileName(secretKeyHash));
        }
    }

    private static string BuildSnapshotFileName(string secretKeyHash)
    {
        return $"flags-fallback-v2-{GetSecretKeyHashPrefix(secretKeyHash)}.json";
    }

    private static string GetSecretKeyHashPrefix(string secretKeyHash)
    {
        return secretKeyHash.Length >= 16 ? secretKeyHash.Substring(0, 16) : secretKeyHash;
    }
}
