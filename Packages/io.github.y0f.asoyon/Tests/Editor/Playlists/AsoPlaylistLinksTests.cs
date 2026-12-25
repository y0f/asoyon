using System.Collections.Generic;
using System.Linq;
using Asoyon.Editor;
using NUnit.Framework;

namespace Asoyon.Tests
{
    public class AsoPlaylistLinksTests
    {
        private static AsoPlaylistEntry One(string line)
        {
            List<string> ignored = new List<string>();
            AsoImportedPlaylist list = AsoPlaylistLinks.Parse(line, ignored);
            Assert.IsEmpty(ignored);
            Assert.AreEqual(1, list.Entries.Count, line);
            return list.Entries[0];
        }

        [TestCase("https://example.com/a.mp4", "", "https://example.com/a.mp4")]
        [TestCase("  https://example.com/a.mp4  ", "", "https://example.com/a.mp4")]
        [TestCase("Night ferry https://example.com/a.mp4", "Night ferry", "https://example.com/a.mp4")]
        [TestCase("Night ferry - https://example.com/a.mp4", "Night ferry", "https://example.com/a.mp4")]
        [TestCase("Night ferry | https://example.com/a.mp4", "Night ferry", "https://example.com/a.mp4")]
        [TestCase("https://example.com/a.mp4 Night ferry", "Night ferry", "https://example.com/a.mp4")]
        [TestCase("3. Night ferry: https://example.com/a.mp4", "Night ferry", "https://example.com/a.mp4")]
        [TestCase("3) https://example.com/a.mp4 Night ferry", "Night ferry", "https://example.com/a.mp4")]
        [TestCase("7 rings https://example.com/a.mp4", "7 rings", "https://example.com/a.mp4")]
        [TestCase("Night ferry\thttps://example.com/a.mp4", "Night ferry", "https://example.com/a.mp4")]
        [TestCase("[Night ferry](https://example.com/a.mp4)", "Night ferry", "https://example.com/a.mp4")]
        [TestCase("<https://example.com/a.mp4>", "", "https://example.com/a.mp4")]
        [TestCase("\"Night ferry\", \"https://example.com/a.mp4\"", "Night ferry", "https://example.com/a.mp4")]
        [TestCase("夜のフェリー https://example.com/a.mp4", "夜のフェリー", "https://example.com/a.mp4")]
        [TestCase("youtu.be/dQw4w9WgXcQ", "", "https://youtu.be/dQw4w9WgXcQ")]
        [TestCase("www.youtube.com/watch?v=dQw4w9WgXcQ&t=5", "", "https://www.youtube.com/watch?v=dQw4w9WgXcQ&t=5")]
        [TestCase("https://example.com/Ferry_(2020)", "", "https://example.com/Ferry_(2020)")]
        [TestCase("(https://example.com/a.mp4)", "", "https://example.com/a.mp4")]
        [TestCase("[Night ferry](https://example.com/Ferry_(2020))", "Night ferry", "https://example.com/Ferry_(2020)")]
        [TestCase("Night ferry (https://example.com/a.mp4)", "Night ferry", "https://example.com/a.mp4")]
        [TestCase("https://example.com/watch,1.mp4,", "", "https://example.com/watch,1.mp4")]
        public void ALineGivesATitleAndALink(string line, string title, string url)
        {
            AsoPlaylistEntry entry = One(line);
            Assert.AreEqual(title, entry.title);
            Assert.AreEqual(url, entry.url.Get());
            Assert.AreEqual("", entry.urlMobile.Get());
            Assert.IsFalse(entry.live);
        }

        [Test]
        public void ASecondLinkIsTheMobileOne()
        {
            AsoPlaylistEntry entry = One("Song\thttps://example.com/a.mp4\thttps://example.com/a-quest.mp4");
            Assert.AreEqual("Song", entry.title);
            Assert.AreEqual("https://example.com/a.mp4", entry.url.Get());
            Assert.AreEqual("https://example.com/a-quest.mp4", entry.urlMobile.Get());
        }

        [Test]
        public void ACommaBeforeAnotherLinkIsNoPartOfTheLink()
        {
            AsoPlaylistEntry entry = One("https://example.com/a.mp4,https://example.com/a-quest.mp4");
            Assert.AreEqual("https://example.com/a.mp4", entry.url.Get());
            Assert.AreEqual("https://example.com/a-quest.mp4", entry.urlMobile.Get());
        }

