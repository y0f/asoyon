using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Asoyon.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using VRC.SDKBase;

namespace Asoyon.Tests
{
    // Drawn in a real window, so these need a graphics device.
    public class AsoPlaylistWindowTests
    {
        private AsoTmpSettings text;
        private AsoPlayerScene scene;
        private AsoConfig config;
        private AsoPlaylist list;
        private AsoPlaylistWindow window;
        private string clipboard;

        [SetUp]
        public void SetUp()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("Windows need a graphics device; run without -nographics.");
            // UdonSharp still wants to look at the players of the tests before, which are gone.
            EditorApplication.delayCall = null;
            clipboard = EditorGUIUtility.systemCopyBuffer;
            text = new AsoTmpSettings();
            scene = new AsoPlayerScene();
            config = scene.Add();
            list = AsoPlaylistEdit.AddPlaylist(config, "Evening");
            Fill(list, 5);
            window = ScriptableObject.CreateInstance<AsoPlaylistWindow>();
            window.position = new Rect(0f, 0f, 1060f, 600f);
            window.Show();
            window.Show(list);
        }

        [TearDown]
        public void TearDown()
        {
            if (window != null) window.Close();
            if (scene == null) return;
            scene.Dispose();
            text.Dispose();
            EditorGUIUtility.systemCopyBuffer = clipboard;
        }

        private static void Fill(AsoPlaylist list, int count)
        {
            AsoPlaylistEdit.Insert(list, -1, Enumerable.Range(1, count).Select(i => new AsoPlaylistEntry { title = "Video " + i, url = new VRCUrl("https://example.com/video/" + i) }).ToList());
        }

        private void Draw(string name = null)
        {
            AsoWindowShot.Draw(window, name == null ? null : "playlists " + name);
        }

        private void Command(string name)
        {
            GUIUtility.keyboardControl = 0;
            window.SendEvent(new Event { type = EventType.ValidateCommand, commandName = name });
            window.SendEvent(new Event { type = EventType.ExecuteCommand, commandName = name });
        }

        private static List<AsoPlaylistRow> Rows(AsoPlaylist list, params int[] indices)
        {
            return indices.Select(i => new AsoPlaylistRow(list, i)).ToList();
        }

        private string Titles()
        {
            return string.Join(" ", list.entries.Select(entry => entry.title.Replace("Video ", "")));
        }

        [Test]
        public void EverySelectionDraws()
        {
            Draw("playlist");
            list.entries[0].subtitles = new[] { new AsoPlaylistSubtitle { lang = "en", label = "English", url = new VRCUrl("https://example.com/en.srt") } };
            list.entries[0].variants = new[] { new AsoPlaylistVariant { url = new VRCUrl("https://example.com/720"), maxResolution = 720 } };
            list.entries[3].url = new VRCUrl("https://example.com/video/1");
            window.Refresh();
            window.Table.Select(Rows(list, 0));
            Draw("one");
            window.Table.Select(Rows(list, 0, 1, 2));
            Draw("several");
            window.Table.Select(new AsoPlaylistRow[0]);
            Draw("none");
        }

        [Test]
        public void TheImportPageDrawsForEverySource()
        {
            window.Import(AsoImportSource.Links, list);
            Draw();
            window.Panel.SetLinks("Night ferry https://example.com/a.mp4\nno link here\nhttps://example.com/b.mp4\thttps://example.com/b-quest.mp4\nhttps://www.youtube.com/playlist?list=PLplay000000");
            Draw("links");
            Assert.AreEqual(2, window.Panel.Result.Playlists.Single().Entries.Count);
            window.Import(AsoImportSource.YouTube, null);
            Draw("youtube");
            window.Panel.ShowFile(AsoAssets.Pkg + "/Tests/Editor/Fixtures/Playlists/asoyon.json");
            Draw("file");
            window.Panel.ShowFile(AsoAssets.Pkg + "/Tests/Editor/Fixtures/Playlists/none.json");
            Draw("error");
            Assert.IsNotEmpty(window.Panel.Result.Error);
        }

        [Test]
        public void AcceptingAnImportAddsAndSelectsTheVideos()
        {
            window.Import(AsoImportSource.Links, list);
            window.Panel.SetLinks("https://example.com/new/1\nhttps://example.com/new/2");
            window.Panel.Accept(config);
            Assert.AreEqual(7, list.entries.Length);
            CollectionAssert.AreEqual(new[] { 5, 6 }, window.Table.SelectedVideos().Select(row => row.Index));
            Assert.AreEqual("Added 2 videos.", window.Message);
            Draw();
            Undo.PerformUndo();
            Assert.AreEqual(5, list.entries.Length);
            Draw();
            Assert.AreEqual(5, window.Table.Shown);
        }

