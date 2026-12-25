using Asoyon.Core;
using NUnit.Framework;

namespace Asoyon.Tests
{
    public class AsoUrlTests
    {
        const int Auto = AsoK.BACKEND_AUTO;
        const int Unity = AsoK.BACKEND_UNITY;
        const int AVPro = AsoK.BACKEND_AVPRO;
        const int PC = AsoK.PLATFORM_PC;
        const int Android = AsoK.PLATFORM_ANDROID;
        const int IOS = AsoK.PLATFORM_IOS;
        const int HintUnity = AsoK.BACKEND_UNITY << AsoK.EF_BACKEND_SHIFT;
        const int HintAVPro = AsoK.BACKEND_AVPRO << AsoK.EF_BACKEND_SHIFT;

        static readonly string[] LiveSchemes = { "rtsp", "rtmp", "rtspt", "rtspu", "rtmps", "rtsps" };

        [TestCase("https://a.com", "https")]
        [TestCase("http://a.com/x", "http")]
        [TestCase("HTTPS://A.COM", "https")]
        [TestCase("RtSp://cam", "rtsp")]
        [TestCase("  https://a.com", "https")]
        [TestCase("\thttps://a.com", "https")]
        [TestCase("svn+ssh://a", "svn+ssh")]
        [TestCase("a1.b-c://x", "a1.b-c")]
        [TestCase("https://a.com/?u=ftp://b", "https")]
        [TestCase("https://", "https")]
        [TestCase(null, "")]
        [TestCase("", "")]
        [TestCase("   ", "")]
        [TestCase("://a.com", "")]
        [TestCase("  ://a.com", "")]
        [TestCase("a.com/path", "")]
        [TestCase("http:/a.com", "")]
        [TestCase("http:a.com", "")]
        [TestCase("ht tp://a.com", "")]
        [TestCase("http ://a.com", "")]
        [TestCase("1http://a.com", "")]
        [TestCase("+http://a.com", "")]
        [TestCase("ht_tp://a.com", "")]
        [TestCase("javascript:alert(1)//://", "")]
        [TestCase("a.com/?u=http://b", "")]
        [TestCase("h\u0131ttp://a.com", "")]
        public void Scheme(string text, string expected)
        {
            Assert.AreEqual(expected, AsoUrl.Scheme(text));
        }

        [Test]
        public void SchemeLowerCasingIgnoresTheCulture()
        {
            System.Globalization.CultureInfo before = System.Globalization.CultureInfo.CurrentCulture;
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("tr-TR");
            try
            {
                Assert.AreEqual("file", AsoUrl.Scheme("FILE://x"));
                Assert.IsTrue(AsoUrl.PathEndsWith("https://a.com/CLIP.M4V", ".m4v"));
                Assert.AreEqual("iii.com", AsoHost.Host("https://III.COM/"));
                Assert.IsTrue(AsoHost.Matches("iii.com", "*.III.com"));
            }
            finally
            {
                System.Globalization.CultureInfo.CurrentCulture = before;
            }
        }

        [Test]
        public void LiveIsKnownFromTheSchemeBeforeAnyLoad()
        {
            foreach (string scheme in LiveSchemes)
            {
                Assert.IsTrue(AsoUrl.IsLiveScheme(scheme + "://host/stream"), scheme);
                Assert.IsTrue(AsoUrl.IsLiveScheme(scheme.ToUpperInvariant() + "://host/stream"), scheme);
                Assert.AreEqual(AVPro, AsoUrl.PickBackend(scheme + "://host/stream", 0, Unity, Unity, Unity, true, false), scheme);
            }
        }

        [TestCase("https://a.com/live.m3u8")]
        [TestCase("http://a.com/rtsp://x")]
        [TestCase("https://rtsp.example.com/")]
        [TestCase("rtp://a")]
        [TestCase("rtspx://a")]
        [TestCase("rtm://a")]
        [TestCase("mms://a")]
        [TestCase("rtsp:/a")]
        [TestCase("rtsp")]
        [TestCase("")]
        [TestCase(null)]
        public void OtherSchemesAreNotLive(string text)
        {
            Assert.IsFalse(AsoUrl.IsLiveScheme(text));
        }

