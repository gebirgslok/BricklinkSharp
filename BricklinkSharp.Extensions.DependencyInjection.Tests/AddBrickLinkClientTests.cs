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
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BricklinkSharp.Client;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace BricklinkSharp.Extensions.DependencyInjection.Tests;

[NonParallelizable]
public class AddBrickLinkClientTests
{
    private static void SetCredentials(BricklinkCredentials credentials, string prefix)
    {
        credentials.ConsumerKey = prefix + "-ck";
        credentials.ConsumerSecret = prefix + "-cs";
        credentials.TokenValue = prefix + "-tk";
        credentials.TokenSecret = prefix + "-ts";
    }

    private static ServiceProvider BuildProvider(Action<IServiceCollection> register, FakeHttpMessageHandler handler)
    {
        var services = new ServiceCollection();
        register(services);
        services.AddHttpClient(ServiceCollectionExtensions.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => handler);
        return services.BuildServiceProvider();
    }

    private static ServiceProvider BuildProviderWithCredentials(FakeHttpMessageHandler handler,
        Action<IServiceCollection>? extra = null) =>
        BuildProvider(services =>
        {
            services.AddBrickLinkClient(credentials => SetCredentials(credentials, "registered"));
            extra?.Invoke(services);
        }, handler);

    [Test]
    public async Task Should_SignWithRegisteredCredentials_When_ClientResolvedFromContainer()
    {
        var handler = new FakeHttpMessageHandler();
        using var provider = BuildProviderWithCredentials(handler);

        await provider.GetRequiredService<IBricklinkClient>().DeleteCouponAsync(1);

        var authorization = handler.Authorizations[0]!;
        Assert.That(authorization, Does.Contain("oauth_consumer_key=\"registered-ck\""));
        Assert.That(authorization, Does.Contain("oauth_token=\"registered-tk\""));
    }

    [Test]
    public async Task Should_PreferPerCallCredentials_When_CredentialsAreRegistered()
    {
        var handler = new FakeHttpMessageHandler();
        using var provider = BuildProviderWithCredentials(handler);
        var perCall = new BricklinkCredentials();
        SetCredentials(perCall, "call");

        await provider.GetRequiredService<IBricklinkClient>().DeleteCouponAsync(1, perCall);

        var authorization = handler.Authorizations[0]!;
        Assert.That(authorization, Does.Contain("oauth_consumer_key=\"call-ck\""));
        Assert.That(authorization, Does.Not.Contain("registered-ck"));
    }

    [Test]
    public void Should_ThrowMissingCredentials_When_RegisteredCredentialsIncompleteEvenIfInstanceSet()
    {
        var handler = new FakeHttpMessageHandler();
        var instance = BricklinkClientConfiguration.Instance;
        var original = (instance.ConsumerKey, instance.ConsumerSecret, instance.TokenValue, instance.TokenSecret);

        try
        {
            SetCredentials(instance, "instance");
            using var provider = BuildProvider(
                services => services.AddBrickLinkClient(credentials => credentials.ConsumerKey = "only-ck"), handler);

            var client = provider.GetRequiredService<IBricklinkClient>();

            Assert.ThrowsAsync<BricklinkMissingCredentialsException>(() => client.DeleteCouponAsync(1));
            Assert.That(handler.Authorizations, Is.Empty);
        }
        finally
        {
            (instance.ConsumerKey, instance.ConsumerSecret, instance.TokenValue, instance.TokenSecret) = original;
        }
    }

    [Test]
    public void Should_ResolveClient_When_CredentialsIncomplete()
    {
        using var provider = BuildProvider(
            services => services.AddBrickLinkClient(_ => { }), new FakeHttpMessageHandler());

        Assert.That(provider.GetRequiredService<IBricklinkClient>(), Is.Not.Null);
    }

    [Test]
    public async Task Should_InvokeRegisteredRequestHandler_When_OneIsInContainer()
    {
        var handler = new FakeHttpMessageHandler();
        var requestHandler = new RecordingRequestHandler();
        using var provider = BuildProviderWithCredentials(handler,
            services => services.AddSingleton<IRequestHandler>(requestHandler));

        await provider.GetRequiredService<IBricklinkClient>().DeleteCouponAsync(1);

        Assert.That(requestHandler.Verbs, Is.EqualTo(new[] { HttpVerb.Delete }));
    }

    [Test]
    public async Task Should_BindCredentials_When_RegisteredFromConfigurationSection()
    {
        var handler = new FakeHttpMessageHandler();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["BrickLink:ConsumerKey"] = "cfg-ck",
            ["BrickLink:ConsumerSecret"] = "cfg-cs",
            ["BrickLink:TokenValue"] = "cfg-tk",
            ["BrickLink:TokenSecret"] = "cfg-ts"
        }).Build();
        using var provider = BuildProvider(
            services => services.AddBrickLinkClient(configuration.GetSection("BrickLink")), handler);

        await provider.GetRequiredService<IBricklinkClient>().DeleteCouponAsync(1);

        Assert.That(handler.Authorizations[0]!, Does.Contain("oauth_consumer_key=\"cfg-ck\""));
    }

    [Test]
    public void Should_ResolveDifferentInstances_When_ClientResolvedTwice()
    {
        using var provider = BuildProviderWithCredentials(new FakeHttpMessageHandler());

        Assert.That(provider.GetRequiredService<IBricklinkClient>(),
            Is.Not.SameAs(provider.GetRequiredService<IBricklinkClient>()));
    }

    [Test]
    public async Task Should_UseHandlerFromReturnedBuilder_When_PrimaryHandlerConfigured()
    {
        var handler = new FakeHttpMessageHandler();
        var services = new ServiceCollection();
        services.AddBrickLinkClient(credentials => SetCredentials(credentials, "registered"))
            .ConfigurePrimaryHttpMessageHandler(() => handler);
        using var provider = services.BuildServiceProvider();

        await provider.GetRequiredService<IBricklinkClient>().DeleteCouponAsync(1);

        Assert.That(handler.Authorizations, Has.Count.EqualTo(1));
    }

    [Test]
    public void Should_ThrowMissingCredentials_When_ConfigurationSectionIncomplete()
    {
        var handler = new FakeHttpMessageHandler();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["BrickLink:ConsumerKey"] = "cfg-ck"
        }).Build();
        using var provider = BuildProvider(
            services => services.AddBrickLinkClient(configuration.GetSection("BrickLink")), handler);

        Assert.ThrowsAsync<BricklinkMissingCredentialsException>(
            () => provider.GetRequiredService<IBricklinkClient>().DeleteCouponAsync(1));
    }

    [Test]
    public void Should_ThrowArgumentNull_When_ArgumentsAreNull()
    {
        var services = new ServiceCollection();

        Assert.Throws<ArgumentNullException>(() => services.AddBrickLinkClient((Action<BricklinkCredentials>)null!));
        Assert.Throws<ArgumentNullException>(() => services.AddBrickLinkClient((IConfigurationSection)null!));
        Assert.Throws<ArgumentNullException>(() =>
            ServiceCollectionExtensions.AddBrickLinkClient(null!, _ => { }));
    }

    private sealed class RecordingRequestHandler : IRequestHandler
    {
        public List<HttpVerb> Verbs { get; } = new();

        public Task BeforeRequestAsync(ApiResourceType resourceType, HttpVerb verb, BricklinkCredentials? credentials,
            CancellationToken cancellationToken)
        {
            Verbs.Add(verb);
            return Task.CompletedTask;
        }
    }
}
