---
github_issue: 46
status: in-progress
created: 2026-11-15
---

# RFC 0007: Dependency injection package

## Summary
Add `BricklinkSharp.Extensions.DependencyInjection` with `services.AddBrickLinkClient(...)`. To make that possible without a hidden global, the core gains a `BricklinkClientFactory.Build` overload that takes a `Func<BricklinkCredentials>`, and `IBricklinkClient` stops being `IDisposable`. Decisions are recorded in [ADR 0004](../adr/0004-di-package-and-credentials-seam.md).

## Motivation
Clients resolve Credentials from the global `BricklinkClientConfiguration.Instance`, so a DI registration could only write into that global, and two accounts in one process are impossible. `IBricklinkClient : IDisposable` exists only to release the `HttpClient` that the parameterless `Build` creates, which makes transient DI registrations leave container-tracked disposables. The core must stay free of `Microsoft.Extensions.*` dependencies for non-DI users.

## Proposal

**Core (`BricklinkSharp.Client`)**
- New `BricklinkClientFactory.Build(HttpClient httpClient, Func<BricklinkCredentials> credentialsProvider, IRequestHandler? requestHandler = null)`.
- Credentials resolve per call (`credentials:`), then from the function, then, only for clients built without a function, from `Instance`. A client built with a function never reads `Instance`; missing Credentials throw `BricklinkException`.
- `IBricklinkClient` drops `IDisposable`. `BricklinkClient` loses the finalizer, `Dispose` and `_disposeHttpClient`. The parameterless `Build` uses one shared static `HttpClient`.

**`BricklinkSharp.Extensions.DependencyInjection`** (netstandard2.0, lockstep version, same tag)
- `AddBrickLinkClient(this IServiceCollection, Action<BricklinkCredentials>)` and `AddBrickLinkClient(this IServiceCollection, IConfigurationSection)`; both return `IHttpClientBuilder`.
- Registers a named `HttpClient` through `IHttpClientFactory` and a transient `IBricklinkClient` built with the public overload; resolves an optional `IRequestHandler` from the container.
- Credentials come from `IOptions<BricklinkCredentials>`; all four parts are validated lazily on first resolve.
- References `Microsoft.Extensions.DependencyInjection.Abstractions`, `Microsoft.Extensions.Http`, `Microsoft.Extensions.Options.ConfigurationExtensions` at 8.0.x.

## Phases

### Phase 1 — Core seam and non-disposable client
Goal: core exposes the credentials function overload and `IBricklinkClient` is no longer disposable; everything builds and passes.
- [x] 1.1 Add the `Build(HttpClient, Func<BricklinkCredentials>, IRequestHandler?)` overload; thread the function through `BricklinkRequestExecutorOptions` so a function-built client never reads `Instance`
- [x] 1.2 Throw `BricklinkException` when a function-built client has no usable Credentials
- [x] 1.3 Remove `IDisposable` from `IBricklinkClient` and the finalizer/`Dispose`/`_disposeHttpClient` from `BricklinkClient`; parameterless `Build` uses a shared static `HttpClient`
- [x] 1.4 Replace `using var client` in tests and demos
- [x] 1.5 Tests: function Credentials signed into the request, per-call wins, no fallback to `Instance`, missing Credentials throw
- [x] 1.6 `CHANGELOG.md`: `Added` (overload) and `Removed` (`IDisposable`, 2.0.0 break)

### Phase 2 — DI package and tests
Goal: the new package builds and its tests pass, with no network.
- [x] 2.1 Create `BricklinkSharp.Extensions.DependencyInjection` project (netstandard2.0, `Directory.Build.props` version) and add it to `BricklinkSharp.sln`
- [x] 2.2 `AddBrickLinkClient` overloads (`Action<BricklinkCredentials>` and `IConfigurationSection`), returning `IHttpClientBuilder`
- [x] 2.3 Optional `IRequestHandler` resolution; lazy Credentials validation on first resolve
- [x] 2.4 Create `BricklinkSharp.Extensions.DependencyInjection.Tests` (NUnit, fake primary handler via `ConfigurePrimaryHttpMessageHandler`)
- [x] 2.5 Tests: registered Credentials in `Authorization`, per-call wins, missing Credentials throw without `Instance` fallback, `IRequestHandler` picked up, configuration-section binding
- [x] 2.6 `CHANGELOG.md` `Added` entry for the package

### Phase 3 — Docs, demo and release
Goal: users can find and use the package, and a tag releases both packages.
- [ ] 3.1 README section for `AddBrickLinkClient`
- [ ] 3.2 Package README for the NuGet page, wired into the new project
- [ ] 3.3 `BricklinkSharp.Demos/DependencyInjectionDemo.cs`
- [ ] 3.4 `release.yml` and `Build/` scripts: check tag against both packages, test both, push both to NuGet, attach to the GitHub Release
- [ ] 3.5 Update `CLAUDE.md` project layout and release notes for the second package

## Risks & alternatives
- Removing `IDisposable` breaks `using var client` call sites; acceptable in the deliberate 2.0.0 break (ADR 0001) and listed in the changelog.
- The shared static `HttpClient` cannot refresh DNS on netstandard2.0 without a restart; low risk for a single host.
- Lockstep versioning publishes a DI package version without changes when only the core changes; accepted for simpler releases.
- Rejected: DI in the core package, copying Credentials into `Instance`, silent fallback to `Instance`, keeping `IDisposable` (see ADR 0004).

## Out of scope
- Trimming the core target frameworks to `netstandard2.0;net8.0;net10.0` (separate PR with a `Removed` changelog entry).
- Rate limiting or request counting for the 5000/day limit.
- `ValidateOnStart` and keyed or multi-account registrations.
