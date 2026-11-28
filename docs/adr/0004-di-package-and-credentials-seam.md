# 0004: Dependency injection in a separate package; own Credentials never fall back to the global ones

Status: accepted

## Context
Clients resolved their Credentials from the global `BricklinkClientConfiguration.Instance`, so a `services.AddBrickLinkClient()` registration could only work by writing into that global, and two clients with different accounts were impossible.

## Decision
Dependency injection lives in `BricklinkSharp.Extensions.DependencyInjection` (netstandard2.0, versioned in lockstep with the core from the same tag), so the core keeps no `Microsoft.Extensions.*` dependency. The core gains a public `BricklinkClientFactory.Build` overload that takes a `Func<BricklinkCredentials>`. A client built with it resolves Credentials per call, then from that function, and never from `Instance`; missing Credentials throw a `BricklinkException`. The package registers a transient typed client through `IHttpClientFactory`, resolves an optional `IRequestHandler` from the container, and binds Credentials from `Action<BricklinkCredentials>` or a configuration section.

## Consequences
- `Instance` stays the default for clients built without a function, so non-DI users are unaffected.
- `IBricklinkClient` is no longer `IDisposable` (2.0.0 break, ADR 0001): `Dispose` only ever released the `HttpClient` that the parameterless `Build` created, so that overload now uses one shared static `HttpClient` and the client owns no resources. This keeps transient registration free of container-tracked disposables.
- Rejected: keeping `IDisposable` and documenting the root-provider caveat, DI in the core package (dependency for every consumer), copying registered Credentials into `Instance` (hidden global, one account only), and a silent fallback to `Instance` (hides a misconfigured registration).