        [Test]
        public void KeysWorkOnTheSelection()
        {
            Draw();
            window.Table.Select(Rows(list, 1));
            Command("Duplicate");
            Assert.AreEqual("1 2 2 3 4 5", Titles());
            Command("Delete");
            Assert.AreEqual("1 2 3 4 5", Titles());
            window.Table.Select(Rows(list, 0, 3));
            Command("Copy");
            StringAssert.StartsWith("{", EditorGUIUtility.systemCopyBuffer);
            window.Table.Select(Rows(list, 4));
            Command("Paste");
            Assert.AreEqual("1 2 3 4 5 1 4", Titles());
            CollectionAssert.AreEqual(new[] { 5, 6 }, window.Table.SelectedVideos().Select(row => row.Index));
            EditorGUIUtility.systemCopyBuffer = "Pasted https://example.com/p";
            window.Table.Select(Rows(list, 0));
            Command("Paste");
            Assert.AreEqual("1 Pasted 2 3 4 5 1 4", Titles());
            EditorGUIUtility.systemCopyBuffer = "nothing to see";
            Command("Paste");
            StringAssert.Contains("no link", window.Message);
            window.Table.Select(Rows(list, 6, 7));
            Command("Delete");
            Assert.AreEqual("1 Pasted 2 3 4 5", Titles());
            Assert.IsEmpty(window.Table.SelectedVideos());
            Command("Delete");
            Assert.AreEqual("1 Pasted 2 3 4 5", Titles(), "nothing is selected");
        }

        // What Unity calls while rows are dragged, with ids as the table hands them out.
        private DragAndDropVisualMode Drop(string position, int parent, int at, params int[] rows)
        {
            AsoPlaylistTable table = window.Table;
            BindingFlags all = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            Type args = typeof(TreeView).GetNestedType("DragAndDropArgs", BindingFlags.NonPublic | BindingFlags.Public);
            object value = Activator.CreateInstance(args);
            FieldInfo where = args.GetField("dragAndDropPosition", all);
            where.SetValue(value, Enum.Parse(where.FieldType, position));
            args.GetField("insertAtIndex", all).SetValue(value, at);
            args.GetField("performDrop", all).SetValue(value, true);
            TreeViewItem root = (TreeViewItem)typeof(TreeView).GetProperty("rootItem", all).GetValue(table);
            args.GetField("parentItem", all).SetValue(value, parent < 0 ? root : root.children[parent]);
            DragAndDrop.PrepareStartDrag();
            DragAndDrop.paths = new string[0];
            DragAndDrop.SetGenericData("Asoyon.PlaylistRows", rows);
            object result = typeof(AsoPlaylistTable).GetMethod("HandleDragAndDrop", all).Invoke(table, new[] { value });
            DragAndDrop.PrepareStartDrag();
            return (DragAndDropVisualMode)result;
        }

        [Test]
        public void DraggingMovesVideosAndPlaylists()
        {
            AsoPlaylist other = AsoPlaylistEdit.AddPlaylist(config, "Other");
            Fill(other, 1);
            window.Refresh();
            AsoPlaylist[] lists = AsoBakeContent.Playlists(config);
            int from = Array.IndexOf(lists, list), to = Array.IndexOf(lists, other);
            int[] Ids(params int[] indices)
            {
                window.Table.Select(Rows(list, indices));
                return window.Table.GetSelection().ToArray();
            }
            Assert.AreEqual(DragAndDropVisualMode.Move, Drop("BetweenItems", from, 4, Ids(0, 1)));
            Assert.AreEqual("3 4 1 2 5", Titles());
            CollectionAssert.AreEqual(new[] { 2, 3 }, window.Table.SelectedVideos().Select(row => row.Index));
            // The editor starts a new undo step with every mouse event.
            Undo.IncrementCurrentGroup();
            Drop("UponItem", to, -1, Ids(0));
            Assert.AreEqual("4 1 2 5", Titles());
            CollectionAssert.AreEqual(new[] { "Video 1", "Video 3" }, other.entries.Select(entry => entry.title));
            Undo.PerformUndo();
            Assert.AreEqual("3 4 1 2 5", Titles());

            window.Refresh();
            Drop("BetweenItems", -1, from, to + 1);
            lists = AsoBakeContent.Playlists(config);
            Assert.Less(Array.IndexOf(lists, other), Array.IndexOf(lists, list));

            window.Table.Show(lists, "video", AsoPlaylistFilter.All);
            Assert.AreEqual(DragAndDropVisualMode.None, Drop("BetweenItems", 0, 0, 1 << 20), "the order is not in sight");
        }

