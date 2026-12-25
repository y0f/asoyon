using System.Collections.Generic;
using System.Linq;
using Asoyon.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using VRC.SDKBase;

namespace Asoyon.Tests
{
    public class AsoPlaylistEditTests
    {
        private AsoTmpSettings text;
        private AsoPlayerScene scene;
        private AsoConfig config;
        private AsoPlaylist a;
        private AsoPlaylist b;

        [SetUp]
        public void SetUp()
        {
            text = new AsoTmpSettings();
            scene = new AsoPlayerScene();
            config = scene.Add();
            a = Add("A", 5);
            b = Add("B", 2);
            Undo.IncrementCurrentGroup();
        }

        [TearDown]
        public void TearDown()
        {
            scene.Dispose();
            text.Dispose();
        }

        private AsoPlaylist Add(string name, int count)
        {
            AsoPlaylist list = AsoPlaylistEdit.AddPlaylist(config, name);
            AsoPlaylistEdit.Insert(list, -1, Enumerable.Range(1, count).Select(i => Entry(name.ToLowerInvariant() + i)).ToList());
            return list;
        }

        private static AsoPlaylistEntry Entry(string name)
        {
            return new AsoPlaylistEntry { title = name, url = new VRCUrl("https://example.com/" + name) };
        }

        private static string Titles(AsoPlaylist list)
        {
            return string.Join(" ", list.entries.Select(entry => entry.title));
        }

        private static List<AsoPlaylistRow> Rows(AsoPlaylist list, params int[] indices)
        {
            return indices.Select(i => new AsoPlaylistRow(list, i)).ToList();
        }

        private static string Indices(IEnumerable<AsoPlaylistRow> rows)
        {
            return string.Join(" ", rows.Select(row => row.List.name + row.Index));
        }

        [TestCase(new[] { 0 }, 3, "a2 a3 a1 a4 a5", "A2")]
        [TestCase(new[] { 0 }, 0, "a1 a2 a3 a4 a5", "A0")]
        [TestCase(new[] { 0 }, 1, "a1 a2 a3 a4 a5", "A0")]
        [TestCase(new[] { 4 }, 0, "a5 a1 a2 a3 a4", "A0")]
        [TestCase(new[] { 0, 2, 4 }, 3, "a2 a1 a3 a5 a4", "A1 A2 A3")]
        [TestCase(new[] { 1, 2 }, -1, "a1 a4 a5 a2 a3", "A3 A4")]
        [TestCase(new[] { 0, 1, 2, 3, 4 }, 2, "a1 a2 a3 a4 a5", "A0 A1 A2 A3 A4")]
        public void MoveInOnePlaylist(int[] rows, int at, string order, string selected)
        {
            List<AsoPlaylistRow> moved = AsoPlaylistEdit.Move(Rows(a, rows), a, at);
            Assert.AreEqual(order, Titles(a));
            Assert.AreEqual(selected, Indices(moved));
            // A drop at the same place makes no undo step.
            if (order != "a1 a2 a3 a4 a5") Undo.PerformUndo();
            Assert.AreEqual("a1 a2 a3 a4 a5", Titles(a));
        }

        [Test]
        public void MoveFromTwoPlaylistsIsOneUndo()
        {
            List<AsoPlaylistRow> moved = AsoPlaylistEdit.Move(Rows(a, 1, 3).Concat(Rows(b, 0)).ToList(), b, 1);
            Assert.AreEqual("a1 a3 a5", Titles(a));
            Assert.AreEqual("a2 a4 b1 b2", Titles(b));
            Assert.AreEqual("B0 B1 B2", Indices(moved));
            Undo.PerformUndo();
            Assert.AreEqual("a1 a2 a3 a4 a5 / b1 b2", Titles(a) + " / " + Titles(b));
            Undo.PerformRedo();
            Assert.AreEqual("a1 a3 a5 / a2 a4 b1 b2", Titles(a) + " / " + Titles(b));
        }

        [Test]
        public void RemoveAndDuplicate()
        {
            AsoPlaylistEdit.Remove(Rows(a, 0, 4).Concat(Rows(b, 1)));
            Assert.AreEqual("a2 a3 a4 / b1", Titles(a) + " / " + Titles(b));
            Undo.PerformUndo();
            Assert.AreEqual("a1 a2 a3 a4 a5 / b1 b2", Titles(a) + " / " + Titles(b));

            Undo.IncrementCurrentGroup();
            List<AsoPlaylistRow> added = AsoPlaylistEdit.Duplicate(Rows(a, 0, 2));
            Assert.AreEqual("a1 a2 a3 a1 a3 a4 a5", Titles(a));
            Assert.AreEqual("A3 A4", Indices(added));
        }

