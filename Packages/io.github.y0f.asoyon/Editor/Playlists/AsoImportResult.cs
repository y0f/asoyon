// asoyon by y0f (jonathan)
using System.Collections.Generic;

namespace Asoyon.Editor
{
    public sealed class AsoImportResult
    {
        public readonly List<AsoImportedPlaylist> Playlists = new List<AsoImportedPlaylist>();
        // Notes that belong to no single playlist.
        public readonly List<string> Notes = new List<string>();
        // Empty on success, otherwise a sentence that tells the creator what to do.
        public string Error = "";

        public static AsoImportResult Failed(string error)
        {
            return new AsoImportResult { Error = error };
        }
    }
}
