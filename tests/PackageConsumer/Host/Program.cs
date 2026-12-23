using System;
using PackageConsumer;

if (OptionsFactory.Client().Offline != true ||
    OptionsFactory.AzureBlob().ContainerName != "test" ||
    OptionsFactory.Gcs().Bucket != "test" ||
    OptionsFactory.Redis().KeyPrefix != "test" ||
    OptionsFactory.S3().Bucket != "test")
{
    throw new InvalidOperationException("SDK options did not retain the values set by the library.");
}
