// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Asoyon.Core;

namespace Asoyon.Editor
{
    // Finds the title of a link. oEmbed comes first, because full pages can be a megabyte or more.
    public sealed class AsoTitleLookup
    {
        public const int AT_ONCE = 6;

        private const double TIMEOUT = 45.0;
        private const string NoTitle = "No title was found. Type one, or leave it empty.";

        private static readonly Regex OpenGraph = new Regex("<meta[^>]*property=[\"']og:title[\"'][^>]*content=(?:\"([^\"]*)\"|'([^']*)')|<meta[^>]*content=(?:\"([^\"]*)\"|'([^']*)')[^>]*property=[\"']og:title[\"']", RegexOptions.IgnoreCase);
        private static readonly Regex PageTitle = new Regex("<title[^>]*>([^<]*)</title>", RegexOptions.IgnoreCase);

        private readonly AsoTitleDefs defs;
        private readonly string binary;

        // binary is a full yt-dlp or "". The one of the VRChat client cannot return a title.
        public AsoTitleLookup(AsoTitleDefs defs, string binary)
        {
            this.defs = defs;
            this.binary = binary;
        }

        public async Task<AsoLinkAnswer> Ask(string url, CancellationToken token)
        {
            if (!AsoWeb.IsWebAddress(url)) return AsoLinkAnswer.Unknown("Only https links have a page with a title. Type the title yourself.");
            if (AsoYtDlp.Plan(url) == AsoYtDlp.PLAN_DIRECT) return AsoLinkAnswer.Unknown("This link is a plain video file, which has no title. Type one.");

            string service = OembedAddress(url);
            if (service.Length > 0)
            {
                AsoWebAnswer known = await AsoWeb.Get(service, AsoWeb.PAGE_BYTES, token).ConfigureAwait(false);
                if (known.Status == 429) return SlowDown();
                string title = known.Ok ? OembedTitle(known.Text) : "";
                if (title.Length > 0) return Found(title);
            }

            AsoWebAnswer page = await AsoWeb.Get(url, AsoWeb.PAGE_BYTES, token).ConfigureAwait(false);
            if (page.Status == 429) return SlowDown();
            if (page.Ok)
            {
                string title = await Task.Run(() => FromPage(url, page.Text), token).ConfigureAwait(false);
                if (title.Length > 0) return Found(title);
            }
            if (binary.Length > 0 && AsoYtDlp.Plan(url) == AsoYtDlp.PLAN_RESOLVE)
            {
                string title = await FromYtDlp(url, token).ConfigureAwait(false);
                if (title.Length > 0) return Found(title);
            }
            if (page.Status == 0) return AsoLinkAnswer.Unknown("The site could not be reached: " + page.Problem + ".");
            return page.Ok ? AsoLinkAnswer.Unknown(NoTitle) : AsoLinkAnswer.Broken("The site answered with error " + page.Status + ". Check the link.");
        }

        // "" for a site without oEmbed.
        public static string OembedAddress(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri address)) return "";
            string host = address.Host.ToLowerInvariant();
            string service = AsoPlaylistLinks.YouTubeVideo(url).Length > 0 ? "https://www.youtube.com/oembed?format=json&url="
                : host == "vimeo.com" || host == "www.vimeo.com" ? "https://vimeo.com/api/oembed.json?url="
                : host == "soundcloud.com" || host.EndsWith(".soundcloud.com", StringComparison.Ordinal) ? "https://soundcloud.com/oembed?format=json&url="
                : "";
            return service.Length > 0 ? service + Uri.EscapeDataString(url) : "";
        }

        public static string OembedTitle(string json)
        {
            try
            {
                return AsoText.CleanTitle(AsoTitleParse.Decode(AsoJson.Text(AsoJson.Get(AsoJson.Parse(json), "title"))));
            }
            catch (FormatException)
            {
                return "";
            }
        }

        // Uses the definitions of the runtime lookup, so baked titles match. Other sites fall back to og:title and <title>.
        public string FromPage(string url, string page)
        {
            string host = AsoHost.Host(url);
            for (int i = 0; i < defs.defHost.Length; i++)
            {
                if (AsoHost.Matches(host, defs.defHost[i])) return AsoTitleParse.Extract(page, defs.defBefore[i], defs.defAfter[i], defs.defMaxChars[i]);
            }
            Match match = OpenGraph.Match(page);
            string title = "";
            for (int i = 1; i <= 4 && title.Length == 0; i++) title = match.Groups[i].Value.Trim();
            if (title.Length == 0) title = PageTitle.Match(page).Groups[1].Value;
            return AsoText.CleanTitle(AsoTitleParse.Decode(title));
        }

        private async Task<string> FromYtDlp(string url, CancellationToken token)
        {
            try
            {
                AsoYtDlpRun run = await AsoYtDlpRun.Ask(binary, AsoYtDlp.TitleArguments(url), TIMEOUT, token).ConfigureAwait(false);
                return run != null && run.Output.Trim().StartsWith("\"", StringComparison.Ordinal) ? AsoText.CleanTitle(AsoJson.Text(AsoJson.Parse(run.Output))) : "";
            }
            catch (Exception e) when (e is InvalidOperationException || e is FormatException)
            {
                return "";
            }
        }

        private static AsoLinkAnswer Found(string title)
        {
            return new AsoLinkAnswer { State = AsoLinkState.Works, Title = title };
        }

        private static AsoLinkAnswer SlowDown()
        {
            return AsoLinkAnswer.Unknown("The site asks to slow down. Wait a few minutes and press Fetch titles again; it goes on with the empty titles.", true);
        }
    }
}
