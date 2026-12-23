using Reflag;

namespace PackageConsumer;

// These calls must be compiled against the netstandard2.0 assets, not the host's net10.0 assets.
public static class OptionsFactory
{
    public static ReflagClientOptions Client() => new() { Offline = true };
    public static AzureBlobFallbackProviderOptions AzureBlob() => new() { ContainerName = "test" };
    public static GcsFallbackProviderOptions Gcs() => new() { Bucket = "test" };
    public static RedisFallbackProviderOptions Redis() => new() { KeyPrefix = "test" };
    public static S3FallbackProviderOptions S3() => new() { Bucket = "test" };
}