        [TestCase("https://www.twitch.tv/someone", true)]
        [TestCase("https://twitch.tv/Someone/", true)]
        [TestCase("https://m.twitch.tv/someone?tt_content=x", true)]
        [TestCase("https://stream.vrcdn.live/live/someone.live.ts", true)]
        [TestCase("HTTPS://STREAM.VRCDN.LIVE/live/someone", true)]
        [TestCase("https://www.twitch.tv/videos/123", false)]
        [TestCase("https://www.twitch.tv/someone/clip/Name", false)]
        [TestCase("https://www.twitch.tv/someone/videos", false)]
        [TestCase("https://clips.twitch.tv/Name", false)]
        [TestCase("https://www.twitch.tv", false)]
        [TestCase("https://www.twitch.tv/", false)]
        [TestCase("https://www.twitch.tv/?x=/someone", false)]
        [TestCase("https://nottwitch.tv/someone", false)]
        [TestCase("https://a.com/twitch.tv/someone", false)]
        [TestCase("https://www.youtube.com/live/abc", false)]
        [TestCase("https://vrcdn.live/", false)]
        [TestCase("twitch.tv/someone", false)]
        [TestCase("", false)]
        [TestCase(null, false)]
        public void AKnownStreamIsLiveAndARecordingIsNot(string text, bool expected)
        {
            Assert.AreEqual(expected, AsoUrl.IsKnownLive(text));
        }

        [TestCase("https://a.com/v.mp4", ".mp4", true)]
        [TestCase("https://a.com/v.MP4", ".mp4", true)]
        [TestCase("https://a.com/v.mp4", ".MP4", true)]
        [TestCase("https://a.com/dir/v.mp4?x=1", ".mp4", true)]
        [TestCase("https://a.com/v.mp4#t=3", ".mp4", true)]
        [TestCase("https://a.com/v.mp4?a#b", ".mp4", true)]
        [TestCase("https://a.com/v.mp4#a?b", ".mp4", true)]
        [TestCase("https://a.com/v.mp4 ", ".mp4", true)]
        [TestCase("https://a.com:8080/live.m3u8", ".m3u8", true)]
        [TestCase("https://u:p@a.com/x.mpd", ".mpd", true)]
        [TestCase("/local/v.mp4", ".mp4", true)]
        [TestCase("v.mp4", ".mp4", true)]
        [TestCase("v.mp4?u=http://b", ".mp4", true)]
        [TestCase("/v.mp4#u=http://b/c", ".mp4", true)]
        [TestCase("https://a.com/.mp4", ".mp4", true)]
        [TestCase("https://a.com/v?f=.mp4", ".mp4", false)]
        [TestCase("https://a.com/v#.mp4", ".mp4", false)]
        [TestCase("https://a.mp4", ".mp4", false)]
        [TestCase("https://a.mp4?x", ".mp4", false)]
        [TestCase("https://a.com", ".com", false)]
        [TestCase("https://a.com/x.m3u8/seg.ts", ".m3u8", false)]
        [TestCase("https://a.com/v.mp4x", ".mp4", false)]
        [TestCase("https://a.com/vmp4", ".mp4", false)]
        [TestCase("https://a.com/mp4", ".mp4", false)]
        [TestCase("https://a.com/?u=http://b/c.mp4", ".mp4", false)]
        [TestCase("https://a.com/v.mp4", "", false)]
        [TestCase("https://a.com/v.mp4", null, false)]
        [TestCase(null, ".mp4", false)]
        [TestCase("", ".mp4", false)]
        public void PathEndsWith(string text, string extension, bool expected)
        {
            Assert.AreEqual(expected, AsoUrl.PathEndsWith(text, extension));
        }

