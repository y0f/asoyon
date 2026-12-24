using Asoyon.Core;
using NUnit.Framework;

namespace Asoyon.Tests
{
    public class AsoHostTests
    {
        static readonly string[] YouTube = { "*.youtube.com", "youtu.be" };
        static readonly string[] StringAllowlist = { "*.github.io", "gist.githubusercontent.com", "pastebin.com", "*.vrcdn.cloud", "*.disbridge.com" };

        [TestCase("https://youtube.com/watch?v=1", "youtube.com")]
        [TestCase("https://YouTube.COM", "youtube.com")]
        [TestCase("HTTPS://WWW.YOUTUBE.COM/", "www.youtube.com")]
        [TestCase("https://youtube.com@evil.net/", "evil.net")]
        [TestCase("https://youtube.com:443@evil.net/", "evil.net")]
        [TestCase("https://user:pass@host.com:8080/p", "host.com")]
        [TestCase("https://a@b@c.com/", "c.com")]
        [TestCase("https://example.com:443", "example.com")]
        [TestCase("https://example.com:/", "example.com")]
        [TestCase("https://example.com.", "example.com")]
        [TestCase("https://example.com.:443/", "example.com")]
        [TestCase("https://example.com?x=1", "example.com")]
        [TestCase("https://example.com#x", "example.com")]
        [TestCase("https://youtube.com/@channel", "youtube.com")]
        [TestCase("https://youtube.com?@evil.net", "youtube.com")]
        [TestCase("https://youtube.com#@evil.net", "youtube.com")]
        [TestCase("https://youtube.com/\\@evil.net", "youtube.com")]
        [TestCase("https://a.com/path with space", "a.com")]
        [TestCase("https://a.com/?u=https://b.com", "a.com")]
        [TestCase("  https://a.com  ", "a.com")]
        [TestCase("https://a.com\r\n", "a.com")]
        [TestCase("http://127.0.0.1:80/", "127.0.0.1")]
        [TestCase("https://xn--bcher-kva.example/", "xn--bcher-kva.example")]
        [TestCase("https://a-b.c-d.com/", "a-b.c-d.com")]
        [TestCase("rtsp://cam.local:554/stream", "cam.local")]
        [TestCase("https://localhost", "localhost")]
        [TestCase("https://[::1]/", "[::1]")]
        [TestCase("https://[::1]", "[::1]")]
        [TestCase("https://[2001:DB8::1]:8080/x", "[2001:db8::1]")]
        [TestCase("https://u@[::ffff:1.2.3.4]:1/", "[::ffff:1.2.3.4]")]
        public void Host(string text, string expected)
        {
            Assert.AreEqual(expected, AsoHost.Host(text));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("example.com")]
        [TestCase("example.com/path")]
        [TestCase("//example.com/")]
        [TestCase("://example.com")]
        [TestCase("http:/example.com")]
        [TestCase("ht tp://example.com")]
        [TestCase("1x://example.com")]
        [TestCase("https://")]
        [TestCase("https:///path")]
        [TestCase("https://?x")]
        [TestCase("https://#x")]
        [TestCase("https://.")]
        [TestCase("https://./")]
        [TestCase("https://../")]
        [TestCase("https://.evil.com/")]
        [TestCase("https://a..com/")]
        [TestCase("https://a.com../")]
        [TestCase("https://:80/")]
        [TestCase("https://user@/")]
        [TestCase("https://user@:80/")]
        [TestCase("https://exa mple.com/")]
        [TestCase("https:// example.com/")]
        [TestCase("https://evil.com\\@youtube.com/")]
        [TestCase("https://youtube.com\\.evil.com/")]
        [TestCase("https://a\tb.com/")]
        [TestCase("https://a\nb.com/")]
        [TestCase("https://a.com\n.evil.net/")]
        [TestCase("https://a\u0000.com/")]
        [TestCase("https://a\u007F.com/")]
        [TestCase("https://u\u007F@a.com/")]
        [TestCase("https://ex\u00E4mple.com/")]
        [TestCase("https://\uFF59outube.com/")]
        [TestCase("https://youtube\u3002com/")]
        [TestCase("https://a_b.com/")]
        [TestCase("https://a,b.com/")]
        [TestCase("https://a;b.com/")]
        [TestCase("https://%65vil.com/")]
        [TestCase("https://a.com%2F@b.com:x/")]
        [TestCase("https://a:b:c/")]
        [TestCase("https://host:80a/")]
        [TestCase("https://host:-1/")]
        [TestCase("https://[::1")]
        [TestCase("https://[::1/")]
        [TestCase("https://[]/")]
        [TestCase("https://[::1]x/")]
        [TestCase("https://[::1]:x/")]
        [TestCase("https://[::g]/")]
        [TestCase("https://[::1]]/")]
        [TestCase("https://a[::1]/")]
        [TestCase("https://a.com]/")]
        [TestCase("https://*.youtube.com/")]
        public void InvalidHost(string text)
        {
            Assert.IsNull(AsoHost.Host(text));
            Assert.AreEqual(AsoK.RES_INVALID, AsoHost.Filter(text, AsoHost.MODE_OFF, null));
            Assert.AreEqual(AsoK.RES_INVALID, AsoHost.Filter(text, AsoHost.MODE_ALLOW, YouTube));
            Assert.AreEqual(AsoK.RES_INVALID, AsoHost.Filter(text, AsoHost.MODE_BLOCK, YouTube));
        }

