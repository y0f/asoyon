// asoyon by y0f (jonathan)
using System.Collections.Generic;
using Asoyon.Core;
using VRC.SDKBase;

namespace Asoyon.Editor
{
    // A playlist an importer read, before the creator accepts it. Nothing in the scene has changed yet.
    public sealed class AsoImportedPlaylist
    {
        public string Name = "";
        // Where it came from, in words for the list the creator picks from.
        public string Source = "";
        public readonly List<AsoPlaylistEntry> Entries = new List<AsoPlaylistEntry>();
        // What could not be taken over.
        public readonly List<string> Notes = new List<string>();
        // Subtitle files to read once the playlist is accepted.
        public readonly Dictionary<AsoPlaylistSubtitle, string> SubtitleFiles = new Dictionary<AsoPlaylistSubtitle, string>();

        private int empty;

        // Null when there is no link at all: players keep empty rows, and they would only stop the playlist.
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
                live = live || AsoUrl.IsLiveScheme(url),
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
