// asoyon by y0f (jonathan)
using System.Collections.Generic;

namespace Asoyon.Editor
{
    public sealed class AsoImportResult
    {
        public readonly List<AsoImportedPlaylist> Playlists = new List<AsoImportedPlaylist>();
        // Facts that belong to no single playlist.
        public readonly List<string> Notes = new List<string>();
        // Empty when reading worked. Otherwise a sentence that says what to do.
        public string Error = "";

        public static AsoImportResult Failed(string error)
        {
            return new AsoImportResult { Error = error };
        }
    }
}
