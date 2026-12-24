using System;
using System.IO;
using Asoyon.Editor;
using NUnit.Framework;
using VRC.SDK3.Components.Video;

namespace Asoyon.Tests
{
    public class AsoYtDlpTests
    {
        private string customPath;

        [SetUp]
        public void SetUp()
        {
            customPath = AsoYtDlp.CustomPath;
        }

        [TearDown]
        public void TearDown()
        {
            AsoYtDlp.CustomPath = customPath;
        }

        [TestCase("https://example.com/clip.mp4", AsoYtDlp.PLAN_DIRECT)]
        [TestCase("https://example.com/a/CLIP.WEBM?token=1#t=5", AsoYtDlp.PLAN_DIRECT)]
        [TestCase("http://example.com/clip.mov", AsoYtDlp.PLAN_DIRECT)]
        [TestCase("https://example.com/clip.m4v", AsoYtDlp.PLAN_DIRECT)]
        [TestCase("https://example.com/clip.ogv", AsoYtDlp.PLAN_DIRECT)]
        [TestCase("rtsp://example.com/live", AsoYtDlp.PLAN_DIRECT)]
        [TestCase("file:///C:/clip.mp4", AsoYtDlp.PLAN_DIRECT)]
        [TestCase("", AsoYtDlp.PLAN_DIRECT)]
        [TestCase("not a url", AsoYtDlp.PLAN_DIRECT)]
        [TestCase("https://www.youtube.com/watch?v=abc", AsoYtDlp.PLAN_RESOLVE)]
        [TestCase("  https://youtu.be/abc  ", AsoYtDlp.PLAN_RESOLVE)]
        [TestCase("https://example.com/page?file=clip.mp4", AsoYtDlp.PLAN_RESOLVE)]
        [TestCase("https://example.com/stream.m3u8", AsoYtDlp.PLAN_RESOLVE)]
        [TestCase("https://example.com/watch?v=a\" --exec \"calc", AsoYtDlp.PLAN_REJECT)]
        [TestCase("https://example.com/watch?v=a b", AsoYtDlp.PLAN_REJECT)]
        [TestCase("https://example.com/watch?v=a\\", AsoYtDlp.PLAN_REJECT)]
        [TestCase("https://example.com/watch?v=a\nb", AsoYtDlp.PLAN_REJECT)]
        public void Plan(string url, int expected)
        {
            Assert.AreEqual(expected, AsoYtDlp.Plan(url));
        }

        [Test]
        public void PlanOfNullIsDirect()
        {
            Assert.AreEqual(AsoYtDlp.PLAN_DIRECT, AsoYtDlp.Plan(null));
        }

        [Test]
        public void ArgumentsEndTheOptionsBeforeTheQuotedUrl()
        {
            string arguments = AsoYtDlp.ResolveArguments(" https://www.youtube.com/watch?v=abc&t=5 ", 720);
            StringAssert.EndsWith(" --get-url -- \"https://www.youtube.com/watch?v=abc&t=5\"", arguments);
            StringAssert.Contains("[height<=?720]", arguments);
            StringAssert.Contains("--ignore-config", arguments);
            StringAssert.Contains("--no-cache-dir", arguments);
            StringAssert.DoesNotContain("--no-check-certificate", arguments);
            StringAssert.DoesNotContain("--no-playlist", arguments);
            StringAssert.DoesNotContain("--no-warnings", arguments);
        }

        [Test]
        public void ArgumentsKeepAUsableHeight()
        {
            StringAssert.Contains("[height<=?144]", AsoYtDlp.ResolveArguments("https://youtu.be/abc", 0));
        }

        [TestCase("https://example.com/clip.mp4")]
        [TestCase("https://example.com/watch?v=a\"b")]
        public void ArgumentsAreRefusedForAUrlThatIsNotResolved(string url)
        {
            Assert.Throws<ArgumentException>(() => AsoYtDlp.ResolveArguments(url, 720));
        }

        [TestCase("https://cdn.example.com/a.mp4\n", "https://cdn.example.com/a.mp4")]
        [TestCase("WARNING: slow\r\nhttps://cdn.example.com/a.mp4\r\nhttps://cdn.example.com/b.m4a\r\n", "https://cdn.example.com/a.mp4")]
        [TestCase("NA\n", "")]
        [TestCase("", "")]
        [TestCase(null, "")]
        public void FirstUrl(string output, string expected)
        {
            Assert.AreEqual(expected, AsoYtDlp.FirstUrl(output));
        }

        [TestCase("ERROR: unable to download webpage: HTTP Error 429: Too Many Requests", VideoError.RateLimited)]
        [TestCase("ERROR: unable to download video data: HTTP Error 403: Forbidden", VideoError.AccessDenied)]
        [TestCase("ERROR: HTTP Error 401: Unauthorized", VideoError.AccessDenied)]
        [TestCase("ERROR: Unsupported URL: https://example.com", VideoError.InvalidURL)]
        [TestCase("", VideoError.InvalidURL)]
        [TestCase(null, VideoError.InvalidURL)]
        public void ErrorFor(string errors, VideoError expected)
        {
            Assert.AreEqual(expected, AsoYtDlp.ErrorFor(errors));
        }

        [Test]
        public void ErrorLineIsTheLastError()
        {
            Assert.AreEqual("ERROR: second", AsoYtDlp.ErrorLine("WARNING: w\nERROR: first\n  ERROR: second\r\ntrailing\n"));
            Assert.AreEqual("", AsoYtDlp.ErrorLine("WARNING: w\n"));
            Assert.AreEqual("", AsoYtDlp.ErrorLine(null));
        }

        [Test]
        public void ClientPathIsTheToolsFolderOfTheClient()
        {
            string path = AsoYtDlp.ClientPath.Replace('\\', '/');
            StringAssert.EndsWith("/VRChat/VRChat/Tools/yt-dlp.exe", path);
        }

        [Test]
        public void ACustomPathWinsAndAMissingOneFindsNothing()
        {
            string file = Path.GetTempFileName();
            try
            {
                AsoYtDlp.CustomPath = file;
                Assert.AreEqual(file, AsoYtDlp.Find());
            }
            finally
            {
                File.Delete(file);
            }
            Assert.AreEqual("", AsoYtDlp.Find());

            AsoYtDlp.CustomPath = "";
            Assert.AreEqual("", AsoYtDlp.CustomPath);
            string client = AsoYtDlp.ClientPath;
            Assert.AreEqual(File.Exists(client) ? client : "", AsoYtDlp.Find());
        }
    }
}