        [TestCase("https://youtu.be/x?t=90", 90.0)]
        [TestCase("https://youtu.be/x?t=90.5", 90.5)]
        [TestCase("https://youtu.be/x?t=0", 0.0)]
        [TestCase("https://youtu.be/x?t=90s", 90.0)]
        [TestCase("https://www.twitch.tv/videos/1?t=1h2m3s", 3723.0)]
        [TestCase("https://www.youtube.com/watch?v=abc&start=30", 30.0)]
        [TestCase("https://www.youtube.com/watch?v=abc&t=1m30s&list=x", 90.0)]
        [TestCase("https://a.com/v.mp4#t=45", 45.0)]
        [TestCase("https://a.com/v.mp4#x=1&start=7", 7.0)]
        [TestCase("https://a.com/v?t=10#t=20", 10.0)]
        [TestCase("https://a.com/v?x=1#t=20", 20.0)]
        [TestCase("https://a.com/v?t=abc#t=20", 20.0)]
        [TestCase("https://a.com/v?t=abc&start=5", 5.0)]
        [TestCase("https://a.com/v?t=5&t=9", 5.0)]
        [TestCase("https://a.com/v?start=8&t=9", 8.0)]
        [TestCase("https://a.com/v?&&t=7&", 7.0)]
        [TestCase("https://a.com/v?start=1:30", 90.0)]
        [TestCase("?t=12", 12.0)]
        [TestCase("https://a.com/v", -1.0)]
        [TestCase("https://a.com/v?", -1.0)]
        [TestCase("https://a.com/v#", -1.0)]
        [TestCase("https://a.com/v?t", -1.0)]
        [TestCase("https://a.com/v?t=", -1.0)]
        [TestCase("https://a.com/v?t=abc", -1.0)]
        [TestCase("https://a.com/v?t=-5", -1.0)]
        [TestCase("https://a.com/v?t=90,5", -1.0)]
        [TestCase("https://a.com/v?t=%39%30", -1.0)]
        [TestCase("https://a.com/v?T=5", -1.0)]
        [TestCase("https://a.com/v?at=5", -1.0)]
        [TestCase("https://a.com/v?ts=5", -1.0)]
        [TestCase("https://a.com/v?restart=5", -1.0)]
        [TestCase("https://a.com/v?list=t=5", -1.0)]
        [TestCase("https://a.com/v?=5", -1.0)]
        [TestCase("https://a.com/t=5", -1.0)]
        [TestCase("https://a.com/v#frag?t=5", -1.0)]
        [TestCase("https://a.com/v?t=99999999999", -1.0)]
        [TestCase("", -1.0)]
        [TestCase(null, -1.0)]
        public void StartSeconds(string text, double expected)
        {
            Assert.AreEqual(expected, AsoUrl.StartSeconds(text));
        }

