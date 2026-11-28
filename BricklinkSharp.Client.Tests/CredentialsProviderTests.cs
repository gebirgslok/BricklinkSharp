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
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using BricklinkSharp.Client.Tests.Support;
using NUnit.Framework;
using NUnit.Framework.Legacy;

namespace BricklinkSharp.Client.Tests;

[NonParallelizable]
public class CredentialsProviderTests
{
    private static readonly BricklinkCredentials _providerCredentials = new()
    {
        ConsumerKey = "provider-ck",
        ConsumerSecret = "provider-cs",
        TokenValue = "provider-tk",
        TokenSecret = "provider-ts"
    };

    private static readonly BricklinkCredentials _perCallCredentials = new()
    {
        ConsumerKey = "call-ck",
        ConsumerSecret = "call-cs",
        TokenValue = "call-tk",
        TokenSecret = "call-ts"
    };

    private static string EmptySuccessBody => Fixtures.Envelope(204);

    private static IBricklinkClient BuildClient(StubHttpMessageHandler handler, Func<BricklinkCredentials> provider) =>
        BricklinkClientFactory.Build(new HttpClient(handler), provider);

    [Test]
    public async Task Should_SignWithBuildTimeCredentials_When_ClientBuiltWithCredentialsProvider()
    {
        var handler = new StubHttpMessageHandler(EmptySuccessBody);

        await BuildClient(handler, () => _providerCredentials).DeleteCouponAsync(1);

        var authorization = handler.CapturedRequests.Single().Authorization!;
        StringAssert.Contains("oauth_consumer_key=\"provider-ck\"", authorization);
        StringAssert.Contains("oauth_token=\"provider-tk\"", authorization);
    }

    [Test]
    public async Task Should_PreferPer_perCallCredentials_When_ClientAlsoHasCredentialsProvider()
    {
        var handler = new StubHttpMessageHandler(EmptySuccessBody);

        await BuildClient(handler, () => _providerCredentials).DeleteCouponAsync(1, _perCallCredentials);

        var authorization = handler.CapturedRequests.Single().Authorization!;
        StringAssert.Contains("oauth_consumer_key=\"call-ck\"", authorization);
        StringAssert.DoesNotContain("provider-ck", authorization);
    }

    [Test]
    public async Task Should_ResolveCredentialsProviderOnEveryCall_When_CredentialsChange()
    {
        var handler = new StubHttpMessageHandler(EmptySuccessBody);
        var activeCredentials = _providerCredentials;
        var client = BuildClient(handler, () => activeCredentials);

        await client.DeleteCouponAsync(1);
        activeCredentials = _perCallCredentials;
        await client.DeleteCouponAsync(1);

        StringAssert.Contains("provider-ck", handler.CapturedRequests[0].Authorization!);
        StringAssert.Contains("call-ck", handler.CapturedRequests[1].Authorization!);
    }

    [Test]
    public void Should_ThrowMissingCredentials_When_ProviderReturnsNull_EvenIfGlobalCredentialsSet()
    {
        var handler = new StubHttpMessageHandler(EmptySuccessBody);
        var globalCredentials = BricklinkClientConfiguration.Instance;
        var originalGlobalValues = (globalCredentials.ConsumerKey, globalCredentials.ConsumerSecret, globalCredentials.TokenValue, globalCredentials.TokenSecret);

        try
        {
            globalCredentials.ConsumerKey = "instance-ck";
            globalCredentials.ConsumerSecret = "instance-cs";
            globalCredentials.TokenValue = "instance-tk";
            globalCredentials.TokenSecret = "instance-ts";

            Assert.ThrowsAsync<BricklinkMissingCredentialsException>(
                () => BuildClient(handler, () => null!).DeleteCouponAsync(1));
            ClassicAssert.IsEmpty(handler.CapturedRequests);
        }
        finally
        {
            (globalCredentials.ConsumerKey, globalCredentials.ConsumerSecret, globalCredentials.TokenValue, globalCredentials.TokenSecret) = originalGlobalValues;
        }
    }

    [Test]
    public void Should_ThrowMissingCredentials_When_ProviderReturnsIncompleteCredentials()
    {
        var handler = new StubHttpMessageHandler(EmptySuccessBody);

        Assert.ThrowsAsync<BricklinkMissingCredentialsException>(
            () => BuildClient(handler, () => new BricklinkCredentials { ConsumerKey = "ck" }).DeleteCouponAsync(1));
    }

    [Test]
    public async Task Should_CallProviderOnlyWhenNeeded_When_BuildingAndPassingPerCallCredentials()
    {
        var handler = new StubHttpMessageHandler(EmptySuccessBody);
        var calls = 0;
        var client = BuildClient(handler, () =>
        {
            calls++;
            return _providerCredentials;
        });

        ClassicAssert.AreEqual(0, calls);

        await client.DeleteCouponAsync(1, _perCallCredentials);
        ClassicAssert.AreEqual(0, calls);

        await client.DeleteCouponAsync(1);
        ClassicAssert.AreEqual(1, calls);
    }

    [Test]
    public void Should_ThrowArgumentNull_When_HttpClientIsNull()
    {
        Assert.Throws<ArgumentNullException>(
            () => BricklinkClientFactory.Build(null!, () => _providerCredentials));
    }

    [Test]
    public void Should_ThrowArgumentNull_When_CredentialsProviderIsNull()
    {
        Assert.Throws<ArgumentNullException>(
            () => BricklinkClientFactory.Build(new HttpClient(), (Func<BricklinkCredentials>)null!));
    }
}
