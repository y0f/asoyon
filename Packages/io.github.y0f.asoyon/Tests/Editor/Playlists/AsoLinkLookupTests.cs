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
    // Titles, link checks, and the job that asks for many of them.
    public class AsoLinkLookupTests
    {
        private AsoTestServer server;
        private string folder;
        private AsoLinkAnswer answer;

        [SetUp]
        public void SetUp()
        {
            server = new AsoTestServer();
            folder = Path.Combine(Path.GetTempPath(), "aso-links-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
        }

        [TearDown]
        public void TearDown()
        {
            server.Dispose();
            try
            {
                Directory.Delete(folder, true);
            }
            catch (IOException)
            {
            }
        }

        private IEnumerator Wait(Task<AsoLinkAnswer> task)
        {
            double until = EditorApplication.timeSinceStartup + 20.0;
            while (!task.IsCompleted && EditorApplication.timeSinceStartup < until) yield return null;
            Assert.IsTrue(task.IsCompleted, "no answer");
            answer = task.Result;
        }

        private static IEnumerator Until(Func<bool> done, double seconds)
        {
            double until = EditorApplication.timeSinceStartup + seconds;
            while (!done() && EditorApplication.timeSinceStartup < until) yield return null;
        }

        private string Binary(params string[] lines)
        {
            string path = Path.Combine(folder, "yt-dlp.cmd");
            File.WriteAllText(path, "@echo off\r\n" + string.Join("\r\n", lines) + "\r\n");
            return path;
        }

        private static AsoTitleDefs Defs()
        {
            return new AsoTitleDefs { defHost = new[] { "defined.example" }, defBefore = new[] { "<h1>" }, defAfter = new[] { "</h1>" }, defMaxChars = new[] { 1000 } };
        }

        [TestCase("https://defined.example/x", "<title>Wrong</title><h1>Night &amp; ferry</h1>", "Night & ferry")]
        [TestCase("https://defined.example/x", "<title>Wrong</title>", "")]
        [TestCase("https://other.example/x", "<title>Site</title><meta property=\"og:title\" content=\"It's &quot;this&quot;\">", "It's \"this\"")]
        [TestCase("https://other.example/x", "<meta content='Reversed' property='og:title'>", "Reversed")]
        [TestCase("https://other.example/x", "<title>\n  Plain\n</title>", "Plain")]
        [TestCase("https://other.example/x", "nothing", "")]
        public void ATitleOutOfAPage(string url, string page, string title)
        {
            Assert.AreEqual(title, new AsoTitleLookup(Defs(), "").FromPage(url, page));
        }

        [TestCase("https://youtu.be/dQw4w9WgXcQ", "https://www.youtube.com/oembed?format=json&url=https%3A%2F%2Fyoutu.be%2FdQw4w9WgXcQ")]
        [TestCase("https://vimeo.com/1084537", "https://vimeo.com/api/oembed.json?url=https%3A%2F%2Fvimeo.com%2F1084537")]
        [TestCase("https://soundcloud.com/a/b", "https://soundcloud.com/oembed?format=json&url=https%3A%2F%2Fsoundcloud.com%2Fa%2Fb")]
        [TestCase("https://player.vimeo.com/video/1", "")]
        [TestCase("https://example.com/watch?v=dQw4w9WgXcQ", "")]
        [TestCase("", "")]
        public void SitesWithAShortAnswer(string url, string address)
        {
            Assert.AreEqual(address, AsoTitleLookup.OembedAddress(url));
        }

        [Test]
        public void TheShortAnswer()
        {
            Assert.AreEqual("A \"b\" & c", AsoTitleLookup.OembedTitle("{\"title\":\"A \\\"b\\\" &amp; c\",\"type\":\"video\"}"));
            Assert.AreEqual("", AsoTitleLookup.OembedTitle("Bad Request"));
            Assert.AreEqual("", AsoTitleLookup.OembedTitle("[]"));
        }

        [UnityTest]
        public IEnumerator ATitleFromASite()
        {
            AsoTitleLookup lookup = new AsoTitleLookup(Defs(), "");
            server.Add("/page", "<title>Hello \u3042</title>");
            yield return Wait(lookup.Ask(server.Address + "/page", CancellationToken.None));
            Assert.AreEqual("Hello \u3042", answer.Title);

            AsoTestServer.Page old = server.Add("/old", "", 200, "text/html");
            old.Body = Encoding.GetEncoding(932).GetBytes("<meta charset=\"Shift_JIS\"><title>\u3053\u3093\u306b\u3061\u306f</title>");
            yield return Wait(lookup.Ask(server.Address + "/old", CancellationToken.None));
            Assert.AreEqual("\u3053\u3093\u306b\u3061\u306f", answer.Title);

            server.Add("/video", "<title>not text</title>", 200, "video/mp4");
            yield return Wait(lookup.Ask(server.Address + "/video", CancellationToken.None));
            Assert.AreEqual("", answer.Title);
            StringAssert.Contains("Type one", answer.Message);

            yield return Wait(lookup.Ask(server.Address + "/gone", CancellationToken.None));
            StringAssert.Contains("error 404", answer.Message);

            server.Add("/busy", "", 429);
            yield return Wait(lookup.Ask(server.Address + "/busy", CancellationToken.None));
            Assert.IsTrue(answer.SlowDown);

            int asked = server.Asked.Count;
            foreach (string url in new[] { server.Address + "/clip.mp4", "rtspt://example.com/live", "words" })
            {
                yield return Wait(lookup.Ask(url, CancellationToken.None));
                Assert.AreEqual("", answer.Title);
                Assert.IsNotEmpty(answer.Message);
            }
            Assert.AreEqual(asked, server.Asked.Count);
        }

        [UnityTest, UnityPlatform(RuntimePlatform.WindowsEditor)]
        public IEnumerator AFullYtDlpHelpsWhereAPageHasNoTitle()
        {
            server.Add("/page", "<p>an app</p>");
            AsoTitleLookup lookup = new AsoTitleLookup(Defs(), Binary("echo \"From \\u3042 yt-dlp\""));
            yield return Wait(lookup.Ask(server.Address + "/page", CancellationToken.None));
            Assert.AreEqual("From \u3042 yt-dlp", answer.Title);
        }

        [UnityTest]
        public IEnumerator AFileIsAskedForWithoutADownload()
        {
            AsoLinkCheck check = new AsoLinkCheck("");
            server.Add("/ok.mp4", "xx", 200, "video/mp4");
            server.Add("/page.mp4", "<html>", 200);
            server.Add("/nohead.mp4", "xx", 200, "video/mp4").HeadStatus = 405;
            server.Add("/closed.mp4", "", 403);
            server.Add("/busy.m3u8", "", 429);
            string[] urls = { "/ok.mp4", "/page.mp4", "/nohead.mp4", "/closed.mp4", "/gone.mp4", "/busy.m3u8" };
            AsoLinkState[] states = { AsoLinkState.Works, AsoLinkState.Broken, AsoLinkState.Works, AsoLinkState.Broken, AsoLinkState.Broken, AsoLinkState.Unknown };
            string[] words = { "works", "web page", "works", "public", "anymore", "slow down" };
            for (int i = 0; i < urls.Length; i++)
            {
                yield return Wait(check.Ask(server.Address + urls[i], CancellationToken.None));
                Assert.AreEqual(states[i], answer.State, urls[i] + ": " + answer.Message);
                StringAssert.Contains(words[i], answer.Message);
                Assert.AreEqual(i == 5, answer.SlowDown);
            }
            server.Dispose();
            yield return Wait(check.Ask(server.Address + "/ok.mp4", CancellationToken.None));
            StringAssert.Contains("could not be reached", answer.Message);
        }

        [UnityTest]
        public IEnumerator LinksThatNeedNoRequest()
        {
            AsoLinkCheck check = new AsoLinkCheck("");
            yield return Wait(check.Ask("rtspt://example.com/live", CancellationToken.None));
            Assert.AreEqual(AsoLinkState.Unknown, answer.State);
            yield return Wait(check.Ask("my song", CancellationToken.None));
            Assert.AreEqual(AsoLinkState.Broken, answer.State);
            yield return Wait(check.Ask("https://example.com/a b", CancellationToken.None));
            Assert.AreEqual(AsoLinkState.Broken, answer.State);
        }

        [UnityTest]
        public IEnumerator APageWithoutYtDlpIsNotSaidToWork()
        {
            server.Add("/watch");
            yield return Wait(new AsoLinkCheck("").Ask(server.Address + "/watch", CancellationToken.None));
            Assert.AreEqual(AsoLinkState.Unknown, answer.State);
            StringAssert.Contains("Start the VRChat client once", answer.Message);
        }

        [UnityTest, UnityPlatform(RuntimePlatform.WindowsEditor)]
        public IEnumerator APageIsGivenToYtDlp()
        {
            string binary = Binary("echo %* > \"%~dp0asked.txt\"", "echo https://cdn.example.com/video");
            yield return Wait(new AsoLinkCheck(binary).Ask("https://example.com/watch?v=1&x=2", CancellationToken.None));
            Assert.AreEqual(AsoLinkState.Works, answer.State);
            StringAssert.Contains("--get-url -- \"https://example.com/watch?v=1&x=2\"", File.ReadAllText(folder + "/asked.txt"));

            yield return Wait(new AsoLinkCheck(Path.Combine(folder, "none.exe")).Ask("https://example.com/watch", CancellationToken.None));
            StringAssert.Contains("did not start", answer.Message);
            Assert.IsTrue(answer.SlowDown, "asking for the next link would fail the same way");
        }

        [TestCase("ERROR: [youtube] aaa: Video unavailable", AsoLinkState.Broken, "The site says: Video unavailable")]
        [TestCase("ERROR: Unsupported URL: https://example.com", AsoLinkState.Broken, "no video on this page")]
        [TestCase("ERROR: HTTP Error 429: Too Many Requests", AsoLinkState.Unknown, "slow down")]
        [TestCase("ERROR: [youtube] aaa: Sign in to confirm you\u2019re not a bot", AsoLinkState.Unknown, "slow down")]
        [TestCase("", AsoLinkState.Broken, "No video")]
        public void TheErrorsOfYtDlpInPlainWords(string errors, AsoLinkState state, string words)
        {
            AsoLinkAnswer result = AsoLinkCheck.FromYtDlp("", errors);
            Assert.AreEqual(state, result.State);
            StringAssert.Contains(words, result.Message);
        }

        [UnityTest, UnityPlatform(RuntimePlatform.WindowsEditor)]
        public IEnumerator StoppingAlsoEndsTheChildOfYtDlp()
        {
            // yt-dlp works in a child of itself. This one writes a line every second for as long as it lives.
            string ticks = Path.Combine(folder, "ticks.txt");
            File.WriteAllText(Path.Combine(folder, "child.cmd"), "@echo off\r\n:next\r\necho x>>\"" + ticks + "\"\r\nping -n 2 127.0.0.1 >nul\r\ngoto next\r\n");
            string binary = Binary("cmd /c \"%~dp0child.cmd\"");
            CancellationTokenSource stop = new CancellationTokenSource();
            Task<AsoYtDlpRun> run = AsoYtDlpRun.Ask(binary, "", 60.0, stop.Token);
            yield return Until(() => File.Exists(ticks), 10.0);
            Assert.IsTrue(File.Exists(ticks), "the child did not start");
            stop.Cancel();
            yield return Until(() => false, 2.0);
            long length = new FileInfo(ticks).Length;
            yield return Until(() => false, 3.0);
            Assert.AreEqual(length, new FileInfo(ticks).Length, "the child still runs");
            Assert.IsTrue(run.IsCanceled);
        }

        [UnityTest]
        public IEnumerator AJobAsksForEachLinkOnceAndAFewAtATime()
        {
            int now = 0, most = 0, finished = 0;
            List<string> asked = new List<string>();
            AsoLinkJob job = new AsoLinkJob("Test", new[] { "a", "b", "a", "c", "d", "bad" }, 2, async (link, token) =>
            {
                asked.Add(link);
                most = Math.Max(most, ++now);
                await Task.Delay(20, token);
                now--;
                if (link == "bad") throw new InvalidDataException("odd");
                return AsoLinkAnswer.Works();
            }, done => finished++);
            LogAssert.Expect(LogType.Exception, "InvalidDataException: odd");
            job.Start();
            Assert.IsTrue(job.Running);
            double until = EditorApplication.timeSinceStartup + 10.0;
            while (job.Running && EditorApplication.timeSinceStartup < until) yield return null;
            Assert.AreEqual(1, finished);
            Assert.AreEqual(2, most);
            CollectionAssert.AreEquivalent(new[] { "a", "b", "c", "d", "bad" }, asked);
            Assert.AreEqual(5, job.Done);
            Assert.AreEqual(5, job.Total);
            Assert.IsFalse(job.Stopped);
            StringAssert.Contains("odd", job.Answers["bad"].Message);
        }

        [Test]
        public void AJobWithQuickAnswersFinishesOnce()
        {
            int finished = 0;
            AsoLinkJob job = new AsoLinkJob("Test", new[] { "a", "b", "c" }, 2, (link, token) => Task.FromResult(AsoLinkAnswer.Works()), done => finished++);
            job.Start();
            Assert.AreEqual(1, finished);
            Assert.AreEqual(3, job.Done);
        }

        [Test]
        public void ASiteThatAsksToSlowDownStopsTheJob()
        {
            int finished = 0;
            AsoLinkJob job = new AsoLinkJob("Test", new[] { "a", "b", "c" }, 1, (link, token) => Task.FromResult(link == "b" ? AsoLinkAnswer.Unknown("wait", true) : AsoLinkAnswer.Works()), done => finished++);
            job.Start();
            Assert.AreEqual(1, finished);
            Assert.IsTrue(job.Stopped);
            Assert.AreEqual("wait", job.StopReason);
            CollectionAssert.AreEquivalent(new[] { "a", "b" }, job.Answers.Keys);
        }

        [UnityTest]
        public IEnumerator StopKeepsWhatWasFoundAndNothingComesAfterIt()
        {
            int finished = 0;
            AsoLinkJob job = new AsoLinkJob("Test", new[] { "quick", "slow", "never" }, 1, async (link, token) =>
            {
                // On purpose without the token: an answer that is already on its way.
                if (link == "slow") await Task.Delay(100);
                return AsoLinkAnswer.Works();
            }, done => finished++);
            job.Start();
            Assert.IsTrue(job.Running);
            job.Stop();
            job.Stop();
            Assert.AreEqual(1, finished);
            double until = EditorApplication.timeSinceStartup + 0.5;
            while (EditorApplication.timeSinceStartup < until) yield return null;
            Assert.AreEqual(1, finished);
            CollectionAssert.AreEqual(new[] { "quick" }, job.Answers.Keys);
        }
    }
}
