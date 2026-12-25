using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Asoyon.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Asoyon.Tests
{
    public class AsoYouTubeImportTests
    {
        private const string Id = "PLplay000000";
        private const string Link = "https://www.youtube.com/playlist?list=" + Id;

        private AsoTestServer server;
        private string folder;
        private AsoImportResult result;

        [SetUp]
        public void SetUp()
        {
            server = new AsoTestServer();
            folder = Path.Combine(Path.GetTempPath(), "aso-youtube-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            result = null;
        }

        [TearDown]
        public void TearDown()
        {
            server.Dispose();
            Directory.Delete(folder, true);
        }

        private static string Tile(string id, string title)
        {
            return "{\"lockupViewModel\":{\"contentImage\":{},\"metadata\":{\"lockupMetadataViewModel\":{\"title\":{\"content\":" + AsoJson.Quote(title) + "}}},\"contentId\":\"" + id + "\",\"contentType\":\"LOCKUP_CONTENT_TYPE_VIDEO\"}}";
        }

        private static string Row(string id, string title)
        {
            return "{\"playlistVideoRenderer\":{\"videoId\":\"" + id + "\",\"title\":{\"runs\":[{\"text\":" + AsoJson.Quote(title) + "}]}}}";
        }

        private static string More(string token)
        {
            return "{\"continuationItemViewModel\":{\"continuationCommand\":{\"innertubeCommand\":{\"continuationCommand\":{\"token\":\"" + token + "\"}}}}}";
        }

        // A YouTube page has the playlist, then a list of suggestions with its own continuation token.
        private static string Page(params string[] items)
        {
            return "<html><script>if (window['ytInitialData']) {}</script><script>ytcfg.set({\"INNERTUBE_CONTEXT_CLIENT_VERSION\":\"2.1.2\"});</script><script>var ytInitialData = "
                + "{\"contents\":{\"sectionListRenderer\":{\"contents\":[{\"itemSectionRenderer\":{\"contents\":[" + string.Join(",", items) + "]}},"
                + More("SUGGESTIONS") + ",{\"shelf\":[" + Tile("suggested00", "Suggested") + "]}]}},\"metadata\":{\"playlistMetadataRenderer\":{\"title\":\"Mix; \\u003cone\\u003e\"}}};</script></html>";
        }

        private IEnumerator Wait(Task<AsoImportResult> task)
        {
            double until = EditorApplication.timeSinceStartup + 20.0;
            while (!task.IsCompleted && EditorApplication.timeSinceStartup < until) yield return null;
            Assert.IsTrue(task.IsCompleted, "no answer");
            result = task.Result;
        }

        private Task<AsoImportResult> Read(string link, string binary = "", List<int> progress = null)
        {
            return AsoYouTubeImport.Read(link, binary, server.Address, count => progress?.Add(count), CancellationToken.None);
        }

        private string Binary(params string[] lines)
        {
            string path = Path.Combine(folder, "yt-dlp.cmd");
            File.WriteAllText(path, "@echo off\r\n" + string.Join("\r\n", lines) + "\r\n");
            return path;
        }

        private string[] Videos()
        {
            Assert.AreEqual("", result.Error);
            return result.Playlists.Single().Entries.Select(entry => entry.title + "|" + entry.url.Get()).ToArray();
        }

        [UnityTest]
        public IEnumerator ThePageAndWhatFollowsItGiveAllVideos()
        {
            server.Add("/playlist", Page(Tile("aaaaaaaaaaa", "One & \"two\""), Tile("bbbbbbbbbbb", "[Private video]"), More("NEXT")));
            server.Add("/youtubei/v1/browse", "{\"onResponseReceivedActions\":[{\"appendContinuationItemsAction\":{\"continuationItems\":[" + Tile("ccccccccccc", "Three") + "]}}]}", 200, "application/json");
            List<int> progress = new List<int>();
            yield return Wait(Read(Link, "", progress));
            CollectionAssert.AreEqual(new[] { "One & \"two\"|https://www.youtube.com/watch?v=aaaaaaaaaaa", "Three|https://www.youtube.com/watch?v=ccccccccccc" }, Videos());
            Assert.AreEqual("Mix; <one>", result.Playlists[0].Name);
            Assert.AreEqual("1 video was left out: private or deleted.", result.Playlists[0].Notes.Single());
            CollectionAssert.AreEqual(new[] { 1 }, progress);
            CollectionAssert.AreEqual(new[] { "GET /playlist?list=" + Id + "&hl=en", "POST /youtubei/v1/browse?prettyPrint=false" }, server.Asked);
            StringAssert.Contains("\"clientVersion\":\"2.1.2\"", server.Bodies[1]);
            StringAssert.Contains("\"continuation\":\"NEXT\"", server.Bodies[1]);
        }

        [UnityTest]
        public IEnumerator ItemsOfAnotherKindAreCountedOnceForTheWholeList()
        {
            const string Short = "{\"shortsLockupViewModel\":{}}";
            server.Add("/playlist", Page(Tile("aaaaaaaaaaa", "One"), Short));
            yield return Wait(Read(Link));
            StringAssert.StartsWith("1 item is of a kind", result.Playlists[0].Notes.Single());

            server.Add("/playlist", Page(Tile("aaaaaaaaaaa", "One"), Short, More("NEXT")));
            server.Add("/youtubei/v1/browse", "{\"continuationItems\":[" + Tile("ccccccccccc", "Three") + "," + Short + "," + Short + "]}", 200, "application/json");
            yield return Wait(Read(Link));
            Assert.AreEqual(2, Videos().Length);
            StringAssert.StartsWith("3 items are of a kind", result.Playlists[0].Notes.Single());
        }

        [UnityTest]
        public IEnumerator TheOlderLayoutOfThePageReadsToo()
        {
            server.Add("/playlist", Page(Row("aaaaaaaaaaa", "One"), Row("bbbbbbbbbbb", "Two")));
            yield return Wait(Read("https://www.youtube.com/watch?v=aaaaaaaaaaa&list=" + Id));
            Assert.AreEqual(2, Videos().Length);
            Assert.IsEmpty(result.Playlists[0].Notes);
        }

        [UnityTest]
        public IEnumerator WhenTheRestCannotBeReadTheFirstPartIsKept()
        {
            server.Add("/playlist", Page(Tile("aaaaaaaaaaa", "One"), More("NEXT")));
            yield return Wait(Read(Link));
            Assert.AreEqual(1, Videos().Length);
            StringAssert.Contains("only the first 1 videos", result.Playlists[0].Notes.Single());
        }

        [UnityTest]
        public IEnumerator FailuresSayWhatToDo()
        {
            foreach (string link in new[] { "", "https://example.com/playlist?list=" + Id, "https://www.youtube.com/watch?v=aaaaaaaaaaa" })
            {
                yield return Wait(Read(link));
                StringAssert.Contains("copy the address", result.Error);
            }
            yield return Wait(Read("https://www.youtube.com/watch?v=aaaaaaaaaaa&list=RDaaaaaaaaaaa"));
            StringAssert.Contains("mix", result.Error);
            Assert.IsEmpty(server.Asked, "nothing was asked for a link that cannot work");

            server.Add("/playlist", "<script>var ytInitialData = {\"alerts\":[{\"alertRenderer\":{\"type\":\"ERROR\",\"text\":{\"runs\":[{\"text\":\"The playlist does not exist.\"}]}}}]};</script>");
            yield return Wait(Read(Link));
            StringAssert.Contains("The playlist does not exist. Set it to Public", result.Error);

            server.Add("/playlist", "<html>something new</html>");
            yield return Wait(Read(Link));
            StringAssert.Contains("full yt-dlp", result.Error);

            server.Add("/playlist", "", 429);
            yield return Wait(Read(Link));
            StringAssert.Contains("slow down", result.Error);

            server.Dispose();
            yield return Wait(Read(Link));
            StringAssert.Contains("could not be reached", result.Error);
        }

        [UnityTest, UnityPlatform(RuntimePlatform.WindowsEditor)]
        public IEnumerator AFullYtDlpIsAskedFirst()
        {
            File.WriteAllText(folder + "/list.json", "{\"title\":\"From yt-dlp\",\"entries\":[{\"id\":\"aaaaaaaaaaa\",\"title\":\"\\u3042\"},{\"id\":\"bbbbbbbbbbb\",\"title\":\"[Deleted video]\"},{\"id\":\"ccccccccccc\",\"title\":null}]}");
            yield return Wait(Read(Link, Binary("echo %* > \"%~dp0asked.txt\"", "echo WARNING: something 1>&2", "type \"%~dp0list.json\"")));
            CollectionAssert.AreEqual(new[] { "\u3042|https://www.youtube.com/watch?v=aaaaaaaaaaa", "|https://www.youtube.com/watch?v=ccccccccccc" }, Videos());
            Assert.AreEqual("From yt-dlp", result.Playlists[0].Name);
            StringAssert.Contains("--flat-playlist -J -- \"" + Link + "\"", File.ReadAllText(folder + "/asked.txt"));
            Assert.IsEmpty(server.Asked);
        }

        [UnityTest, UnityPlatform(RuntimePlatform.WindowsEditor)]
        public IEnumerator AReducedYtDlpGivesWayToThePage()
        {
            server.Add("/playlist", Page(Tile("aaaaaaaaaaa", "One")));
            yield return Wait(Read(Link, Binary("echo yt-dlp.exe: error: no such option: --flat-playlist 1>&2", "exit /b 2")));
            Assert.AreEqual(1, Videos().Length);
        }

        [UnityTest, UnityPlatform(RuntimePlatform.WindowsEditor)]
        public IEnumerator TheReasonOfYtDlpIsShown()
        {
            yield return Wait(Read(Link, Binary("echo ERROR: [youtube:tab] The playlist does not exist. 1>&2", "exit /b 1")));
            StringAssert.Contains("The playlist does not exist. Set it to Public", result.Error);
            Assert.IsEmpty(server.Asked);
        }

        [UnityTest]
        public IEnumerator ReadingCanBeStopped()
        {
            server.Add("/playlist", "x").Delay = 3000;
            CancellationTokenSource stop = new CancellationTokenSource();
            Task<AsoImportResult> task = AsoYouTubeImport.Read(Link, "", server.Address, count => { }, stop.Token);
            yield return null;
            double started = EditorApplication.timeSinceStartup;
            stop.Cancel();
            while (!task.IsCompleted && EditorApplication.timeSinceStartup - started < 10.0) yield return null;
            Assert.IsTrue(task.IsCanceled);
            Assert.Less(EditorApplication.timeSinceStartup - started, 2.0);
        }

        [Test]
        public void AListOfFiveThousandVideosIsReadQuickly()
        {
            StringBuilder json = new StringBuilder("{\"title\":\"Big\",\"entries\":[");
            for (int i = 0; i < 5000; i++) json.Append(i > 0 ? "," : "").Append("{\"id\":\"v").Append(i.ToString("0000000000")).Append("\",\"title\":\"Video ").Append(i).Append("\",\"thumbnails\":[{\"url\":\"https://i.example.com/x.jpg\",\"height\":94}]}");
            System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            result = AsoYouTubeImport.FromYtDlp(json.Append("]}").ToString());
            Assert.AreEqual(5000, Videos().Length);
            Assert.Less(clock.Elapsed.TotalSeconds, 3.0);
        }
    }
}