        [TestCase("youtube.com", "youtube.com", true)]
        [TestCase("youtube.com", "*.youtube.com", true)]
        [TestCase("www.youtube.com", "*.youtube.com", true)]
        [TestCase("a.b.youtube.com", "*.youtube.com", true)]
        [TestCase("www.youtube.com", "youtube.com", false)]
        [TestCase("youtube.com.evil.net", "*.youtube.com", false)]
        [TestCase("youtube.com.evil.net", "youtube.com", false)]
        [TestCase("evilyoutube.com", "*.youtube.com", false)]
        [TestCase("evilyoutube.com", "youtube.com", false)]
        [TestCase("xyoutube.com", "*.youtube.com", false)]
        [TestCase("-youtube.com", "*.youtube.com", false)]
        [TestCase("outube.com", "*.youtube.com", false)]
        [TestCase("youtube.co", "*.youtube.com", false)]
        [TestCase("com", "*.youtube.com", false)]
        [TestCase(".youtube.com", "*.youtube.com", false)]
        [TestCase("youtube.com", "YouTube.com", true)]
        [TestCase("www.youtube.com", "*.YOUTUBE.com", true)]
        [TestCase("youtube.com", " youtube.com ", true)]
        [TestCase("a.com", "a.com.", true)]
        [TestCase("a.com", "A.com. ", true)]
        [TestCase("www.a.com", "*.a.com.", true)]
        [TestCase("a.com", "*.a.com.", true)]
        [TestCase("a.com", "a.com..", false)]
        [TestCase("a.com", ".", false)]
        [TestCase("a.com", "*..", false)]
        [TestCase("com", "*.com.", true)]
        [TestCase("a.com", "*.com", true)]
        [TestCase("com", "*.com", true)]
        [TestCase("a.com", "*", false)]
        [TestCase("a.com", "*.", false)]
        [TestCase("a.com", "*a.com", false)]
        [TestCase("a.com", "a.*", false)]
        [TestCase("www.a.com", "www.*.com", false)]
        [TestCase("a.com", "", false)]
        [TestCase("", "", false)]
        [TestCase("", "*.com", false)]
        [TestCase(null, "a.com", false)]
        [TestCase("a.com", null, false)]
        [TestCase("[::1]", "[::1]", true)]
        [TestCase("127.0.0.1", "*.0.0.1", true)]
        [TestCase("127.0.0.1", "127.0.0.1", true)]
        public void Matches(string host, string rule, bool expected)
        {
            Assert.AreEqual(expected, AsoHost.Matches(host, rule));
        }

        [Test]
        public void InList()
        {
            Assert.IsTrue(AsoHost.InList("youtu.be", YouTube));
            Assert.IsTrue(AsoHost.InList("m.youtube.com", YouTube));
            Assert.IsFalse(AsoHost.InList("vimeo.com", YouTube));
            Assert.IsFalse(AsoHost.InList("youtu.be", null));
            Assert.IsFalse(AsoHost.InList("youtu.be", new string[0]));
            Assert.IsFalse(AsoHost.InList(null, YouTube));
            Assert.IsTrue(AsoHost.InList("youtu.be", new string[] { null, "", "youtu.be" }));
        }

