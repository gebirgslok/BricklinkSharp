# BricklinkSharp.Extensions.DependencyInjection

Dependency injection support for [BricklinkSharp](https://github.com/gebirgslok/BricklinkSharp), the typed C# client for the BrickLink marketplace API.

## Install

```
dotnet add package BricklinkSharp.Extensions.DependencyInjection
```

## Register the client

Credentials from code:

```csharp
services.AddBrickLinkClient(credentials =>
{
    credentials.ConsumerKey = "<Your Consumer Key>";
    credentials.ConsumerSecret = "<Your Consumer Secret>";
    credentials.TokenValue = "<Your Token>";
    credentials.TokenSecret = "<Your Token Secret>";
});
```

Credentials from configuration (`ConsumerKey`, `ConsumerSecret`, `TokenValue`, `TokenSecret`):

```csharp
services.AddBrickLinkClient(configuration.GetSection("Bricklink"));
```

Then inject `IBricklinkClient`:

```csharp
public class StockService(IBricklinkClient client) { /* ... */ }
```

## Behaviour

- `IBricklinkClient` is registered as transient on a named `HttpClient` from `IHttpClientFactory`. Both overloads return `IHttpClientBuilder`, so you can add handlers or Polly policies.
- An optional `IRequestHandler` registered in the container is picked up automatically.
- The client never reads `BricklinkClientConfiguration.Instance`. Incomplete Credentials throw `BricklinkMissingCredentialsException` on the first call.
- A per-call `credentials:` argument still wins over the registered Credentials.
- The package has the same version as `BricklinkSharp`.
