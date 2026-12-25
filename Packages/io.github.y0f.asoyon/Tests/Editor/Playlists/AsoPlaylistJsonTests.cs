using System;
using System.IO;
using System.Linq;
using Asoyon.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using VRC.SDKBase;

namespace Asoyon.Tests
{
    public class AsoPlaylistJsonTests
    {
        private const string Fixtures = AsoAssets.Pkg + "/Tests/Editor/Fixtures/Playlists/";
        private const string Srt = AsoAssets.Pkg + "/Tests/Editor/Fixtures/Subtitles/basic.srt";

        private GameObject holder;
        private AsoPlaylist list;
        private string folder;

        [SetUp]
        public void SetUp()
        {
            holder = new GameObject("My list");
            list = holder.AddComponent<AsoPlaylist>();
            folder = Path.Combine(Path.GetTempPath(), "aso-json-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(holder);
            Directory.Delete(folder, true);
        }

        private static AsoImportedPlaylist One(AsoImportResult result)
        {
            Assert.AreEqual("", result.Error);
            return result.Playlists.Single();
        }

        [Test]
        public void AnExportReadsBackComplete()
        {
            list.playlistName = "Say \"hi\"";
            list.entries = new[]
            {
                new AsoPlaylistEntry
                {
                    title = "One\n\u3042", url = new VRCUrl("https://example.com/1"), urlMobile = new VRCUrl("https://example.com/1m"), live = true, backend = AsoBackendChoice.AVPro,
                    variants = new[] { new AsoPlaylistVariant { url = new VRCUrl("https://example.com/1v"), platforms = AsoPlatforms.Android | AsoPlatforms.IOS, backend = AsoBackendChoice.Unity, maxResolution = 720, lowLatency = true } },
                    subtitles = new[]
                    {
                        new AsoPlaylistSubtitle { lang = "en", label = "English", source = AssetDatabase.LoadMainAssetAtPath(Srt) },
                        new AsoPlaylistSubtitle { lang = "ja", label = "", url = new VRCUrl("https://example.com/ja.srt") },
                    },
                },
                new AsoPlaylistEntry { url = new VRCUrl("https://example.com/2") },
            };
            string json = AsoPlaylistJson.Write(new[] { list });
            AsoImportedPlaylist read = One(AsoPlaylistJson.Read(json, "x.json", ""));
            Assert.AreEqual("Say \"hi\"", read.Name);
            Assert.IsEmpty(read.Notes);
            Assert.AreEqual(2, read.Entries.Count);
            AsoPlaylistEntry entry = read.Entries[0];
            Assert.AreEqual("One\n\u3042", entry.title);
            Assert.AreEqual("https://example.com/1", entry.url.Get());
            Assert.AreEqual("https://example.com/1m", entry.urlMobile.Get());
            Assert.IsTrue(entry.live);
            Assert.AreEqual(AsoBackendChoice.AVPro, entry.backend);
            AsoPlaylistVariant variant = entry.variants.Single();
            Assert.AreEqual("https://example.com/1v", variant.url.Get());
            Assert.AreEqual(AsoPlatforms.Android | AsoPlatforms.IOS, variant.platforms);
            Assert.AreEqual(AsoBackendChoice.Unity, variant.backend);
            Assert.AreEqual(720, variant.maxResolution);
            Assert.IsTrue(variant.lowLatency);
            Assert.AreEqual(2, entry.subtitles.Length);
            Assert.AreEqual("English", entry.subtitles[0].label);
            Assert.AreEqual(Srt, read.SubtitleFiles[entry.subtitles[0]]);
            Assert.AreEqual("https://example.com/ja.srt", entry.subtitles[1].url.Get());

            list.entries = read.Entries.ToArray();
            list.entries[0].subtitles[0].source = AssetDatabase.LoadMainAssetAtPath(Srt);
            Assert.AreEqual(json, AsoPlaylistJson.Write(new[] { list }));
        }

        [Test]
        public void AnExportKeepsAStreamThatTheCreatorDidNotMarkAsLive()
        {
            list.entries = new[] { new AsoPlaylistEntry { url = new VRCUrl("https://www.twitch.tv/someone") } };
            Assert.IsFalse(One(AsoPlaylistJson.Read(AsoPlaylistJson.Write(new[] { list }), "x.json", "")).Entries.Single().live);
        }

        [Test]
        public void EmptyAndMissingLinksAreWrittenAsEmptyText()
        {
            list.entries = new[] { new AsoPlaylistEntry { url = null, urlMobile = new VRCUrl(""), title = null, variants = null, subtitles = null } };
            StringAssert.Contains("\"title\": \"\", \"url\": \"\", \"urlMobile\": \"\"", AsoPlaylistJson.Write(new[] { list }));
            list.entries = null;
            StringAssert.Contains("\"name\": \"My list\", \"entries\": [ ]", AsoPlaylistJson.Write(new[] { list }));
        }

        [Test]
        public void TheSchemeOfTheSpecReads()
        {
            AsoImportedPlaylist read = One(AsoPlaylistJson.ReadFile(Fixtures + "asoyon.json"));
            Assert.AreEqual("Evening", read.Name);
            CollectionAssert.AreEqual(new[] { "https://example.com/play/one", "https://example.com/play/mobile-only" }, read.Entries.Select(entry => entry.url.Get()));
            Assert.AreEqual(720, read.Entries[0].variants.Single().maxResolution);
            Assert.AreEqual(AsoPlatforms.Android, read.Entries[0].variants.Single().platforms);
            // One row without a link, one missing subtitle file, one unknown backend and one unknown device.
            Assert.AreEqual(4, read.Notes.Count, string.Join("\n", read.Notes));
            Assert.AreEqual("", read.Entries[1].urlMobile.Get());
        }

        [TestCase("{", "not valid JSON, line 1")]
        [TestCase("{\"asoyon\": 2, \"playlists\": []}", "newer version")]
        [TestCase("{\"asoyon\": 1}", "no \"playlists\"")]
        [TestCase("{\"asoyon\": 1, \"playlists\": []}", "holds no playlist")]
        [TestCase("{\"name\": \"something else\"}", "not a playlist file")]
        [TestCase("[1, 2]", "not a playlist file")]
        [TestCase("3", "not a playlist file")]
        public void AFileThatCannotBeUsedSaysWhy(string json, string expected)
        {
            AsoImportResult result = AsoPlaylistJson.Read(json, "x.json", "");
            StringAssert.Contains(expected, result.Error);
            StringAssert.StartsWith("x.json", result.Error);
            Assert.IsEmpty(result.Playlists);
        }

        [Test]
        public void AMissingFileSaysWhy()
        {
            StringAssert.Contains("could not be opened", AsoPlaylistJson.ReadFile(folder + "/none.json").Error);
        }

        private int FilesFound(string file)
        {
            string json = "{\"asoyon\":1,\"playlists\":[{\"name\":\"\",\"entries\":[{\"url\":\"https://example.com/a\",\"subtitles\":[{\"lang\":\"en\",\"file\":" + AsoJson.Quote(file) + "}]}]}]}";
            return One(AsoPlaylistJson.Read(json, "x.json", folder)).SubtitleFiles.Count;
        }

        [Test]
        public void SubtitlesAreOnlyReadFromTheProjectAndNextToTheFile()
        {
            Directory.CreateDirectory(folder + "/inner");
            File.WriteAllText(folder + "/a.srt", "1");
            File.WriteAllText(folder + "/a.key", "1");
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(folder), Path.GetFileName(folder) + ".srt"), "1");
            try
            {
                Assert.AreEqual(1, FilesFound("a.srt"));
                Assert.AreEqual(1, FilesFound("Assets/Other/a.srt"), "a file that moved along with the playlist file");
                Assert.AreEqual(1, FilesFound(Srt));
                Assert.AreEqual(0, FilesFound(folder + "/a.srt"));
                Assert.AreEqual(0, FilesFound("../" + Path.GetFileName(folder) + ".srt"));
                Assert.AreEqual(0, FilesFound("inner/../a.srt"));
                Assert.AreEqual(0, FilesFound("a.key"));
                Assert.AreEqual(0, FilesFound("//server/share/a.srt"));
            }
            finally
            {
                File.Delete(folder + ".srt");
            }
        }
    }
}
