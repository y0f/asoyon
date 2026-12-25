// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Asoyon.Editor
{
    // Uses a full yt-dlp if the creator picked one. The one of the VRChat client cannot list a playlist, so otherwise the public
    // playlist page is read.
    public static class AsoYouTubeImport
    {
        public const string SITE = "https://www.youtube.com";

        private const double TIMEOUT = 120.0;
        // YouTube playlists hold up to 5,000 videos, 100 per page.
        private const int MAX_PAGES = 60;
        private const string NoList = "This is not a link to a YouTube playlist. Open the playlist on YouTube and copy the address; it has list= in it.";

        // binary is "" when there is none. progress gets the number of videos so far and can run on any thread.
        public static async Task<AsoImportResult> Read(string link, string binary, string site, Action<int> progress, CancellationToken token)
        {
            string id = AsoPlaylistLinks.YouTubeList(link);
            if (id.Length == 0) return AsoImportResult.Failed(NoList);
            // Mix ids start with RD.
            if (id.StartsWith("RD", StringComparison.Ordinal)) return AsoImportResult.Failed("This is a mix, which YouTube makes anew for every viewer. Save its videos to a playlist of your own and use the link of that playlist.");

            if (binary.Length > 0 && binary != AsoYtDlp.ClientPath)
            {
                AsoImportResult listed = await ReadWithYtDlp(id, binary, token).ConfigureAwait(false);
                if (listed != null) return listed;
            }
            return await ReadPages(id, site, progress, token).ConfigureAwait(false);
        }

        // Null when this yt-dlp cannot list a playlist.
        private static async Task<AsoImportResult> ReadWithYtDlp(string id, string binary, CancellationToken token)
        {
            AsoYtDlpRun run;
            try
            {
                run = await AsoYtDlpRun.Ask(binary, ListArguments(id), TIMEOUT, token).ConfigureAwait(false);
            }
            catch (InvalidOperationException)
            {
                return null;
            }
            if (run == null || run.Errors.Contains("no such option")) return null;
            if (run.Output.IndexOf('{') >= 0) return await Task.Run(() => FromYtDlp(run.Output), token).ConfigureAwait(false);
            string reason = AsoYtDlp.ErrorLine(run.Errors);
            return reason.Length > 0 ? AsoImportResult.Failed(Refused(reason)) : null;
        }

        public static string ListArguments(string id)
        {
            if (AsoPlaylistLinks.YouTubeList(id).Length == 0) throw new ArgumentException("Not the id of a playlist.", nameof(id));
            return "--ignore-config --no-cache-dir --flat-playlist -J -- \"" + SITE + "/playlist?list=" + id + "\"";
        }

        public static AsoImportResult FromYtDlp(string json)
        {
            object root;
            try
            {
                root = AsoJson.Parse(json.Trim());
            }
            catch (FormatException)
            {
                return AsoImportResult.Failed("The answer of yt-dlp could not be read. Update your yt-dlp, or clear its path in Tools > asoyon > Settings.");
            }
            AsoImportedPlaylist list = new AsoImportedPlaylist { Name = AsoJson.Text(AsoJson.Get(root, "title")).Trim() };
            int gone = 0;
            foreach (object video in AsoJson.Get(root, "entries") as List<object> ?? new List<object>()) Add(list, AsoJson.Text(AsoJson.Get(video, "id")), AsoJson.Text(AsoJson.Get(video, "title")), ref gone);
            return Result(list, gone, 0);
        }

        private static async Task<AsoImportResult> ReadPages(string id, string site, Action<int> progress, CancellationToken token)
        {
            AsoWebAnswer answer = await AsoWeb.Get(site + "/playlist?list=" + id + "&hl=en", AsoWeb.PAGE_BYTES * 2, token).ConfigureAwait(false);
            if (answer.Status == 0) return AsoImportResult.Failed("YouTube could not be reached: " + answer.Problem + ". Check your internet connection and try again.");
            if (answer.Status == 429) return AsoImportResult.Failed("YouTube asks to slow down. Wait a few minutes and try again.");
            if (!answer.Ok) return AsoImportResult.Failed("YouTube answered with error " + answer.Status + ". Try again later.");

            AsoYouTubePage page = await Task.Run(() => AsoYouTubePage.FromHtml(answer.Text), token).ConfigureAwait(false);
            if (page == null) return AsoImportResult.Failed("The page of the playlist could not be read; YouTube may have changed it. Pick a full yt-dlp in Tools > asoyon > Settings, or update Asoyon.");
            if (page.Alert.Length > 0 && page.Videos.Count == 0) return AsoImportResult.Failed(Refused(page.Alert));

            AsoImportedPlaylist list = new AsoImportedPlaylist { Name = page.Title };
            int gone = 0, unknown = 0;
            string more = Take(list, page, ref gone, ref unknown);
            string version = page.ClientVersion;
            for (int count = 1; more.Length > 0; count++)
            {
                progress(list.Entries.Count);
                page = count < MAX_PAGES ? await Next(site, version, more, token).ConfigureAwait(false) : null;
                if (page == null || page.Videos.Count == 0)
                {
                    list.Notes.Add("YouTube gave only the first " + list.Entries.Count + " videos. Try again later, or pick a full yt-dlp in Tools > asoyon > Settings to read the rest.");
                    break;
                }
                more = Take(list, page, ref gone, ref unknown);
            }
            return Result(list, gone, unknown);
        }

        private static async Task<AsoYouTubePage> Next(string site, string version, string more, CancellationToken token)
        {
            string body = "{\"context\":{\"client\":{\"clientName\":\"WEB\",\"clientVersion\":" + AsoJson.Quote(version) + ",\"hl\":\"en\"}},\"continuation\":" + AsoJson.Quote(more) + "}";
            AsoWebAnswer answer = await AsoWeb.Post(site + "/youtubei/v1/browse?prettyPrint=false", body, AsoWeb.PAGE_BYTES * 2, token).ConfigureAwait(false);
            return answer.Ok ? await Task.Run(() => AsoYouTubePage.FromJson(answer.Text), token).ConfigureAwait(false) : null;
        }

        private static string Take(AsoImportedPlaylist list, AsoYouTubePage page, ref int gone, ref int unknown)
        {
            foreach (KeyValuePair<string, string> video in page.Videos) Add(list, video.Key, video.Value, ref gone);
            unknown += page.Unknown;
            return page.More;
        }

        private static void Add(AsoImportedPlaylist list, string id, string title, ref int gone)
        {
            if (id.Length == 0 || title == "[Private video]" || title == "[Deleted video]") gone++;
            else list.Add(title, SITE + "/watch?v=" + id);
        }

        private static AsoImportResult Result(AsoImportedPlaylist list, int gone, int unknown)
        {
            if (list.Name.Length == 0) list.Name = "YouTube playlist";
            list.Source = "YouTube";
            if (gone > 0) list.Notes.Add((gone == 1 ? "1 video was" : gone + " videos were") + " left out: private or deleted.");
            if (unknown == 1) list.Notes.Add("1 item is of a kind asoyon does not know and was left out. Add its link by hand.");
            if (unknown > 1) list.Notes.Add(unknown + " items are of a kind asoyon does not know and were left out. Add their links by hand.");
            if (list.Entries.Count == 0) return AsoImportResult.Failed("This playlist has no videos that everyone can watch.");
            AsoImportResult result = new AsoImportResult();
            result.Playlists.Add(list);
            return result;
        }

        private static string Refused(string reason)
        {
            return "YouTube did not show this playlist: " + reason.Replace("ERROR:", "").Trim().TrimEnd('.') + ". Set it to Public or Unlisted on YouTube and check the link.";
        }
    }
}