        [TestCase("rtsp://cam/stream", AsoK.EF_LIVE | HintAVPro, AVPro, AVPro, AVPro, false, true, Unity, TestName = "PickBackend rule 1: the editor always gets Unity")]
        [TestCase("https://a.com/live.m3u8", 0, Auto, Auto, Auto, false, true, Unity, TestName = "PickBackend rule 1 beats the stream extension")]
        [TestCase("rtmp://a/live", HintUnity, Unity, Unity, Unity, true, false, AVPro, TestName = "PickBackend rule 2: a live scheme beats override, hints and default")]
        [TestCase("https://a.com/v.mp4", AsoK.EF_LIVE, Unity, Unity, Unity, true, false, AVPro, TestName = "PickBackend rule 3: the live flag beats override, hint and default")]
        [TestCase("https://a.com/v.mp4", AsoK.EF_LIVE | HintUnity, Auto, Auto, Unity, true, false, AVPro, TestName = "PickBackend rule 3: the live flag beats the entry's own hint")]
        [TestCase("https://a.com/live.m3u8", HintUnity, Unity, Unity, Unity, true, false, AVPro, TestName = "PickBackend rule 3: .m3u8")]
        [TestCase("https://a.com/LIVE.M3U8?token=1", 0, Auto, Unity, Unity, true, false, AVPro, TestName = "PickBackend rule 3: .m3u8 with a query, any case")]
        [TestCase("https://a.com/manifest.mpd#x", 0, Auto, Unity, Unity, true, false, AVPro, TestName = "PickBackend rule 3: .mpd")]
        [TestCase("https://a.com/v?file=x.m3u8", 0, Auto, Auto, Unity, false, false, Unity, TestName = "PickBackend rule 3 reads the path, not the query")]
        [TestCase("https://a.com/v", HintAVPro, AVPro, Unity, AVPro, false, false, Unity, TestName = "PickBackend rule 4: the viewer override beats both hints")]
        [TestCase("http://a.com/v.mp4", HintUnity, Unity, AVPro, Unity, true, false, AVPro, TestName = "PickBackend rule 4: the override beats preferUnityForFiles")]
        [TestCase("a.com/v", HintAVPro, Auto, Unity, AVPro, false, false, AVPro, TestName = "PickBackend rule 4: no override without a web scheme")]
        [TestCase("ftp://a.com/v", 0, Auto, Unity, AVPro, false, false, AVPro, TestName = "PickBackend rule 4: no override for a scheme the backend cannot play")]
        [TestCase("https://a.com/v", HintUnity, AVPro, AsoK.BACKEND_SIM, AVPro, false, false, Unity, TestName = "PickBackend rule 4: an override that is no backend is ignored")]
        [TestCase("https://a.com/v", HintUnity, AVPro, Auto, AVPro, false, false, Unity, TestName = "PickBackend rule 5: the entry hint beats the synced hint")]
        [TestCase("https://a.com/v", HintAVPro, Unity, Auto, Unity, false, false, AVPro, TestName = "PickBackend rule 5: the entry hint AVPro")]
        [TestCase("https://a.com/v", 0, Unity, Auto, AVPro, false, false, Unity, TestName = "PickBackend rule 5: the synced hint when the entry has none")]
        [TestCase("https://a.com/v.mp4", AsoK.EF_PLAYLIST | AsoK.EF_BAKED_SUBS | AsoK.EF_FAILED, AVPro, Auto, Unity, true, false, AVPro, TestName = "PickBackend rule 5: the synced hint beats preferUnityForFiles; other entry bits are no hint")]
        [TestCase("https://a.com/v", 6, AVPro, Auto, Unity, false, false, AVPro, TestName = "PickBackend rule 5: entry hint value 3 is no hint")]
        [TestCase("https://a.com/v", 0, 3, Auto, Unity, false, false, Unity, TestName = "PickBackend rule 5: synced hint value 3 is no hint")]
        [TestCase("https://a.com/v.mp4", 0, Auto, Auto, AVPro, true, false, Unity, TestName = "PickBackend rule 6: .mp4")]
        [TestCase("https://a.com/v.WEBM?x", 0, Auto, Auto, AVPro, true, false, Unity, TestName = "PickBackend rule 6: .webm")]
        [TestCase("https://a.com/v.mov", 0, Auto, Auto, Auto, true, false, Unity, TestName = "PickBackend rule 6: .mov")]
        [TestCase("https://a.com/v.m4v", 0, Auto, Auto, AVPro, true, false, Unity, TestName = "PickBackend rule 6: .m4v")]
        [TestCase("https://a.com/v.ogv#t=1", 0, Auto, Auto, AVPro, true, false, Unity, TestName = "PickBackend rule 6: .ogv")]
        [TestCase("https://a.com/v.mp4", 0, Auto, Auto, AVPro, false, false, AVPro, TestName = "PickBackend rule 6 is off without preferUnityForFiles")]
        [TestCase("https://a.com/v.mkv", 0, Auto, Auto, AVPro, true, false, AVPro, TestName = "PickBackend rule 6: other extensions fall through")]
        [TestCase("https://www.youtube.com/watch?v=x.mp4", 0, Auto, Auto, Auto, true, false, AVPro, TestName = "PickBackend rule 6 reads the path, not the query")]
        [TestCase("https://a.com/v", 0, Auto, Auto, Unity, false, false, Unity, TestName = "PickBackend rule 7: default Unity")]
        [TestCase("https://a.com/v", 0, Auto, Auto, AVPro, false, false, AVPro, TestName = "PickBackend rule 7: default AVPro")]
        [TestCase("https://a.com/v", 0, Auto, Auto, Auto, false, false, AVPro, TestName = "PickBackend rule 7: Auto means AVPro")]
        [TestCase("https://a.com/v", 0, Auto, Auto, AsoK.BACKEND_SIM, false, false, AVPro, TestName = "PickBackend rule 7: a default that is no backend means AVPro")]
        [TestCase("", 0, Auto, Auto, Auto, true, false, AVPro, TestName = "PickBackend: empty text")]
        [TestCase(null, 0, Auto, Auto, Unity, true, false, Unity, TestName = "PickBackend: null text")]
        public void PickBackend(string text, int entryFlags, int syncedHint, int viewerOverride, int defaultBackend, bool preferUnityForFiles, bool inEditor, int expected)
        {
            Assert.AreEqual(expected, AsoUrl.PickBackend(text, entryFlags, syncedHint, viewerOverride, defaultBackend, preferUnityForFiles, inEditor));
        }

