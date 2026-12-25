// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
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
