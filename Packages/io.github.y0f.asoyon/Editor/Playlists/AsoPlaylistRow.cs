// asoyon by y0f (jonathan)
using System;

namespace Asoyon.Editor
{
    // One video: a playlist and a place in it.
    public readonly struct AsoPlaylistRow : IEquatable<AsoPlaylistRow>
    {
        public readonly AsoPlaylist List;
        public readonly int Index;

        public AsoPlaylistRow(AsoPlaylist list, int index)
        {
            List = list;
            Index = index;
        }

        // Null when the video is gone.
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
