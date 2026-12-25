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
    // Tests whether a link plays. Pages go to yt-dlp, as in VRChat; files and stream lists are requested directly.
    public sealed class AsoLinkCheck
    {
        public const int AT_ONCE = 4;

        private const double TIMEOUT = 60.0;
        // Strips "[youtube] dQw4w9WgXcQ: " before the reason.
        private static readonly Regex Prefix = new Regex("^\\[[^\\]]+\\] ([^\\s:]+: )?");

        private readonly string binary;

        // binary is the path of any yt-dlp, or "" when there is none.
        public AsoLinkCheck(string binary)
        {
            this.binary = binary;
        }

        public async Task<AsoLinkAnswer> Ask(string url, CancellationToken token)
        {
            url = url.Trim();
            string scheme = AsoUrl.Scheme(url);
            if (AsoUrl.IsLiveScheme(url)) return AsoLinkAnswer.Unknown("The editor cannot test " + scheme + " streams. Try this one in VRChat.");
            if (!AsoWeb.IsWebAddress(url)) return AsoLinkAnswer.Broken("This is not a web address. A link starts with https://");
            int plan = AsoYtDlp.Plan(url);
            if (plan == AsoYtDlp.PLAN_REJECT) return AsoLinkAnswer.Broken("This link holds a space, a quote or a backslash. Copy it again from the address bar.");

            bool list = AsoUrl.PathEndsWith(url, ".m3u8") || AsoUrl.PathEndsWith(url, ".mpd");
            if (plan == AsoYtDlp.PLAN_RESOLVE && !list && binary.Length > 0) return await AskYtDlp(url, token).ConfigureAwait(false);

            AsoWebAnswer answer = await AsoWeb.Probe(url, token).ConfigureAwait(false);
            AsoLinkAnswer result = FromProbe(answer, plan == AsoYtDlp.PLAN_DIRECT || list);
            if (result.State != AsoLinkState.Works || plan == AsoYtDlp.PLAN_DIRECT || list) return result;
            return AsoLinkAnswer.Unknown("The page is there, but without yt-dlp the video on it cannot be tested. Start the VRChat client once, or pick yt-dlp in Tools > asoyon > Settings.");
        }

        public static AsoLinkAnswer FromProbe(AsoWebAnswer answer, bool isFile)
        {
            if (answer.Status == 0) return AsoLinkAnswer.Broken("The site could not be reached: " + answer.Problem + ". Check the address and your internet connection.");
            if (answer.Status == 429) return SlowDown();
            if (answer.Status == 404 || answer.Status == 410) return AsoLinkAnswer.Broken("Nothing is at this address anymore. Replace or remove the video.");
            if (answer.Status == 401 || answer.Status == 403) return AsoLinkAnswer.Broken("The site does not let everyone in (error " + answer.Status + "). Make the file public.");
            if (!answer.Ok) return AsoLinkAnswer.Broken("The site answered with error " + answer.Status + ". Try again later or replace the link.");
            if (isFile && answer.ContentType.StartsWith("text/html", StringComparison.Ordinal)) return AsoLinkAnswer.Broken("This link opens a web page and not the video file. Use the direct link to the file.");
            return AsoLinkAnswer.Works();
        }

        private async Task<AsoLinkAnswer> AskYtDlp(string url, CancellationToken token)
        {
            AsoYtDlpRun run;
            try
            {
                run = await AsoYtDlpRun.Ask(binary, AsoYtDlp.CheckArguments(url), TIMEOUT, token).ConfigureAwait(false);
            }
            catch (InvalidOperationException e)
            {
                return AsoLinkAnswer.Unknown("yt-dlp did not start: " + e.Message + ". Pick another one in Tools > asoyon > Settings.", true);
            }
            if (run == null) return AsoLinkAnswer.Unknown("The site gave no answer in " + TIMEOUT + " seconds. Try again later.");
            return FromYtDlp(run.Output, run.Errors);
        }

        public static AsoLinkAnswer FromYtDlp(string output, string errors)
        {
            if (AsoYtDlp.FirstUrl(output).Length > 0) return AsoLinkAnswer.Works();
            if (errors.Contains("HTTP Error 429") || errors.Contains("not a bot")) return SlowDown();
            string reason = AsoYtDlp.ErrorLine(errors).Replace("ERROR:", "").Trim();
            if (reason.Contains("Unsupported URL")) return AsoLinkAnswer.Broken("There is no video on this page that VRChat can find. Use the address of the video itself.");
            if (reason.Contains("Unable to download webpage") || reason.Contains("getaddrinfo") || reason.Contains("timed out")) return AsoLinkAnswer.Broken("The page could not be opened: " + reason);
            return AsoLinkAnswer.Broken(reason.Length > 0 ? "The site says: " + Prefix.Replace(reason, "") : "No video was found behind this link.");
        }

        private static AsoLinkAnswer SlowDown()
        {
            return AsoLinkAnswer.Unknown("The site asks to slow down. Wait a few minutes and press Check links again; it goes on with the links that are not tested yet.", true);
        }
    }
}
