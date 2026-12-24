// asoyon by y0f (jonathan)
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
