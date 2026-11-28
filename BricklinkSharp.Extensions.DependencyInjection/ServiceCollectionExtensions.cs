#region License
// Copyright (c) 2020 Jens Eisenbach
//
// Permission is hereby granted, free of charge, to any person
// obtaining a copy of this software and associated documentation
// files (the "Software"), to deal in the Software without
// restriction, including without limitation the rights to use,
// copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the
// Software is furnished to do so, subject to the following
// conditions:
//
// The above copyright notice and this permission notice shall be
// included in all copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND,
// EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES
// OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
// NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT
// HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY,
// WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING
// FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR
// OTHER DEALINGS IN THE SOFTWARE.
#endregion

using System;
using System.Net.Http;
using BricklinkSharp.Client;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace BricklinkSharp.Extensions.DependencyInjection;

/// <summary>
/// Registers <see cref="IBricklinkClient"/> with the container. Call an <c>AddBrickLinkClient</c> overload once: the
/// Credentials live in the shared <c>IOptions&lt;BricklinkCredentials&gt;</c>, so repeated calls or other
/// <c>Configure&lt;BricklinkCredentials&gt;</c> registrations merge into the same Credentials.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>Name of the <see cref="HttpClient"/> registered for <see cref="IBricklinkClient"/>.</summary>
    public const string HttpClientName = "BricklinkSharp";

    /// <summary>
    /// Registers a transient <see cref="IBricklinkClient"/> whose default Credentials come from
    /// <paramref name="configureCredentials"/>. It never reads <c>BricklinkClientConfiguration.Instance</c>;
    /// incomplete Credentials throw <see cref="BricklinkMissingCredentialsException"/> on the first call.
    /// </summary>
    public static IHttpClientBuilder AddBrickLinkClient(this IServiceCollection services,
        Action<BricklinkCredentials> configureCredentials)
    {
        if (services == null)
        {
            throw new ArgumentNullException(nameof(services));
        }

        if (configureCredentials == null)
        {
            throw new ArgumentNullException(nameof(configureCredentials));
        }

        services.AddOptions<BricklinkCredentials>().Configure(configureCredentials);
        return RegisterClientAndHttpClient(services);
    }

    /// <summary>
    /// Registers a transient <see cref="IBricklinkClient"/> whose default Credentials are bound from
    /// <paramref name="configurationSection"/> (<c>ConsumerKey</c>, <c>ConsumerSecret</c>, <c>TokenValue</c>,
    /// <c>TokenSecret</c>).
    /// </summary>
    public static IHttpClientBuilder AddBrickLinkClient(this IServiceCollection services,
        IConfigurationSection configurationSection)
    {
        if (services == null)
        {
            throw new ArgumentNullException(nameof(services));
        }

        if (configurationSection == null)
        {
            throw new ArgumentNullException(nameof(configurationSection));
        }

        services.AddOptions<BricklinkCredentials>().Bind(configurationSection);
        return RegisterClientAndHttpClient(services);
    }

    private static IHttpClientBuilder RegisterClientAndHttpClient(IServiceCollection services)
    {
        services.TryAddTransient(CreateBricklinkClient);
        return services.AddHttpClient(HttpClientName);
    }

    // Credentials are read inside the function, so a misconfigured registration surfaces on the first call, not at resolve.
    private static IBricklinkClient CreateBricklinkClient(IServiceProvider provider)
    {
        var httpClient = provider.GetRequiredService<IHttpClientFactory>().CreateClient(HttpClientName);
        var credentialsOptions = provider.GetRequiredService<IOptions<BricklinkCredentials>>();
        return BricklinkClientFactory.Build(httpClient, () => credentialsOptions.Value, provider.GetService<IRequestHandler>());
    }
}