        [Test]
        public void ThreeLinksOnALineAreThreeVideos()
        {
            AsoImportedPlaylist list = AsoPlaylistLinks.Parse("https://a.example/1 https://a.example/2 https://a.example/3", new List<string>());
            CollectionAssert.AreEqual(new[] { "https://a.example/1", "https://a.example/2", "https://a.example/3" }, list.Entries.Select(entry => entry.url.Get()));
        }

        [TestCase("rtspt://example.com/live")]
        [TestCase("rtmp://example.com/live")]
        [TestCase("https://www.twitch.tv/someone")]
        [TestCase("https://stream.vrcdn.live/live/someone.live.ts")]
        public void AStreamAddressIsLive(string line)
        {
            Assert.IsTrue(One(line).live);
        }

        [TestCase("https://www.twitch.tv/videos/123")]
        [TestCase("https://clips.twitch.tv/Name")]
        public void ARecordingIsNotLive(string line)
        {
            Assert.IsFalse(One(line).live);
        }

        [Test]
        public void LinesWithoutALinkAreReportedAndBlankOnesAreNot()
        {
            List<string> ignored = new List<string>();
            AsoImportedPlaylist list = AsoPlaylistLinks.Parse("My songs\r\n\r\nhttps://example.com/a.mp4\r\nmail me@www.example.com\r\n", ignored);
            Assert.AreEqual(1, list.Entries.Count);
            CollectionAssert.AreEqual(new[] { "My songs", "mail me@www.example.com" }, ignored);
            Assert.AreEqual(0, AsoPlaylistLinks.Parse(null, ignored).Entries.Count);
        }

        [Test]
        public void ALinkToAWholePlaylistIsNamedAndNotAdded()
        {
            AsoImportedPlaylist list = AsoPlaylistLinks.Parse("https://www.youtube.com/playlist?list=PLplay000000\nhttps://www.youtube.com/watch?v=dQw4w9WgXcQ&list=PLplay000000", new List<string>());
            Assert.AreEqual(1, list.Entries.Count);
            StringAssert.Contains("whole YouTube playlist", list.Notes.Single());
        }

        [TestCase("https://www.youtube.com/watch?v=dQw4w9WgXcQ", "https://youtu.be/dQw4w9WgXcQ?si=abc", true)]
        [TestCase("https://www.youtube.com/watch?v=dQw4w9WgXcQ", "https://m.youtube.com/watch?list=x&v=dQw4w9WgXcQ", true)]
        [TestCase("https://www.youtube.com/watch?v=dQw4w9WgXcQ", "https://www.youtube.com/shorts/dQw4w9WgXcQ", true)]
        [TestCase("https://www.youtube.com/watch?v=dQw4w9WgXcQ", "https://www.youtube.com/watch?v=dQw4w9WgXcQ&t=90", false)]
        [TestCase("https://youtu.be/dQw4w9WgXcQ?t=90", "https://www.youtube.com/watch?v=dQw4w9WgXcQ&t=1m30s", true)]
        [TestCase("https://www.youtube.com/watch?v=dQw4w9WgXcQ", "https://www.youtube.com/watch?v=dQw4w9WgXcq", false)]
        [TestCase("https://Example.com/a.mp4", "https://example.com/a.mp4 ", true)]
        [TestCase("https://example.com/A.mp4", "https://example.com/a.mp4", false)]
        [TestCase("https://example.com/a.mp4?x=1", "https://example.com/a.mp4?x=2", false)]
        [TestCase("https://example.com", "https://example.com/", true)]
        [TestCase("not a link", "not a link", true)]
        public void TheSameVideoHasTheSameKey(string a, string b, bool same)
        {
            Assert.AreEqual(same, AsoPlaylistLinks.Key(a) == AsoPlaylistLinks.Key(b), AsoPlaylistLinks.Key(a) + " / " + AsoPlaylistLinks.Key(b));
        }

        [TestCase("https://www.youtube.com/playlist?list=PLplay000000", "PLplay000000")]
        [TestCase("https://www.youtube.com/watch?v=dQw4w9WgXcQ&list=PLplay000000&index=2", "PLplay000000")]
        [TestCase(" PLplay000000 ", "PLplay000000")]
        [TestCase("dQw4w9WgXcQ", "")]
        [TestCase("https://www.youtube.com/watch?v=dQw4w9WgXcQ", "")]
        [TestCase("https://example.com/playlist?list=PLplay000000", "")]
        [TestCase("https://www.youtube.com/playlist?list=PLplay\" --exec calc", "")]
        [TestCase("", "")]
        [TestCase(null, "")]
        public void TheIdOfAPlaylist(string text, string id)
        {
            Assert.AreEqual(id, AsoPlaylistLinks.YouTubeList(text));
        }
    }
}
