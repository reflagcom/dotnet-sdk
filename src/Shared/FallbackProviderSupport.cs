using System.Text.Json;
using System.Text.Json.Serialization;

namespace Reflag.Internal;

/// <summary>
/// Compiled into each fallback provider package, so the packages use only the public API of Reflag.RuntimeSDK.
/// </summary>
internal static class FallbackProviderSupport
{
    // The snapshot model types carry their own converters, so these match the options the SDK serializes with.
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static void ThrowIfNull<T>(T? value, string paramName) where T : class
    {
        if (value is null)
        {
            throw new ArgumentNullException(paramName);
        }
    }

    public static void ThrowIfNullOrWhitespace(string? value, string paramName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException($"{paramName} must be a non-empty string.", paramName);
        }
    }

    public static string BuildObjectName(string prefix, string secretKeyHash)
    {
        var fileName = $"flags-fallback-v2-{GetSecretKeyHashPrefix(secretKeyHash)}.json";
        return string.IsNullOrEmpty(prefix) ? fileName : $"{prefix}/{fileName}";
    }

    public static string NormalizeObjectPrefix(string? prefix, string defaultPrefix)
    {
        var effectivePrefix = string.IsNullOrWhiteSpace(prefix) ? defaultPrefix : prefix!.Trim();
        return effectivePrefix.Trim('/');
    }

    public static string NormalizeRedisPrefix(string? prefix, string defaultPrefix)
    {
        var effectivePrefix = string.IsNullOrWhiteSpace(prefix) ? defaultPrefix : prefix!.Trim();
        return effectivePrefix.TrimEnd(':');
    }

    public static string GetSecretKeyHashPrefix(string secretKeyHash)
    {
        return secretKeyHash.Length >= 16 ? secretKeyHash.Substring(0, 16) : secretKeyHash;
    }

    public static async Task<string> ReadToEndAsync(StreamReader reader, CancellationToken cancellationToken)
    {
#if NETSTANDARD2_0
        var read = reader.ReadToEndAsync();
        if (!read.IsCompleted)
        {
            var cancellation = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
            using var registration = cancellationToken.Register(
                static state => ((TaskCompletionSource<object?>)state!).TrySetResult(null),
                cancellation);

            if (read != await Task.WhenAny(read, cancellation.Task).ConfigureAwait(false))
            {
                throw new OperationCanceledException(cancellationToken);
            }
        }

        return await read.ConfigureAwait(false);
#else
        return await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
#endif
    }
}
