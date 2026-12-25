// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Asoyon.Core;

namespace Asoyon.Editor
{
    // Parses pasted links and compares which of them are the same video.
    public static class AsoPlaylistLinks
    {
        private static readonly Regex Link = new Regex(@"(?:(?:https?|rtspt?|rtspu|rtmps?)://|(?<![\w.@/-])(?:www\.|m\.)?(?:youtube\.com|youtu\.be|vimeo\.com|twitch\.tv|soundcloud\.com|nicovideo\.jp)/)(?:(?![,;](?:https?|rtspt?|rtspu|rtmps?)://)[^\s<>""|])+", RegexOptions.IgnoreCase);
        private static readonly char[] Separators = { ' ', '\t', '|', ',', ';', '-', '–', '—', ':', '<', '>', '(' };
        private static readonly Regex Number = new Regex(@"^\s*\d+\s*[.)]\s+");
        private static readonly Regex VideoPath = new Regex(@"^/(?:shorts|live|embed|v)/([A-Za-z0-9_-]{11})");
        private static readonly Regex VideoId = new Regex(@"^[A-Za-z0-9_-]{11}$");
        private static readonly Regex ListId = new Regex(@"^[A-Za-z0-9_-]{10,}$");

        // One video per line: a link with a title before or after it, and an optional second link for mobile. ignored gets lines without a link.
        public static AsoImportedPlaylist Parse(string text, List<string> ignored)
        {
            AsoImportedPlaylist list = new AsoImportedPlaylist();
            int playlists = 0;
            foreach (string raw in (text ?? "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                // [Title](link), as in Markdown and Discord.
                line = Regex.Replace(line, @"\[([^\]]*)\]\(((?:[^\s()]|\([^\s()]*\))+)\)", "$1 $2");
                Match[] links = Link.Matches(line).Cast<Match>().ToArray();
                if (links.Length == 0)
                {
                    ignored.Add(line);
                    continue;
                }
                string title = Words(line.Substring(0, links[0].Index), true);
                title = Words(Number.Replace(title + " ", ""), true);
                if (title.Length == 0 || Regex.IsMatch(title, @"^\d+[.)]?$"))
                {
                    Match last = links[links.Length - 1];
                    int after = links[0].Index + links[0].Length;
                    // Text between two links is the title, as in a table with the title in the middle.
                    title = links.Length == 2 ? Words(line.Substring(after, last.Index - after), false) : "";
                    if (title.Length == 0) title = Words(line.Substring(last.Index + last.Length), false);
                }
                string url = Clean(links[0].Value);
                if (YouTubeList(url).Length > 0 && YouTubeVideo(url).Length == 0)
                {
                    playlists++;
                    continue;
                }
                // Two links are a PC and mobile pair; more are separate videos.
                if (links.Length <= 2) list.Add(title, url, links.Length == 2 ? Clean(links[1].Value) : "");
                else foreach (Match link in links) list.Add("", Clean(link.Value));
            }
            if (playlists > 0) list.Notes.Add((playlists == 1 ? "1 link is" : playlists + " links are") + " a whole YouTube playlist. Use YouTube playlist above to read its videos.");
            return list;
        }

        // Strips separators and quotes around the whole title. An unpaired quote belongs to the link.
        private static string Words(string text, bool before)
        {
            text = text.Trim(Separators);
            if (text.Count(letter => letter == '"') % 2 == 1) text = (before ? text.TrimEnd('"') : text.TrimStart('"')).Trim(Separators);
            return text.Length > 1 && text[0] == '"' && text.IndexOf('"', 1) == text.Length - 1 ? text.Substring(1, text.Length - 2).Trim() : text;
        }

        private static string Clean(string link)
        {
            // Keeps a closing bracket that has its opening one inside the link, as in Ferry_(2020).
            while (link.Length > 0 && (".,;'".IndexOf(link[link.Length - 1]) >= 0 || Loose(link, '(', ')') || Loose(link, '[', ']'))) link = link.Substring(0, link.Length - 1);
            return link.Contains("://") ? link : "https://" + link;
        }

        private static bool Loose(string link, char open, char close)
        {
            return link[link.Length - 1] == close && link.Count(letter => letter == close) > link.Count(letter => letter == open);
        }

        // Turns CSV into lines with tab-separated cells. Spreadsheets use semicolons in locales with a decimal comma.
        public static string FromCsv(string text)
        {
            int commas = 0, semicolons = 0;
            bool quoted = false;
            foreach (char letter in text)
            {
                if (letter == '"') quoted = !quoted;
                else if (letter == '\n' && !quoted && commas + semicolons > 0) break;
                else if (letter == ',' && !quoted) commas++;
                else if (letter == ';' && !quoted) semicolons++;
            }
            char separator = semicolons > commas ? ';' : ',';
            StringBuilder lines = new StringBuilder();
            quoted = false;
            for (int i = 0; i < text.Length; i++)
            {
                char letter = text[i];
                if (letter == '"')
                {
                    // Two quotes inside a cell are one escaped quote.
                    if (quoted && i + 1 < text.Length && text[i + 1] == '"') lines.Append(text[i++]);
                    else quoted = !quoted;
                }
                else if (quoted) lines.Append(letter == '\n' || letter == '\r' ? ' ' : letter);
                else lines.Append(letter == separator ? '\t' : letter);
            }
            return lines.ToString();
        }

        // Identifies the video, so youtu.be/x and youtube.com/watch?v=x are equal. Another start time is another video.
        public static string Key(string url)
        {
            url = (url ?? "").Trim();
            string video = YouTubeVideo(url);
            if (video.Length > 0) return "youtube " + video + " " + Math.Max(0.0, AsoUrl.StartSeconds(url)).ToString(CultureInfo.InvariantCulture);
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri address)) return url;
            string path = url.Substring(Math.Min(url.Length, url.IndexOf("://", StringComparison.Ordinal) + 3));
            int slash = path.IndexOf('/');
            return address.Scheme + "://" + address.Authority + (slash < 0 ? "/" : path.Substring(slash));
        }