        [Test]
        public void SearchAndFiltersShowTheRightVideos()
        {
            list.entries[1].title = "";
            list.entries[4].url = new VRCUrl("https://example.com/video/1");
            AsoPlaylistTable table = window.Table;
            AsoPlaylist[] lists = { list };
            int Shown(string words, AsoPlaylistFilter filter)
            {
                table.Show(lists, words, filter);
                return table.Shown;
            }
            Assert.AreEqual(5, Shown("", AsoPlaylistFilter.All));
            Assert.AreEqual(1, Shown("VIDEO 3", AsoPlaylistFilter.All));
            Assert.AreEqual(5, Shown("example.com", AsoPlaylistFilter.All));
            Assert.AreEqual(0, Shown("nothing", AsoPlaylistFilter.All));
            Assert.AreEqual(1, Shown("", AsoPlaylistFilter.WithoutTitle));
            Assert.AreEqual(1, Shown("", AsoPlaylistFilter.Repeats));
            list.entries[2].url = new VRCUrl("");
            Assert.AreEqual(1, Shown("", AsoPlaylistFilter.Problems));
        }

        [Test]
        public void TheRepeatsCanBeSelectedAtOnce()
        {
            AsoPlaylistEdit.Duplicate(Rows(list, 0, 2));
            Draw();
            window.SelectRepeats();
            CollectionAssert.AreEqual(new[] { 3, 4 }, window.Table.SelectedVideos().Select(row => row.Index));
            Command("Delete");
            Assert.AreEqual("1 2 3 4 5", Titles());
        }

        [Test]
        public void AChangeFromElsewhereShowsUp()
        {
            Draw();
            Undo.RecordObject(list, "Other tool");
            list.entries = list.entries.Take(2).ToArray();
            EditorUtility.SetDirty(list);
            window.Table.Select(new AsoPlaylistRow[0]);
            Draw();
            Assert.AreEqual(2, window.Table.Shown);
            UnityEngine.Object.DestroyImmediate(config.gameObject);
            Draw();
            Draw("empty");
        }

        [Test]
        public void TwoThousandVideosScrollSmoothly()
        {
            Fill(list, 1995);
            Draw();
            window.Table.Select(Rows(list, 1000));
            Draw("many");
            System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            const int Frames = 60;
            for (int i = 0; i < Frames; i++)
            {
                window.Table.state.scrollPos = new Vector2(0f, i * 600f);
                Draw();
            }
            double frame = clock.Elapsed.TotalMilliseconds / Frames;
            clock.Restart();
            window.Refresh();
            double refresh = clock.Elapsed.TotalMilliseconds;
            clock.Restart();
            AsoPlaylistEdit.Move(Rows(list, 0), list, 1500);
            window.Refresh();
            double move = clock.Elapsed.TotalMilliseconds;
            TestContext.WriteLine("frame " + frame.ToString("0.0") + " ms, refresh " + refresh.ToString("0") + " ms, move " + move.ToString("0") + " ms");
            Assert.Less(frame, 33.0);
            Assert.Less(refresh, 250.0);
            Assert.Less(move, 1000.0);
        }

        [UnityTest]
        public IEnumerator TheActionsOfTheInspectorOpenTheWindow()
        {
            AsoPlaylistActions.Import(list);
            AsoPlaylistWindow opened = Resources.FindObjectsOfTypeAll<AsoPlaylistWindow>().Single(found => found.Panel.Source == AsoImportSource.YouTube);
            Assert.AreSame(list, opened.Panel.Target);
            // Nothing is asked for when every title is there.
            AsoPlaylistActions.FetchTitles(list);
            Assert.IsNull(opened.Job);
            StringAssert.Contains("already has a title", opened.Message);

            using (AsoTestServer server = new AsoTestServer())
            {
                server.Add("/good.mp4", "x", 200, "video/mp4");
                server.Add("/page", "<title>Found</title>");
                list.entries = new[] { "/good.mp4", "/bad.mp4" }.Select(path => new AsoPlaylistEntry { url = new VRCUrl(server.Address + path) }).ToArray();
                AsoPlaylistActions.CheckLinks(list);
                yield return Finish(opened);
                StringAssert.StartsWith("1 of 2 links work, 1 is broken.", opened.Message);
                StringAssert.Contains("anymore", opened.Table.Problem(list.entries[1]));
                Assert.IsNull(opened.Table.Problem(list.entries[0]));

                list.entries = new[] { new AsoPlaylistEntry { url = new VRCUrl(server.Address + "/page") }, new AsoPlaylistEntry() };
                AsoPlaylistActions.FetchTitles(list);
                yield return Finish(opened);
                Assert.AreEqual("Found", list.entries[0].title);
                Assert.AreEqual("Filled in 1 title.", opened.Message);
                Undo.PerformUndo();
                Assert.AreEqual("", list.entries[0].title);
            }
            opened.Close();
        }