        [TestCase("http://a.com/v.mp4", PC, true, false, false, AsoK.FAIL_NONE)]
        [TestCase("http://a.com/v.mp4", Android, true, false, false, AsoK.FAIL_INSECURE)]
        [TestCase("http://a.com/v.mp4", IOS, true, false, false, AsoK.FAIL_INSECURE)]
        [TestCase("HTTP://a.com/v.mp4", Android, true, false, false, AsoK.FAIL_INSECURE)]
        [TestCase(" http://a.com/v.mp4", Android, true, false, false, AsoK.FAIL_INSECURE)]
        [TestCase("http://a.com/v.mp4", Android, true, false, true, AsoK.FAIL_INSECURE)]
        [TestCase("http://a.com/v.mp4", Android, false, true, false, AsoK.FAIL_INSECURE)]
        [TestCase("https://a.com/v.mp4", Android, true, false, false, AsoK.FAIL_NONE)]
        [TestCase("https://a.com/?u=http://b", IOS, true, false, false, AsoK.FAIL_NONE)]
        [TestCase("rtsp://a/s", Android, true, false, false, AsoK.FAIL_NONE)]
        [TestCase("httpx://a/s", Android, true, false, false, AsoK.FAIL_NONE)]
        [TestCase("http://a.com/v.mp4", 7, true, false, false, AsoK.FAIL_NONE)]
        [TestCase("https://a.com/v", PC, false, false, false, AsoK.FAIL_UNSUPPORTED)]
        [TestCase("https://a.com/v", PC, false, true, false, AsoK.FAIL_UNSUPPORTED)]
        [TestCase("https://a.com/v", Android, false, false, true, AsoK.FAIL_UNSUPPORTED)]
        [TestCase("ftp://a.com/v", PC, false, false, true, AsoK.FAIL_UNSUPPORTED)]
        [TestCase("", PC, false, false, false, AsoK.FAIL_UNSUPPORTED)]
        [TestCase(null, Android, false, false, false, AsoK.FAIL_UNSUPPORTED)]
        [TestCase("https://a.com/v", PC, true, true, false, AsoK.FAIL_KNOWN_DEAD)]
        [TestCase("https://a.com/v", Android, true, true, false, AsoK.FAIL_KNOWN_DEAD)]
        [TestCase("https://a.com/v", PC, true, true, true, AsoK.FAIL_NONE)]
        [TestCase("https://a.com/v", IOS, true, true, true, AsoK.FAIL_NONE)]
        [TestCase("https://a.com/v", PC, true, false, true, AsoK.FAIL_NONE)]
        [TestCase("https://a.com/v", PC, true, false, false, AsoK.FAIL_NONE)]
        public void LocalBlock(string text, int platform, bool anyBackendCanPlay, bool knownDead, bool viewerInitiated, int expected)
        {
            Assert.AreEqual(expected, AsoUrl.LocalBlock(text, platform, anyBackendCanPlay, knownDead, viewerInitiated));
        }

        [TestCase("", unchecked((int)0x811C9DC5))]
        [TestCase("a", unchecked((int)0xE40C292C))]
        [TestCase("foobar", unchecked((int)0xBF9CF968))]
        [TestCase(null, unchecked((int)0x811C9DC5))]
        public void HashIsFnv1a(string text, int expected)
        {
            Assert.AreEqual(expected, AsoUrl.Hash(text));
        }

        [Test]
        public void HashCoversEveryCharacter()
        {
            string url = "https://example.com/\u52D5\u753B.mp4?t=1";
            char[] chars = url.ToCharArray();
            Assert.AreEqual(AsoNum.Fnv1a(chars, chars.Length), AsoUrl.Hash(url));
            Assert.AreNotEqual(AsoUrl.Hash("https://example.com/\u52D5.mp4"), AsoUrl.Hash("https://example.com/\u753B.mp4"));
            Assert.AreNotEqual(AsoUrl.Hash(url), AsoUrl.Hash(url + " "));
        }

        [Test]
        public void DifferentUrlTextsHashDifferently()
        {
            string[] urls =
            {
                "https://a.com/1.mp4", "https://a.com/2.mp4", "https://a.com/1.mp4?", "https://a.com/1.MP4", "http://a.com/1.mp4",
                "https://a.com/1.mp4#t=1", "https://b.com/1.mp4", "https://a.com//1.mp4", "", " ",
            };
            for (int i = 0; i < urls.Length; i++)
            {
                for (int k = i + 1; k < urls.Length; k++)
                {
                    Assert.AreNotEqual(AsoUrl.Hash(urls[i]), AsoUrl.Hash(urls[k]), urls[i] + " vs " + urls[k]);
                }
            }
        }

        [Test]
        public void HashOfTheSameTextIsStable()
        {
            string url = "https://gist.githubusercontent.com/u/1/raw/subs.vtt";
            int first = AsoUrl.Hash(url);
            Assert.AreEqual(first, AsoUrl.Hash(new string(url.ToCharArray())));
            Assert.AreEqual(first, AsoUrl.Hash(new VRC.SDKBase.VRCUrl(url).Get()));
            Assert.AreEqual(unchecked((int)0x811C9DC5), AsoNum.FNV_OFFSET);
        }
    }
}
