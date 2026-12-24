using System.Collections.Generic;
using Asoyon.Core;
using NUnit.Framework;
using UnityEngine;
using VRC.SDKBase;

namespace Asoyon.Tests
{
    public class AsoContentTests
    {
        private const int PC = AsoK.PLATFORM_PC;
        private const int ANDROID = AsoK.PLATFORM_ANDROID;
        private const int UNITY = AsoK.BACKEND_UNITY;
        private const int AVPRO = AsoK.BACKEND_AVPRO;

        private GameObject _host;
        private AsoContent _content;

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("Content");
            _content = _host.AddComponent<AsoContent>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_host);
        }

        private static VRCUrl[] Urls(params string[] texts)
        {
            VRCUrl[] urls = new VRCUrl[texts.Length];
            for (int i = 0; i < texts.Length; i++) urls[i] = texts[i] == null ? null : new VRCUrl(texts[i]);
            return urls;
        }

        // Two lists of two and three tracks with an empty list between them.
        private void Fill()
        {
            _content.listName = new[] { "Evening", "Empty", "Morning" };
            _content.listStart = new[] { 0, 2, 2, 5 };
            _content.trackMain = Urls("https://a/0", "https://a/1", "https://a/2", "https://a/3", "https://a/4");
            _content.trackAlt = Urls("", "https://m/1", null, "https://m/3", "");
            _content.trackTitle = new[] { "Zero", "One", null, "Three", "Four" };
            _content.trackFlags = new byte[] { 0, AsoK.EF_LIVE, 0, 0, 200 };
            _content.variantStart = new[] { 0, 0, 0, 0, 3, 3 };
            _content.variantUrl = Urls("https://v/android", "https://v/720", "https://v/unity");
            _content.variantRule = new[]
            {
                1 << ANDROID,
                5 << AsoRemap.VR_RES_SHIFT,
                (UNITY << AsoRemap.VR_BACKEND_SHIFT) | (1 << PC),
            };
            _content.subStart = new[] { 0, 0, 2, 2, 2, 3 };
            _content.subLang = new[] { "en", "ja", "de" };
            _content.subLabel = new[] { "English", "Japanese", null };
            _content.subAsset = new TextAsset[] { new TextAsset("cue"), null, null };
            _content.subUrl = Urls("", "https://s/ja.srt", null);
        }

        [Test]
        public void EveryListIndexesItsOwnTracks()
        {
            Fill();
            Assert.AreEqual(3, _content.ListCount);
            Assert.AreEqual("Morning", _content.ListName(2));
            Assert.AreEqual(2, _content.TrackCount(0));
            Assert.AreEqual(0, _content.TrackCount(1));
            Assert.AreEqual(3, _content.TrackCount(2));
            Assert.AreEqual("https://a/3", _content.TrackMain(2, 1).Get());
            Assert.AreEqual("https://m/3", _content.TrackAlt(2, 1).Get());
            Assert.AreEqual("Three", _content.TrackTitle(2, 1));
            Assert.AreEqual("", _content.TrackTitle(2, 0));
            Assert.AreEqual(AsoK.EF_LIVE, _content.TrackFlags(0, 1));
            Assert.AreEqual(200, _content.TrackFlags(2, 2));
            Assert.AreEqual("", _content.TrackAlt(2, 0).Get());
        }

        [TestCase(-1, 0)]
        [TestCase(3, 0)]
        [TestCase(0, -1)]
        [TestCase(0, 2)]
        [TestCase(1, 0)]
        [TestCase(2, 3)]
        public void ATrackThatIsNotThereReadsEmpty(int list, int track)
        {
            Fill();
            Assert.AreEqual("", _content.TrackTitle(list, track));
            Assert.AreEqual(0, _content.TrackFlags(list, track));
            Assert.AreEqual("", _content.TrackMain(list, track).Get());
            Assert.AreEqual("", _content.TrackAlt(list, track).Get());
            Assert.AreEqual(0, _content.TrackVariantCount(list, track));
            Assert.AreEqual("", _content.PickVariant(list, track, PC, AVPRO, 0, false).Get());
            Assert.AreEqual(0, _content.SubtitleTrackCount(list, track));
            Assert.AreEqual("", _content.SubtitleLang(list, track, 0));
        }

        [Test]
        public void AWorldWithoutPlaylistsReadsEmpty()
        {
            Assert.AreEqual(0, _content.ListCount);
            Assert.AreEqual("", _content.ListName(0));
            Assert.AreEqual(0, _content.TrackCount(0));
            _content.listStart = new[] { 0, 4 };
            Assert.AreEqual(1, _content.ListCount);
            Assert.AreEqual("", _content.ListName(0));
            Assert.AreEqual(0, _content.TrackCount(0));
            _content.trackMain = Urls("https://a/0", "https://a/1");
            Assert.AreEqual(2, _content.TrackCount(0), "a range is cut to the tracks that exist");
            Assert.AreEqual("", _content.TrackAlt(0, 1).Get());
        }

        [TestCase(PC, AVPRO, 0, "https://v/720")]
        [TestCase(PC, UNITY, 0, "https://v/unity")]
        [TestCase(ANDROID, AVPRO, 480, "https://v/android")]
        [TestCase(PC, AVPRO, 480, "https://a/3")]
        public void TheMostSpecificVariantWinsElseThePair(int platform, int backend, int maxResolution, string expected)
        {
            Fill();
            Assert.AreEqual(3, _content.TrackVariantCount(2, 1));
            Assert.AreEqual(expected, _content.PickVariant(2, 1, platform, backend, maxResolution, false).Get());
        }

        [TestCase(PC, "https://a/1")]
        [TestCase(ANDROID, "https://m/1")]
        [TestCase(AsoK.PLATFORM_IOS, "https://m/1")]
        public void ATrackWithoutVariantsPicksFromThePair(int platform, string expected)
        {
            Fill();
            Assert.AreEqual(expected, _content.PickVariant(0, 1, platform, AVPRO, 0, false).Get());
            Assert.AreEqual("https://a/0", _content.PickVariant(0, 0, platform, AVPRO, 0, false).Get(), "no alternate");
        }

        [Test]
        public void AVariantWithoutAUrlFallsBackToThePair()
        {
            Fill();
            _content.variantUrl = Urls("", "", "");
            Assert.AreEqual("https://m/3", _content.PickVariant(2, 1, ANDROID, AVPRO, 0, false).Get());
        }

        [Test]
        public void SubtitlesBelongToTheirTrack()
        {
            Fill();
            Assert.AreEqual(2, _content.SubtitleTrackCount(0, 1));
            Assert.AreEqual("en", _content.SubtitleLang(0, 1, 0));
            Assert.AreEqual("cue", _content.SubtitleAsset(0, 1, 0).text);
            Assert.IsNull(_content.SubtitleAsset(0, 1, 1));
            Assert.AreEqual("Japanese", _content.SubtitleLabel(0, 1, 1));
            Assert.AreEqual("https://s/ja.srt", _content.SubtitleUrl(0, 1, 1).Get());
            Assert.AreEqual("", _content.SubtitleLang(0, 1, 2));
            Assert.AreEqual("de", _content.SubtitleLang(2, 2, 0));
            Assert.AreEqual("", _content.SubtitleLabel(2, 2, 0));
            Assert.AreEqual("", _content.SubtitleUrl(2, 2, 0).Get());
            Assert.AreEqual(0, _content.SubtitleTrackCount(2, 1));
        }

        [TestCase(1)]
        [TestCase(5)]
        [TestCase(100)]
        [TestCase(1000)]
        public void AShuffledListPlaysEveryTrackOnce(int count)
        {
            string[] texts = new string[count];
            for (int i = 0; i < count; i++) texts[i] = "https://a/" + i;
            _content.listStart = new[] { 0, count };
            _content.trackMain = Urls(texts);
            for (int seed = -3; seed < 60; seed += 7)
            {
                HashSet<string> played = new HashSet<string>();
                int track = AsoShuffle.First(_content.TrackCount(0), seed);
                while (track >= 0)
                {
                    Assert.IsTrue(played.Add(_content.TrackMain(0, track).Get()), "track " + track + " twice with seed " + seed);
                    track = AsoShuffle.Next(_content.TrackCount(0), track, true, seed, false);
                }
                Assert.AreEqual(count, played.Count);
                Assert.IsFalse(played.Contains(""));
            }
        }
    }
}
