using System;
using System.IO;
using Asoyon.Core;
using Asoyon.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Asoyon.Tests
{
    public class AsoTitleDefGeneratorTests
    {
        private const string Good = "{\"definitions\":[{\"name\":\"A\",\"hosts\":[\"*.a.com\"],\"before\":\"<b>\",\"after\":\"</b>\",\"reviewed\":\"2026-12-24\",\"sample\":\"x<b>One &amp; two</b>\",\"expect\":\"One & two\"}]}";

        private static AsoTitles Baked(GameObject host)
        {
            AsoTitles titles = host.AddComponent<AsoTitles>();
            JsonUtility.FromJsonOverwrite(File.ReadAllText(AsoTitleDefGenerator.DataPath), titles);
            return titles;
        }

        private static int Definition(AsoTitles titles, string url)
        {
            string host = AsoHost.Host(url);
            for (int i = 0; i < titles.defHost.Length; i++)
            {
                if (AsoHost.Matches(host, titles.defHost[i])) return i;
            }
            return -1;
        }

        [Test]
        public void TheDataIsUpToDate()
        {
            string onDisk = File.ReadAllText(AsoTitleDefGenerator.DataPath).Replace("\r\n", "\n");
            Assert.AreEqual(AsoTitleDefGenerator.Build(), onDisk, "Run Tools > asoyon > Dev > Regenerate title definitions.");
        }

        [Test]
        public void TheDataFillsTheFieldsOfTheBehaviour()
        {
            GameObject host = new GameObject("Titles");
            AsoTitles titles = Baked(host);
            Assert.Greater(titles.defHost.Length, 8);
            Assert.AreEqual(titles.defHost.Length, titles.defBefore.Length);
            Assert.AreEqual(titles.defHost.Length, titles.defAfter.Length);
            Assert.AreEqual(titles.defHost.Length, titles.defMaxChars.Length);
            foreach (int cap in titles.defMaxChars) Assert.AreEqual(4000000, cap);
            UnityEngine.Object.DestroyImmediate(host);
        }

        [Test]
        public void AYouTubePageOfTheMeasuredSizeYieldsItsTitle()
        {
            GameObject host = new GameObject("Titles");
            AsoTitles titles = Baked(host);
            int def = Definition(titles, "https://www.youtube.com/watch?v=x");
            int mobile = Definition(titles, "https://m.youtube.com/watch?v=x");
            Assert.AreEqual(titles.defBefore[def] + titles.defAfter[def], titles.defBefore[mobile] + titles.defAfter[mobile]);
            string title = AsoTitleParse.Extract(AsoTitlePageFixture.Build(), titles.defBefore[def], titles.defAfter[def], titles.defMaxChars[def]);
            Assert.AreEqual(AsoTitlePageFixture.TitleWithoutSite, title);
            Assert.AreNotEqual(titles.defAfter[def], titles.defAfter[Definition(titles, "https://music.youtube.com/watch?v=x")]);
            Assert.AreEqual(-1, Definition(titles, "https://youtube.com.evil.example/watch"));
            UnityEngine.Object.DestroyImmediate(host);
        }

        // A string download has no size limit of ours: a file served from a subdomain of a site would be fetched whole.
        [TestCase("https://player.vimeo.com/progressive_redirect/playback/1/rendition/1080p/file.mp4", false)]
        [TestCase("https://feeds.soundcloud.com/stream/1-someone-episode.mp3", false)]
        [TestCase("https://cdndirector.dailymotion.com/cdn/manifest/video/x1.m3u8", false)]
        [TestCase("https://stream4.mixcloud.com/x.m4a", false)]
        [TestCase("https://usher.twitch.tv/api/channel/hls/someone.m3u8", false)]
        [TestCase("https://redirector.youtube.com/videoplayback?id=1", false)]
        [TestCase("https://nvcomment.nicovideo.jp/v1/threads", false)]
        [TestCase("https://youtube.com/watch?v=x", true)]
        [TestCase("https://vimeo.com/1", true)]
        [TestCase("https://www.twitch.tv/someone", true)]
        [TestCase("https://live.nicovideo.jp/watch/lv1", true)]
        [TestCase("https://on.soundcloud.com/x", true)]
        [TestCase("https://www.dailymotion.com/video/x1", true)]
        [TestCase("https://www.mixcloud.com/a/b/", true)]
        public void OnlyHostsThatServePagesHaveADefinition(string url, bool known)
        {
            GameObject host = new GameObject("Titles");
            Assert.AreEqual(known, Definition(Baked(host), url) >= 0);
            UnityEngine.Object.DestroyImmediate(host);
        }

        [Test]
        public void EveryHostBecomesARow()
        {
            string data = AsoTitleDefGenerator.Build(Good.Replace("[\"*.a.com\"]", "[\"*.a.com\",\"b.com\"]"));
            GameObject host = new GameObject("Titles");
            AsoTitles titles = host.AddComponent<AsoTitles>();
            JsonUtility.FromJsonOverwrite(data, titles);
            CollectionAssert.AreEqual(new[] { "*.a.com", "b.com" }, titles.defHost);
            CollectionAssert.AreEqual(new[] { "<b>", "<b>" }, titles.defBefore);
            CollectionAssert.AreEqual(new[] { AsoTitleDefGenerator.DefaultMaxChars, AsoTitleDefGenerator.DefaultMaxChars }, titles.defMaxChars);
            UnityEngine.Object.DestroyImmediate(host);
        }

        [TestCase("\"before\":\"<b>\"", "\"before\":\"\"", "empty marker")]
        [TestCase("*.a.com", "a", "invalid host")]
        [TestCase("*.a.com", "https://a.com", "invalid host")]
        [TestCase("\"*.a.com\"", "\"*.a.com\",\"www.a.com\"", "already covers")]
        [TestCase("\"*.a.com\"", "\"a.com\",\"a.com\"", "already covers")]
        [TestCase("\"*.a.com\"", "", "no host")]
        [TestCase("2026-12-24", "last week", "yyyy-mm-dd")]
        [TestCase("One & two", "One", "not 'One'")]
        [TestCase("\"reviewed\"", "\"maxChars\":0,\"reviewed\"", "size cap")]
        public void AWrongDefinitionIsRefused(string from, string to, string message)
        {
            FormatException e = Assert.Throws<FormatException>(() => AsoTitleDefGenerator.Build(Good.Replace(from, to)));
            StringAssert.Contains(message, e.Message);
        }
    }
}
