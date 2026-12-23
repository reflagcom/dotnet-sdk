#!/usr/bin/env bash
set -euo pipefail

# Run from the repository root after building the solution in Release mode.
# Restore each package on its own, without reusing a cached SDK of the same version.
cache=$(mktemp -d)
trap 'rm -rf "$cache"' EXIT
version=$(<version.txt)
consumer=tests/PackageConsumer

pack_and_check() {
  local suffix=${1:-} expected=${2:-}
  local project="Reflag$suffix" package="Reflag.RuntimeSDK$suffix"
  dotnet pack "src/$project/$project.csproj" --configuration Release --no-build -o artifacts

  echo "Checking $package $version"
  dotnet restore "$consumer/Restore/Restore.csproj" --packages "$cache" \
    --configfile "$consumer/NuGet.Config" \
    -p:PackageUnderTest="$package" -p:VersionUnderTest="$version"

  # Check the resolved graph, including transitive dependencies, for each framework.
  jq -er --arg expected "$expected" --arg core "Reflag.RuntimeSDK/$version" '
    .targets | to_entries[] | .key as $framework | .value |
    [keys[] | split("/")[0] | select(IN("Azure.Storage.Blobs", "Google.Cloud.Storage.V1",
                                      "StackExchange.Redis", "AWSSDK.S3"))] as $storage |
    if has($core) | not then error("\($framework): missing \($core)")
    elif $storage != ([$expected] - [""]) then
      error("\($framework): expected storage SDKs [\($expected)], got \($storage)")
    else "\($framework): OK" end
  ' "$consumer/Restore/obj/project.assets.json"
}

# Pack the core first so each provider can restore it from the local feed.
pack_and_check
pack_and_check .AzureBlob Azure.Storage.Blobs
pack_and_check .Gcs Google.Cloud.Storage.V1
pack_and_check .Redis StackExchange.Redis
pack_and_check .S3 AWSSDK.S3

# A library can compile against one package asset while the app loads another.
for framework in netstandard2.0 net8.0; do
  echo "Running $framework consumer in a .NET 10 host"
  NUGET_PACKAGES="$cache" dotnet run --project "$consumer/Host" --configuration Release \
    -p:LibraryFramework="$framework" -p:VersionUnderTest="$version"
done
