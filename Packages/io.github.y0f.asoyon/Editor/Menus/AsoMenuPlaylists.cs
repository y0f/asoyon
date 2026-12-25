// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using UnityEditor;

namespace Asoyon.Editor
{
    public static class AsoMenuPlaylists
    {
        public const string MENU = "Tools/asoyon/Playlist Editor";

        [MenuItem(MENU, false, 100)]
        private static void Open()
        {
            AsoPlaylistWindow.Open();
        }
    }
}
