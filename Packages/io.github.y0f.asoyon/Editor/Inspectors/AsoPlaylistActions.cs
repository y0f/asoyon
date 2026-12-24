// asoyon by y0f (jonathan)
namespace Asoyon.Editor
{
    // The buttons of the playlist inspector. Each opens the playlist window, which shows the progress and the results.
    public static class AsoPlaylistActions
    {
        public static void Import(AsoPlaylist list)
        {
            AsoPlaylistWindow.Open(list).Import(AsoImportSource.YouTube, list);
        }

        // The caller has asked the creator before anything goes over the network.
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
