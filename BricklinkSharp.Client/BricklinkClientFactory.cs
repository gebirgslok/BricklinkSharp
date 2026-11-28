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

namespace BricklinkSharp.Client;

public static class BricklinkClientFactory
{
    private static readonly Uri _baseUri = new("https://api.bricklink.com/api/store/v1/");

    // One instance for the process: clients own no resources, so nothing needs to dispose it.
    private static readonly HttpClient _sharedHttpClient = new();

    private static IBricklinkClient CreateClient(HttpClient httpClient, Func<BricklinkCredentials?> credentialsProvider,
        IRequestHandler? requestHandler)
    {
        if (httpClient == null)
        {
            throw new ArgumentNullException(nameof(httpClient));
        }

        var options = new BricklinkRequestExecutorOptions(_baseUri, credentialsProvider, requestHandler);
        return new BricklinkClient(new BricklinkRequestExecutor(httpClient, options));
    }

    public static IBricklinkClient Build(HttpClient httpClient, IRequestHandler? requestHandler = null)
    {
        return CreateClient(httpClient, () => BricklinkClientConfiguration.Instance, requestHandler);
    }

    /// <summary>
    /// Builds a client whose default Credentials come from <paramref name="credentialsProvider"/> on every call.
    /// It never reads <see cref="BricklinkClientConfiguration.Instance"/>; missing Credentials throw a
    /// <see cref="BricklinkMissingCredentialsException"/>. The function is not called at build time, and
    /// exceptions it throws propagate unchanged.
    /// </summary>
    public static IBricklinkClient Build(HttpClient httpClient, Func<BricklinkCredentials> credentialsProvider,
        IRequestHandler? requestHandler = null)
    {
        if (credentialsProvider == null)
        {
            throw new ArgumentNullException(nameof(credentialsProvider));
        }

        return CreateClient(httpClient, credentialsProvider, requestHandler);
    }

    public static IBricklinkClient Build(IRequestHandler? requestHandler = null)
    {
        return Build(_sharedHttpClient, requestHandler);
    }
}
