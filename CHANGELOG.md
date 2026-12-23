# Changelog

## [0.5.0](https://github.com/reflagcom/dotnet-sdk/compare/v0.4.2...v0.5.0) (2026-12-23)


### ⚠ BREAKING CHANGES

* ReflagFallbackProviders.AzureBlob, .Redis, .S3 and .Gcs are replaced by AzureBlobFallbackProvider.Create, RedisFallbackProvider.Create, S3FallbackProvider.Create and GcsFallbackProvider.Create in the new packages. The four *FallbackProviderOptions classes keep their names and members but move to the provider assemblies, so code that uses them must be recompiled.

### Features

* move storage-backed fallback providers into separate packages ([#31](https://github.com/reflagcom/dotnet-sdk/issues/31)) ([02a35d9](https://github.com/reflagcom/dotnet-sdk/commit/02a35d9e3229bb7ce17fbe92eedf6b8d17829093))

## [0.4.2](https://github.com/reflagcom/dotnet-sdk/compare/v0.4.1...v0.4.2) (2026-12-23)


### Bug Fixes

* let .NET Standard libraries set init-only properties on .NET 10 ([#32](https://github.com/reflagcom/dotnet-sdk/issues/32)) ([a71b3e2](https://github.com/reflagcom/dotnet-sdk/commit/a71b3e2e006cfd316a2b23712de520441fbd728d))
* report ReflagClient as the disposed object on .NET 10 ([#33](https://github.com/reflagcom/dotnet-sdk/issues/33)) ([43de9db](https://github.com/reflagcom/dotnet-sdk/commit/43de9db525bfc60670693c563aec4c71b2746f8c))

## [0.4.1](https://github.com/reflagcom/dotnet-sdk/compare/v0.4.0...v0.4.1) (2026-12-09)


### Bug Fixes

* prevent stale fallback snapshot writes ([#28](https://github.com/reflagcom/dotnet-sdk/issues/28)) ([cfa12df](https://github.com/reflagcom/dotnet-sdk/commit/cfa12df4d71215c036886669446767879387f80d))

## [0.4.0](https://github.com/reflagcom/dotnet-sdk/compare/v0.3.1...v0.4.0) (2026-12-02)


### Features

* improve developer ergonomics ([#23](https://github.com/reflagcom/dotnet-sdk/issues/23)) ([c30c11e](https://github.com/reflagcom/dotnet-sdk/commit/c30c11e3655fde8d34a0f147979f9046efab86c2))

## [0.3.1](https://github.com/reflagcom/dotnet-sdk/compare/v0.3.0...v0.3.1) (2026-11-24)


### Bug Fixes

* keep server-only flags out of protocol-v2 bootstrap ([#21](https://github.com/reflagcom/dotnet-sdk/issues/21)) ([6a749fb](https://github.com/reflagcom/dotnet-sdk/commit/6a749fb9fd3a9078b8250b6a18c1e7370860aadc))

## [0.3.0](https://github.com/reflagcom/dotnet-sdk/compare/v0.2.0...v0.3.0) (2026-11-17)


### ⚠ BREAKING CHANGES

* requires the /flags endpoint, changes the bootstrap payload (v2 browser SDKs only), diagnostic codes, fallback snapshot schema and storage keys, and replaces the v1 definition models.

### Features

* add structured scalar evaluation diagnostics ([#16](https://github.com/reflagcom/dotnet-sdk/issues/16)) ([6dfab7b](https://github.com/reflagcom/dotnet-sdk/commit/6dfab7b8776f26edbcdcfe0148c61dd1e820d82c))
* support multivariate flags and protocol v2 ([#19](https://github.com/reflagcom/dotnet-sdk/issues/19)) ([d1cd91f](https://github.com/reflagcom/dotnet-sdk/commit/d1cd91f8ce8269f7a28198d3be6331588e61362c))

## [0.2.0](https://github.com/reflagcom/dotnet-sdk/compare/v0.1.0...v0.2.0) (2026-09-15)


### Features

* support array targeting and evaluation diagnostics ([#12](https://github.com/reflagcom/dotnet-sdk/issues/12)) ([515706d](https://github.com/reflagcom/dotnet-sdk/commit/515706d06a9b48a993cf1be343685ce30103fa56))


### Bug Fixes

* preserve context types in check-event deduplication ([#13](https://github.com/reflagcom/dotnet-sdk/issues/13)) ([46abb21](https://github.com/reflagcom/dotnet-sdk/commit/46abb21736896e767f67a7c7dedd65e4cf3ca1c2))

## [0.1.0](https://github.com/reflagcom/dotnet-sdk/compare/v0.0.1...v0.1.0) (2026-05-27)


### Features

* include flag state version in bootstrap flags ([#11](https://github.com/reflagcom/dotnet-sdk/issues/11)) ([8202fe3](https://github.com/reflagcom/dotnet-sdk/commit/8202fe34c1044e3a50c56226cc1d465386307f28))


### Bug Fixes

* Update flag push sync to server SSE endpoint ([#9](https://github.com/reflagcom/dotnet-sdk/issues/9)) ([341fd5f](https://github.com/reflagcom/dotnet-sdk/commit/341fd5fb0576c846e59efdbe63637ec9cd2796c0))

## 0.0.1 (2026-04-16)


### Features

* initial commit ([d8dcfd4](https://github.com/reflagcom/dotnet-sdk/commit/d8dcfd4a282ce4ee3cc2f003992dd11264dd7e0d))


### Bug Fixes

* enforce disposed-client behavior consistently ([#4](https://github.com/reflagcom/dotnet-sdk/issues/4)) ([6200bae](https://github.com/reflagcom/dotnet-sdk/commit/6200baeb49ccd3d918aab157eab150292ed23406))
* run CI on release please pull requests ([#5](https://github.com/reflagcom/dotnet-sdk/issues/5)) ([e5a2af6](https://github.com/reflagcom/dotnet-sdk/commit/e5a2af68a243a6c188ad18c9f8f6eed91ef3a7e7))
* test .NET 8 ([#3](https://github.com/reflagcom/dotnet-sdk/issues/3)) ([cccbe73](https://github.com/reflagcom/dotnet-sdk/commit/cccbe738522a72ef2828fbd67f4ffb293b3122b0))

## Changelog

All notable changes to this package will be documented in this file.
