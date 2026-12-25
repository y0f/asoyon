// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System.Collections.Generic;
using Asoyon.Core;
using VRC.SDKBase;

namespace Asoyon.Editor
{
    // A playlist that was read but not yet accepted by the creator. The scene has not changed.
    public sealed class AsoImportedPlaylist
    {
        public string Name = "";
        // Shown to the creator.
        public string Source = "";
        public readonly List<AsoPlaylistEntry> Entries = new List<AsoPlaylistEntry>();
        // What could not be imported, as sentences for the creator.
        public readonly List<string> Notes = new List<string>();
        // Subtitle files to read after the playlist is accepted.
        public readonly Dictionary<AsoPlaylistSubtitle, string> SubtitleFiles = new Dictionary<AsoPlaylistSubtitle, string>();

        private int empty;

        // Returns null when there is no link: an empty row would stop the playlist.
        public AsoPlaylistEntry Add(string title, string url, string urlMobile = "", AsoBackendChoice backend = AsoBackendChoice.Auto, bool live = false)
        {
            url = (url ?? "").Trim();
            urlMobile = (urlMobile ?? "").Trim();
            if (url.Length == 0) url = urlMobile;
            if (urlMobile == url) urlMobile = "";
            if (url.Length == 0)
            {
                empty++;
                return null;
            }
            AsoPlaylistEntry entry = new AsoPlaylistEntry
            {
                title = (title ?? "").Trim(),
                url = new VRCUrl(url),
                urlMobile = new VRCUrl(urlMobile),
                backend = backend,
                live = live || AsoUrl.IsLiveScheme(url) || AsoUrl.IsKnownLive(url),
            };
            Entries.Add(entry);
            return entry;
        }

        public void NoteEmpty()
        {
            if (empty > 0) Notes.Add(empty == 1 ? "1 row without a link was left out." : empty + " rows without a link were left out.");
            empty = 0;
        }
    }
}
