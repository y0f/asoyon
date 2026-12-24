// asoyon by y0f (jonathan)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Asoyon.Core;

namespace Asoyon.Editor
{
    // Links as people paste them, and which of them mean the same video.
    public static class AsoPlaylistLinks
    {
        private static readonly Regex Link = new Regex(@"(?:(?:https?|rtspt?|rtspu|rtmps?)://|(?<![\w.@/-])(?:www\.|m\.)?(?:youtube\.com|youtu\.be|vimeo\.com|twitch\.tv|soundcloud\.com|nicovideo\.jp)/)(?:(?![,;](?:https?|rtspt?|rtspu|rtmps?)://)[^\s<>""|])+", RegexOptions.IgnoreCase);
        private static readonly char[] Separators = { ' ', '\t', '|', ',', ';', '-', '–', '—', ':', '<', '>', '(' };
        private static readonly Regex Number = new Regex(@"^\s*\d+\s*[.)]\s+");
        private static readonly Regex VideoPath = new Regex(@"^/(?:shorts|live|embed|v)/([A-Za-z0-9_-]{11})");
        private static readonly Regex VideoId = new Regex(@"^[A-Za-z0-9_-]{11}$");
        private static readonly Regex ListId = new Regex(@"^[A-Za-z0-9_-]{10,}$");

        // One video per line: a link, with its title before or after it, and an optional second link for mobile. ignored takes the lines without a link.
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
                    // Between two links, as in a table with the title in the middle.
                    title = links.Length == 2 ? Words(line.Substring(after, last.Index - after), false) : "";
                    if (title.Length == 0) title = Words(line.Substring(last.Index + last.Length), false);
                }
                string url = Clean(links[0].Value);
                if (YouTubeList(url).Length > 0 && YouTubeVideo(url).Length == 0)
                {
                    playlists++;
                    continue;
                }
                // Several links on a line without words between them are a pair only when there are two.
                if (links.Length <= 2) list.Add(title, url, links.Length == 2 ? Clean(links[1].Value) : "");
                else foreach (Match link in links) list.Add("", Clean(link.Value));
            }
            if (playlists > 0) list.Notes.Add((playlists == 1 ? "1 link is" : playlists + " links are") + " a whole YouTube playlist. Use YouTube playlist above to read its videos.");
            return list;
        }

        // Without what stands between a title and its link. Quotes go when they hold the whole title, and one without a partner belongs to the link.
        private static string Words(string text, bool before)
        {
            text = text.Trim(Separators);
            if (text.Count(letter => letter == '"') % 2 == 1) text = (before ? text.TrimEnd('"') : text.TrimStart('"')).Trim(Separators);
            return text.Length > 1 && text[0] == '"' && text.IndexOf('"', 1) == text.Length - 1 ? text.Substring(1, text.Length - 2).Trim() : text;
        }

        private static string Clean(string link)
        {
            // A bracket that closes one inside the link belongs to it, as in Ferry_(2020).
            while (link.Length > 0 && (".,;'".IndexOf(link[link.Length - 1]) >= 0 || Loose(link, '(', ')') || Loose(link, '[', ']'))) link = link.Substring(0, link.Length - 1);
            return link.Contains("://") ? link : "https://" + link;
        }

        private static bool Loose(string link, char open, char close)
        {
            return link[link.Length - 1] == close && link.Count(letter => letter == close) > link.Count(letter => letter == open);
        }

        // A table saved by a spreadsheet, as lines with a tab between the cells. Such a program uses a semicolon where the comma is in numbers.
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
                    // Two quotes inside a cell are one that belongs to the text.
                    if (quoted && i + 1 < text.Length && text[i + 1] == '"') lines.Append(text[i++]);
                    else quoted = !quoted;
                }
                else if (quoted) lines.Append(letter == '\n' || letter == '\r' ? ' ' : letter);
                else lines.Append(letter == separator ? '\t' : letter);
            }
            return lines.ToString();
        }

        // The part of a link that says which video it is, so that youtu.be/x and youtube.com/watch?v=x are the same. A different start is a different video.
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

        // The id of the video a YouTube link plays, or "".
        public static string YouTubeVideo(string url)
        {
            if (!IsYouTube(url, out Uri address)) return "";
            string id = "";
            if (address.Host.EndsWith("youtu.be", StringComparison.OrdinalIgnoreCase)) id = address.AbsolutePath.Trim('/');
            else if (address.AbsolutePath == "/watch") id = Query(address, "v");
            else if (VideoPath.Match(address.AbsolutePath) is Match match && match.Success) id = match.Groups[1].Value;
            return VideoId.IsMatch(id) ? id : "";
        }

        // The id of the playlist a YouTube link names, or "". An id on its own is taken as well.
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