        [Test]
        public void ACopySharesNothingWithTheOriginal()
        {
            AsoPlaylistEntry entry = Entry("x");
            entry.live = true;
            entry.backend = AsoBackendChoice.AVPro;
            entry.variants = new[] { new AsoPlaylistVariant { url = new VRCUrl("https://example.com/v"), platforms = AsoPlatforms.PC, backend = AsoBackendChoice.Unity, maxResolution = 720, lowLatency = true } };
            entry.subtitles = new[] { new AsoPlaylistSubtitle { lang = "en", label = "E", encoding = AsoTextEncoding.Big5, url = new VRCUrl("https://example.com/s") } };
            AsoPlaylistEntry copy = AsoPlaylistEdit.Copy(entry);
            Assert.AreEqual(EditorJsonUtility.ToJson(new Box { entry = entry }), EditorJsonUtility.ToJson(new Box { entry = copy }));
            Assert.AreNotSame(entry.url, copy.url);
            Assert.AreNotSame(entry.urlMobile, copy.urlMobile);
            Assert.AreNotSame(entry.variants[0], copy.variants[0]);
            Assert.AreNotSame(entry.variants[0].url, copy.variants[0].url);
            Assert.AreNotSame(entry.subtitles[0].url, copy.subtitles[0].url);
            Assert.AreEqual("", AsoPlaylistEdit.Copy(new AsoPlaylistEntry { url = null, variants = null, subtitles = null }).url.Get());
        }

        [System.Serializable]
        private class Box
        {
            public AsoPlaylistEntry entry;
        }

        [Test]
        public void RepeatsAreCountedPerPlaylistAndEmptyLinksAreNone()
        {
            a.entries = new[]
            {
                new AsoPlaylistEntry { url = new VRCUrl("https://youtu.be/dQw4w9WgXcQ") }, new AsoPlaylistEntry(), new AsoPlaylistEntry(), new AsoPlaylistEntry { url = null },
                new AsoPlaylistEntry { url = new VRCUrl("https://www.youtube.com/watch?v=dQw4w9WgXcQ") },
            };
            b.entries = new[] { new AsoPlaylistEntry { url = new VRCUrl("https://youtu.be/dQw4w9WgXcQ") } };
            Assert.AreEqual("A4", Indices(AsoPlaylistEdit.Repeats(new[] { a, b })));
        }

        [Test]
        public void TitlesFillOnlyWhatIsEmpty()
        {
            a.entries[1].title = " ";
            a.entries[2].title = "";
            Undo.IncrementCurrentGroup();
            Dictionary<string, string> titles = a.entries.ToDictionary(entry => entry.url.Get(), entry => "new");
            Assert.AreEqual(2, AsoPlaylistEdit.SetTitles(new[] { a, b }, titles));
            Assert.AreEqual("a1 new new a4 a5", Titles(a));
        }

        [Test]
        public void SortAndReverse()
        {
            a.entries[0].title = "";
            AsoPlaylistEdit.Reverse(a);
            Assert.AreEqual("a5 a4 a3 a2 ", Titles(a));
            AsoPlaylistEdit.SortByTitle(a);
            Assert.AreEqual("a2 a3 a4 a5 ", Titles(a));
        }

        [Test]
        public void LinksFromATemplate()
        {
            a.entries[1].urlMobile = new VRCUrl("https://example.com/own");
            a.entries[2].url = new VRCUrl("");
            Assert.AreEqual(1, AsoPlaylistEdit.MakeLinks(Rows(a, 0, 1, 2), "https://proxy.example/?u={encoded}", false));
            Assert.AreEqual("https://proxy.example/?u=https%3A%2F%2Fexample.com%2Fa1", a.entries[0].urlMobile.Get());
            Assert.AreEqual("https://example.com/own", a.entries[1].urlMobile.Get());

            Assert.AreEqual(2, AsoPlaylistEdit.MakeLinks(Rows(a, 0, 1, 2), "https://proxy.example/{url}", true));
            Assert.AreEqual(0, AsoPlaylistEdit.MakeLinks(Rows(a, 0, 1, 2), "https://proxy.example/{url}", true), "a second time adds nothing");
            Assert.AreEqual("https://proxy.example/https://example.com/a1", a.entries[0].variants.Single().url.Get());
        }

