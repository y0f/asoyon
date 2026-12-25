// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Asoyon.Editor
{
    // Web requests of the playlist tools, made only when the creator starts them.
    // HttpClient instead of UnityWebRequest, because a project can forbid plain http there and links may use it.
    public static class AsoWeb
    {
        public const int PAGE_BYTES = 4 * 1024 * 1024;

        private const double TIMEOUT = 30.0;
        // The runtime default is two connections per host.
        private const int CONNECTIONS = 8;

        private static readonly Regex Charset = new Regex("charset\\s*=\\s*[\"']?([A-Za-z0-9_-]+)", RegexOptions.IgnoreCase);

        private static readonly HttpClient Client = Create();

        private static HttpClient Create()
        {
            HttpClientHandler handler = new HttpClientHandler
            {
                UseCookies = false,
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
            };
            HttpClient client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (compatible; asoyon)");
            client.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "en");
            return client;
        }

        public static bool IsWebAddress(string url)
        {
            return Uri.TryCreate(url, UriKind.Absolute, out Uri address) && (address.Scheme == Uri.UriSchemeHttp || address.Scheme == Uri.UriSchemeHttps) && address.Host.Length > 0;
        }

        // Reads at most maxBytes of text. For other content, such as video, only the headers are read.
        public static Task<AsoWebAnswer> Get(string url, int maxBytes, CancellationToken token)
        {
            HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, url);
            // Without this cookie YouTube shows a consent page in some countries.
            if (request.RequestUri.Host.EndsWith("youtube.com", StringComparison.Ordinal)) request.Headers.TryAddWithoutValidation("Cookie", "SOCS=CAI");
            return Send(request, maxBytes, token);
        }

        public static Task<AsoWebAnswer> Post(string url, string json, int maxBytes, CancellationToken token)
        {
            return Send(new HttpRequestMessage(HttpMethod.Post, url) { Content = new StringContent(json, Encoding.UTF8, "application/json") }, maxBytes, token);
        }

        // Tests the address without downloading the file.
        public static async Task<AsoWebAnswer> Probe(string url, CancellationToken token)
        {
            AsoWebAnswer answer = await Send(new HttpRequestMessage(HttpMethod.Head, url), 0, token).ConfigureAwait(false);
            // Some servers refuse HEAD for files they do serve.
            if (answer.Ok || answer.Status == 0 || answer.Status == 404 || answer.Status == 429) return answer;
            return await Send(new HttpRequestMessage(HttpMethod.Get, url), 0, token).ConfigureAwait(false);
        }

        private static async Task<AsoWebAnswer> Send(HttpRequestMessage request, int maxBytes, CancellationToken token)
        {
            // Set here because Unity's HttpClientHandler has no connection limit of its own.
            ServicePointManager.FindServicePoint(request.RequestUri).ConnectionLimit = CONNECTIONS;
            using (request)
            using (CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                limit.CancelAfter(TimeSpan.FromSeconds(TIMEOUT));
                try
                {
                    using (HttpResponseMessage response = await Client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, limit.Token).ConfigureAwait(false))
                    {
                        AsoWebAnswer answer = new AsoWebAnswer { Status = (int)response.StatusCode };
                        IEnumerable<string> types;
                        // Read as a raw string, because some servers send types that do not parse.
                        if (response.Content != null && response.Content.Headers.TryGetValues("Content-Type", out types)) answer.ContentType = string.Join(";", types).ToLowerInvariant();
                        if (maxBytes > 0 && response.Content != null && IsText(answer.ContentType))
                        {
                            using (Stream stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                            {
                                answer.Text = Decode(await Read(stream, maxBytes, limit.Token).ConfigureAwait(false), answer.ContentType);
                            }
                        }
                        return answer;
                    }
                }
                catch (Exception e) when (!token.IsCancellationRequested && (e is HttpRequestException || e is OperationCanceledException || e is IOException || e is WebException || e is ObjectDisposedException))
                {
                    return new AsoWebAnswer { Problem = e is OperationCanceledException ? "no answer in " + TIMEOUT + " seconds" : Innermost(e) };
                }
            }
        }

        private static async Task<byte[]> Read(Stream stream, int maxBytes, CancellationToken token)
        {
            using (MemoryStream all = new MemoryStream())
            {
                byte[] part = new byte[32768];
                while (all.Length < maxBytes)
                {
                    int count = await stream.ReadAsync(part, 0, (int)Math.Min(part.Length, maxBytes - all.Length), token).ConfigureAwait(false);
                    if (count == 0) break;
                    all.Write(part, 0, count);
                }
                return all.ToArray();
            }
        }

        private static bool IsText(string contentType)
        {
            return contentType.Length == 0 || contentType.StartsWith("text/", StringComparison.Ordinal) || contentType.Contains("json") || contentType.Contains("xml");
        }

        private static string Decode(byte[] bytes, string contentType)
        {
            Match match = Charset.Match(contentType);
            if (!match.Success) match = Charset.Match(Encoding.ASCII.GetString(bytes, 0, Math.Min(bytes.Length, 2048)));
            if (match.Success)
            {
                try
                {
                    return Encoding.GetEncoding(match.Groups[1].Value).GetString(bytes);
                }
                catch (ArgumentException)
                {
                }
            }
            return Encoding.UTF8.GetString(bytes);
        }

        private static string Innermost(Exception e)
        {
            while (e.InnerException != null) e = e.InnerException;
            return e.Message;
        }
    }
}
