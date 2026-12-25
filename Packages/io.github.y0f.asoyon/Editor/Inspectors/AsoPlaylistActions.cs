// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
namespace Asoyon.Editor
{
    public static class AsoPlaylistActions
    {
        public static void Import(AsoPlaylist list)
        {
            AsoPlaylistWindow.Open(list).Import(AsoImportSource.YouTube, list);
        }

        // Uses the network: the caller must ask the creator first.
        public static void FetchTitles(AsoPlaylist list)
        {
            AsoPlaylistWindow.Open(list).FetchTitles(AsoPlaylistEdit.Rows(list));
        }

        public static void CheckLinks(AsoPlaylist list)
        {
            AsoPlaylistWindow.Open(list).CheckLinks(AsoPlaylistEdit.Rows(list));
        }
    }
}