        [TestCase("https://user.github.io/subs/a.vtt", true)]
        [TestCase("https://gist.githubusercontent.com/u/1/raw/a.srt", true)]
        [TestCase("https://pastebin.com/raw/abc", true)]
        [TestCase("https://stream.vrcdn.cloud/x", true)]
        [TestCase("https://raw.githubusercontent.com/u/r/a.srt", false)]
        [TestCase("https://github.io.evil.net/a.vtt", false)]
        [TestCase("https://evilpastebin.com/raw/abc", false)]
        [TestCase("https://www.pastebin.com/raw/abc", false)]
        public void TrustedListUsesTheSameMatcher(string url, bool expected)
        {
            Assert.AreEqual(expected, AsoHost.InList(AsoHost.Host(url), StringAllowlist));
        }

        [TestCase("https://www.youtube.com/watch?v=1", AsoHost.MODE_OFF, AsoK.RES_OK)]
        [TestCase("https://evil.net/", AsoHost.MODE_OFF, AsoK.RES_OK)]
        [TestCase("https://www.youtube.com/watch?v=1", AsoHost.MODE_ALLOW, AsoK.RES_OK)]
        [TestCase("https://youtube.com/watch?v=1", AsoHost.MODE_ALLOW, AsoK.RES_OK)]
        [TestCase("https://YOUTU.BE/x", AsoHost.MODE_ALLOW, AsoK.RES_OK)]
        [TestCase("https://evil.net/", AsoHost.MODE_ALLOW, AsoK.RES_FILTER)]
        [TestCase("https://youtube.com@evil.net/", AsoHost.MODE_ALLOW, AsoK.RES_FILTER)]
        [TestCase("https://youtube.com.evil.net/", AsoHost.MODE_ALLOW, AsoK.RES_FILTER)]
        [TestCase("https://evilyoutube.com/", AsoHost.MODE_ALLOW, AsoK.RES_FILTER)]
        [TestCase("https://evil.net/?u=https://youtube.com/", AsoHost.MODE_ALLOW, AsoK.RES_FILTER)]
        [TestCase("https://evil.net/#@youtube.com", AsoHost.MODE_ALLOW, AsoK.RES_FILTER)]
        [TestCase("https://www.youtube.com/watch?v=1", AsoHost.MODE_BLOCK, AsoK.RES_FILTER)]
        [TestCase("https://www.youtube.com.:443/watch?v=1", AsoHost.MODE_BLOCK, AsoK.RES_FILTER)]
        [TestCase("https://x@WWW.YouTube.com/", AsoHost.MODE_BLOCK, AsoK.RES_FILTER)]
        [TestCase("https://evil.net/", AsoHost.MODE_BLOCK, AsoK.RES_OK)]
        [TestCase("https://youtube.com@evil.net/", AsoHost.MODE_BLOCK, AsoK.RES_OK)]
        [TestCase("https://www.youtube.com/", 3, AsoK.RES_FILTER)]
        [TestCase("https://www.youtube.com/", -1, AsoK.RES_FILTER)]
        public void Filter(string text, int mode, int expected)
        {
            Assert.AreEqual(expected, AsoHost.Filter(text, mode, YouTube));
        }

        [Test]
        public void FilterWithoutRules()
        {
            Assert.AreEqual(AsoK.RES_OK, AsoHost.Filter("https://a.com/", AsoHost.MODE_OFF, null));
            Assert.AreEqual(AsoK.RES_FILTER, AsoHost.Filter("https://a.com/", AsoHost.MODE_ALLOW, null));
            Assert.AreEqual(AsoK.RES_FILTER, AsoHost.Filter("https://a.com/", AsoHost.MODE_ALLOW, new string[0]));
            Assert.AreEqual(AsoK.RES_OK, AsoHost.Filter("https://a.com/", AsoHost.MODE_BLOCK, null));
            Assert.AreEqual(AsoK.RES_OK, AsoHost.Filter("https://a.com/", AsoHost.MODE_BLOCK, new string[0]));
            Assert.AreEqual(AsoK.RES_FILTER, AsoHost.Filter("https://a.com", AsoHost.MODE_BLOCK, new string[] { "a.com." }));
        }

        [Test]
        public void ModesFollowTheOrderOfTheConfigEnum()
        {
            Assert.AreEqual(0, AsoHost.MODE_OFF);
            Assert.AreEqual(1, AsoHost.MODE_ALLOW);
            Assert.AreEqual(2, AsoHost.MODE_BLOCK);
        }
    }
}
