// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Asoyon.Editor
{
    // What the page of a YouTube playlist, or the part it loads when a visitor scrolls, says about its videos.
    public sealed class AsoYouTubePage
    {
        private static readonly Regex Version = new Regex("\"INNERTUBE_(?:CONTEXT_)?CLIENT_VERSION\":\"([0-9.]+)\"");

        // Video id and title.
        public readonly List<KeyValuePair<string, string>> Videos = new List<KeyValuePair<string, string>>();
        public string Title = "";
        public string ClientVersion = "2.20261222.00.00";
        // The continuation token of the next part, or "".
        public string More = "";
        // The number of items of an unknown kind.
        public int Unknown;
        // The message YouTube shows instead of the videos.
        public string Alert = "";

        // Null when the page holds no data.
        public static AsoYouTubePage FromHtml(string html)
        {
            int at = html.IndexOf("ytInitialData", StringComparison.Ordinal);
            // Other scripts mention the name without assigning it.
            while (at >= 0 && !Regex.IsMatch(html.Substring(at, Math.Min(24, html.Length - at)), "^ytInitialData\"?\\]?\\s*=\\s*\\{")) at = html.IndexOf("ytInitialData", at + 1, StringComparison.Ordinal);
            if (at < 0) return null;
            AsoYouTubePage page = Read(html, html.IndexOf('{', at));
            Match version = Version.Match(html);
            if (page != null && version.Success) page.ClientVersion = version.Groups[1].Value;
            return page;
        }

        public static AsoYouTubePage FromJson(string json)
        {
            return Read(json, 0);
        }

        private static AsoYouTubePage Read(string text, int at)
        {
            object root;
            try
            {
                root = AsoJson.ParseAt(text, at);
            }
            catch (FormatException)
            {
                return null;
            }
            AsoYouTubePage page = new AsoYouTubePage
            {
                Title = AsoJson.Text(AsoJson.Path(root, "metadata", "playlistMetadataRenderer", "title")).Trim(),
                Alert = Words(AsoJson.Get(Find(AsoJson.Get(root, "alerts"), "text"), "text")),
            };
            // The page also suggests other videos. The playlist is the first list with videos and holds its own continuation item.
            List<object> list = FirstList(root);
            foreach (object item in list ?? new List<object>()) page.Take(item);
            return page;
        }

        private void Take(object item)
        {
            object tile = IsVideoTile(item) ? AsoJson.Get(item, "lockupViewModel") : null;
            object row = AsoJson.Get(item, "playlistVideoRenderer");
            if (tile != null) Videos.Add(new KeyValuePair<string, string>(AsoJson.Text(AsoJson.Get(tile, "contentId")), AsoJson.Text(AsoJson.Path(tile, "metadata", "lockupMetadataViewModel", "title", "content"))));
            else if (row != null) Videos.Add(new KeyValuePair<string, string>(AsoJson.Text(AsoJson.Get(row, "videoId")), Words(AsoJson.Get(row, "title"))));
            else if ((AsoJson.Get(item, "continuationItemViewModel") ?? AsoJson.Get(item, "continuationItemRenderer")) is object next) More = AsoJson.Text(AsoJson.Get(Find(next, "token"), "token"));
            else Unknown++;
        }

        private static bool IsVideoTile(object item)
        {
            return AsoJson.Text(AsoJson.Path(item, "lockupViewModel", "contentType")).EndsWith("_VIDEO", StringComparison.Ordinal);
        }

        private static List<object> FirstList(object value)
        {
            if (value is List<object> list)
            {
                if (list.Exists(item => IsVideoTile(item) || AsoJson.Get(item, "playlistVideoRenderer") != null)) return list;
                foreach (object item in list)
                {
                    List<object> found = FirstList(item);
                    if (found != null) return found;
                }
            }
            else if (value is Dictionary<string, object> map)
            {
                foreach (object item in map.Values)
                {
                    List<object> found = FirstList(item);
                    if (found != null) return found;
                }
            }
            return null;
        }

        private static object Find(object value, string key)
        {
            IEnumerable<object> children = value as List<object>;
            if (value is Dictionary<string, object> map)
            {
                if (map.ContainsKey(key)) return map;
                children = map.Values;
            }
            if (children == null) return null;
            foreach (object child in children)
            {
                object found = Find(child, key);
                if (found != null) return found;
            }
            return null;
        }

        private static string Words(object text)
        {
            string simple = AsoJson.Text(AsoJson.Get(text, "simpleText"));
            if (simple.Length > 0 || !(AsoJson.Get(text, "runs") is List<object> runs)) return simple;
            return string.Concat(runs.ConvertAll(run => AsoJson.Text(AsoJson.Get(run, "text"))));
        }
    }
}
