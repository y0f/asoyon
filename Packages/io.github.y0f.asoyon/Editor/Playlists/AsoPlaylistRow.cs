// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;

namespace Asoyon.Editor
{
    public readonly struct AsoPlaylistRow : IEquatable<AsoPlaylistRow>
    {
        public readonly AsoPlaylist List;
        public readonly int Index;

        public AsoPlaylistRow(AsoPlaylist list, int index)
        {
            List = list;
            Index = index;
        }

        // Null when the video was removed.
        public AsoPlaylistEntry Entry
        {
            get { return List != null && List.entries != null && Index >= 0 && Index < List.entries.Length ? List.entries[Index] : null; }
        }

        public bool Equals(AsoPlaylistRow other)
        {
            return ReferenceEquals(List, other.List) && Index == other.Index;
        }

        public override bool Equals(object other)
        {
            return other is AsoPlaylistRow row && Equals(row);
        }

        public override int GetHashCode()
        {
            return (ReferenceEquals(List, null) ? 0 : List.GetInstanceID()) * 397 ^ Index;
        }
    }
}
