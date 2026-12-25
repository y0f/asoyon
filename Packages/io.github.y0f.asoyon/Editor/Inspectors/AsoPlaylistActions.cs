// asoyon by y0f (jonathan)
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