        private static IEnumerator Finish(AsoPlaylistWindow opened)
        {
            double until = EditorApplication.timeSinceStartup + 20.0;
            while (opened.Job != null && EditorApplication.timeSinceStartup < until) yield return null;
            Assert.IsNull(opened.Job, "the job did not end");
        }

        // A script can leave a row empty; Unity fills it only when it saves the object.
        [Test]
        public void AnEmptyRowOfAScriptIsAnEmptyVideo()
        {
            list.entries = new[] { list.entries[0], null };
            window.Refresh();
            Draw();
            Assert.AreEqual(2, window.Table.Shown);
            window.Table.Select(AsoPlaylistEdit.Rows(list));
            Draw();
            AsoPlaylistEdit.SortByTitle(list);
            Assert.AreEqual("Video 1", list.entries[0].title);
        }

        [Test]
        public void ATableFileGivesTitlesAndMobileLinks()
        {
            string file = Path.Combine(Path.GetTempPath(), "asoyon-" + Guid.NewGuid().ToString("N") + ".csv");
            try
            {
                foreach (string separator in new[] { ",", ";" })
                {
                    File.WriteAllText(file, "Link,Title,Mobile\nhttps://example.com/a.mp4,\"Night, ferry\",https://example.com/q.mp4\nhttps://example.com/b.mp4,\"Say \"\"hi\"\"\",\n".Replace(",", separator));
                    window.Panel.ShowFile(file);
                    List<AsoPlaylistEntry> found = window.Panel.Result.Playlists.Single().Entries;
                    CollectionAssert.AreEqual(new[] { "https://example.com/a.mp4", "https://example.com/b.mp4" }, found.Select(entry => entry.url.Get()));
                    Assert.AreEqual("https://example.com/q.mp4", found[0].urlMobile.Get());
                    CollectionAssert.AreEqual(new[] { "Night" + separator + " ferry", "Say \"hi\"" }, found.Select(entry => entry.title));
                }
            }
            finally
            {
                File.Delete(file);
            }
        }

        [UnityTest]
        public IEnumerator TitlesGoToThePlayerTheyWereAskedFor()
        {
            AsoConfig other = scene.Add();
            using (AsoTestServer server = new AsoTestServer())
            {
                server.Add("/page", "<title>Found</title>").Delay = 300;
                list.entries = new[] { new AsoPlaylistEntry { url = new VRCUrl(server.Address + "/page") } };
                window.FetchTitles(AsoPlaylistEdit.Rows(list));
                window.Show(other);
                yield return Finish(window);
                Assert.AreEqual("Found", list.entries[0].title);
            }
        }

        [Test]
        public void ClosingTheWindowStopsItsWork()
        {
            using (AsoTestServer server = new AsoTestServer())
            {
                server.Add("/slow.mp4", "x", 200, "video/mp4").Delay = 2000;
                list.entries = new[] { new AsoPlaylistEntry { url = new VRCUrl(server.Address + "/slow.mp4") } };
                window.CheckLinks(AsoPlaylistEdit.Rows(list));
                AsoLinkJob job = window.Job;
                Assert.IsTrue(job.Running);
                Draw("working");
                bool cancelled = false;
                window.Import(AsoImportSource.YouTube, null);
                window.Panel.Read(token =>
                {
                    token.Register(() => cancelled = true);
                    return new TaskCompletionSource<AsoImportResult>().Task;
                });
                Draw();
                window.Close();
                Assert.IsFalse(job.Running);
                Assert.IsTrue(cancelled);
            }
        }

        [Test]
        public void APlaylistWithoutAPlayerIsEditedByItself()
        {
            GameObject lone = new GameObject("Lone list");
            AsoPlaylist own = lone.AddComponent<AsoPlaylist>();
            window.Show(own);
            Draw("lone");
            window.Paste("https://example.com/a");
            Assert.AreEqual(1, own.entries.Length);
        }

        [Test]
        public void TheMenuItemOpensTheWindow()
        {
            window.Close();
            Assert.IsTrue(EditorApplication.ExecuteMenuItem(AsoMenuPlaylists.MENU));
            AsoPlaylistWindow opened = Resources.FindObjectsOfTypeAll<AsoPlaylistWindow>().Single();
            Assert.Greater(opened.Table.Shown, 0, "it finds the player of the scene");
            opened.Close();
        }
    }
}