        [Test]
        public void PlaylistsAreAddedMovedAndRemoved()
        {
            CollectionAssert.AreEqual(new[] { a, b }, AsoBakeContent.Playlists(config).Where(list => list == a || list == b));
            AsoPlaylistEdit.MovePlaylist(b, a);
            CollectionAssert.AreEqual(new[] { b, a }, AsoBakeContent.Playlists(config).Where(list => list == a || list == b));
            AsoPlaylistEdit.MovePlaylist(b, null);
            CollectionAssert.AreEqual(new[] { a, b }, AsoBakeContent.Playlists(config).Where(list => list == a || list == b));
            Assert.IsFalse(AsoPlaylistEdit.IsFixed(a));
            Undo.IncrementCurrentGroup();
            AsoPlaylistEdit.RemovePlaylist(a);
            Assert.IsFalse(AsoBakeContent.Playlists(config).Contains(a));
            Undo.PerformUndo();
            Assert.AreEqual(2, AsoBakeContent.Playlists(config).Count(list => list.playlistName == "A" || list.playlistName == "B"));
        }

        [Test]
        public void APlaylistOfThePrefabStays()
        {
            AsoConfig preset = scene.Add(AsoMenuSetup.Preset("With Playlist"));
            AsoPlaylist own = AsoBakeContent.Playlists(preset).First();
            Assert.IsTrue(AsoPlaylistEdit.IsFixed(own));
            AsoPlaylistEdit.Insert(own, -1, new[] { Entry("new") });
            Assert.IsTrue(PrefabUtility.GetPropertyModifications(own).Any(change => change.propertyPath == "entries.Array.size"), "the change is an override of the instance");
        }

        [Test]
        public void APlaylistOfThePrefabCanBeRemoved()
        {
            AsoConfig preset = scene.Add(AsoMenuSetup.Preset("With Playlist"));
            AsoPlaylist own = AsoBakeContent.Playlists(preset).First();
            int count = AsoBakeContent.Playlists(preset).Length;
            Undo.IncrementCurrentGroup();
            AsoPlaylistEdit.RemovePlaylist(own);
            Assert.AreEqual(count - 1, AsoBakeContent.Playlists(preset).Length);
            Assert.AreEqual(1, PrefabUtility.GetRemovedGameObjects(PrefabUtility.GetNearestPrefabInstanceRoot(preset)).Count);
            Undo.PerformUndo();
            Assert.AreEqual(count, AsoBakeContent.Playlists(preset).Length);
        }

        [Test]
        public void AnImportMakesPlaylistsAndReadsSubtitles()
        {
            AsoImportedPlaylist imported = new AsoImportedPlaylist { Name = "Movies/2026" };
            AsoPlaylistEntry entry = imported.Add("One", "https://example.com/1");
            entry.subtitles = new[] { new AsoPlaylistSubtitle { lang = "", label = "x" } };
            imported.SubtitleFiles[entry.subtitles[0]] = AsoAssets.Pkg + "/Tests/Editor/Fixtures/Subtitles/island.ja.vtt";
            Object selected = Selection.activeObject;
            List<AsoPlaylistRow> rows = AsoPlaylistEdit.Import(config, null, new[] { imported });
            AsoPlaylist made = rows.Single().List;
            Assert.AreEqual("Movies/2026", made.playlistName);
            Assert.AreSame(config.transform.Find("Content"), made.transform.parent);
            Assert.AreSame(selected, Selection.activeObject);
            AsoPlaylistSubtitle track = made.entries[0].subtitles.Single();
            Assert.AreEqual("ja", track.lang);
            Assert.IsNotNull(track.file);
            StringAssert.Contains("-->", track.file.text);

            AsoPlaylistEdit.Import(config, a, new[] { imported });
            Assert.AreEqual(6, a.entries.Length);
            Assert.AreNotSame(made.entries[0].url, a.entries[5].url);
        }

        [Test]
        public void EmptyLinksSurviveSavingAndBaking()
        {
            AsoPlaylistEdit.Insert(a, 0, new[] { new AsoPlaylistEntry(), Entry("full"), new AsoPlaylistEntry { url = null, urlMobile = null } });
            using (SerializedObject data = new SerializedObject(a)) Assert.AreEqual(8, data.FindProperty("entries").arraySize);
            CollectionAssert.AreEqual(new[] { "", "https://example.com/full", "" }, a.entries.Take(3).Select(entry => AsoPlaylistEdit.Text(entry.url)));
            Assert.AreEqual("", VRCUrl.Empty.Get());
            GameObject player = config.gameObject;
            scene.Bake();
            AsoContent content = AsoPlayerScene.Of<AsoContent>(player);
            CollectionAssert.IsSubsetOf(new[] { "", "https://example.com/full", "https://example.com/a1" }, AsoPlayerScene.Text(content.trackMain));
        }

        [TestCase(-1, "")]
        [TestCase(5, "")]
        [TestCase(4, "a5")]
        public void ARowThatIsGoneHasNoEntry(int index, string title)
        {
            AsoPlaylistEntry entry = new AsoPlaylistRow(a, index).Entry;
            Assert.AreEqual(title, entry != null ? entry.title : "");
            Assert.IsNull(new AsoPlaylistRow(null, 0).Entry);
        }
    }
}