        // The video id of a YouTube link, or "".
        public static string YouTubeVideo(string url)
        {
            if (!IsYouTube(url, out Uri address)) return "";
            string id = "";
            if (address.Host.EndsWith("youtu.be", StringComparison.OrdinalIgnoreCase)) id = address.AbsolutePath.Trim('/');
            else if (address.AbsolutePath == "/watch") id = Query(address, "v");
            else if (VideoPath.Match(address.AbsolutePath) is Match match && match.Success) id = match.Groups[1].Value;
            return VideoId.IsMatch(id) ? id : "";
        }

        // The playlist id of a YouTube link, or "". Also accepts a bare playlist id.
        public static string YouTubeList(string text)
        {
            text = (text ?? "").Trim();
            if (IsYouTube(text, out Uri address)) text = Query(address, "list");
            else if (VideoId.IsMatch(text)) return "";
            return ListId.IsMatch(text) ? text : "";
        }

        private static bool IsYouTube(string url, out Uri address)
        {
            if (!Uri.TryCreate((url ?? "").Trim(), UriKind.Absolute, out address) || !address.Scheme.StartsWith("http", StringComparison.Ordinal)) return false;
            string host = address.Host.ToLowerInvariant();
            return host == "youtu.be" || host == "youtube.com" || host.EndsWith(".youtube.com", StringComparison.Ordinal) || host == "www.youtube-nocookie.com";
        }

        private static string Query(Uri address, string name)
        {
            foreach (string part in address.Query.TrimStart('?').Split('&'))
            {
                if (part.StartsWith(name + "=", StringComparison.Ordinal)) return Uri.UnescapeDataString(part.Substring(name.Length + 1));
            }
            return "";
        }
    }
}
