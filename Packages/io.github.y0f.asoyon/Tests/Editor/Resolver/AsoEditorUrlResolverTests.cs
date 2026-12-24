using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Asoyon.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using VRC.SDK3.Components.Video;
using VRC.SDK3.Video.Components;
using VRC.SDKBase;
using Object = UnityEngine.Object;

namespace Asoyon.Tests
{
    public class AsoEditorUrlResolverTests
    {
        private const string Page = "https://www.youtube.com/watch?v=abc";
        private const string Link = "https://cdn.example.com/video.mp4?sig=1&x=2";

        private Action<VRCUrl, int, Object, Action<string>, Action<VideoError>> hook;
        private bool enabled;
        private string customPath;
        private string folder;
        private GameObject player;
        private readonly List<string> answers = new List<string>();

        [SetUp]
        public void SetUp()
        {
            hook = VRCUnityVideoPlayer.StartResolveURLCoroutine;
            enabled = AsoEditorUrlResolver.Enabled;
            customPath = AsoYtDlp.CustomPath;
            folder = Path.Combine(Path.GetTempPath(), "aso-resolver-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            player = new GameObject("AsoEditorUrlResolverTests");
            answers.Clear();
            AsoEditorUrlResolver.Abort();
        }

        [TearDown]
        public void TearDown()
        {
            AsoEditorUrlResolver.Abort();
            Object.DestroyImmediate(player);
            AsoYtDlp.CustomPath = customPath;
            EditorPrefs.SetBool("Asoyon.EditorUrlResolver", enabled);
            VRCUnityVideoPlayer.StartResolveURLCoroutine = hook;
            try
            {
                Directory.Delete(folder, true);
            }
            catch (IOException)
            {
            }
        }

        private void Binary(params string[] lines)
        {
            string path = Path.Combine(folder, "yt-dlp.cmd");
            File.WriteAllText(path, "@echo off\r\n" + string.Join("\r\n", lines) + "\r\n");
            AsoYtDlp.CustomPath = path;
        }

        private void Resolve(string url, Object from = null)
        {
            AsoEditorUrlResolver.Resolve(new VRCUrl(url), 720, from ?? player, link => answers.Add("ok " + link), error => answers.Add("fail " + error));
        }

        private IEnumerator Settle()
        {
            double until = EditorApplication.timeSinceStartup + 20.0;
            while (AsoEditorUrlResolver.Pending > 0 && EditorApplication.timeSinceStartup < until) yield return null;
            Assert.AreEqual(0, AsoEditorUrlResolver.Pending, "the resolver did not finish");
        }

        [UnityTest]
        public IEnumerator ADirectLinkIsAnsweredUnchangedAndNotInsideTheCall()
        {
            AsoYtDlp.CustomPath = Path.Combine(folder, "missing.exe");
            Resolve("https://example.com/clip.mp4");
            Assert.IsEmpty(answers);
            yield return Settle();
            CollectionAssert.AreEqual(new[] { "ok https://example.com/clip.mp4" }, answers);
        }

        [UnityTest]
        [UnityPlatform(RuntimePlatform.WindowsEditor)]
        public IEnumerator APageUrlIsAnsweredWithTheLinkOfTheBinary()
        {
            Binary("echo WARNING: noise 1>&2", "echo " + Link.Replace("&", "^&"));
            Resolve(Page);
            Assert.IsEmpty(answers);
            yield return Settle();
            CollectionAssert.AreEqual(new[] { "ok " + Link }, answers);
        }

        [UnityTest]
        [UnityPlatform(RuntimePlatform.WindowsEditor)]
        public IEnumerator TheBinaryGetsTheUrlAsOneArgumentAfterTheOptions()
        {
            Binary("echo https://args.example.com/?%*");
            Resolve(Page + "&list=x");
            yield return Settle();
            Assert.AreEqual(1, answers.Count);
            StringAssert.EndsWith(" --get-url -- \"" + Page + "&list=x\"", answers[0]);
        }

        [UnityTest]
        [UnityPlatform(RuntimePlatform.WindowsEditor)]
        public IEnumerator AFailureOfTheBinaryBecomesAVideoError()
        {
            Binary("echo ERROR: unable to download video data: HTTP Error 403: Forbidden 1>&2", "exit /b 1");
            Resolve(Page);
            yield return Settle();
            CollectionAssert.AreEqual(new[] { "fail " + VideoError.AccessDenied }, answers);
        }

        [UnityTest]
        [UnityPlatform(RuntimePlatform.WindowsEditor)]
        public IEnumerator OutputWithoutALinkIsAnInvalidUrl()
        {
            Binary("echo NA");
            Resolve(Page);
            yield return Settle();
            CollectionAssert.AreEqual(new[] { "fail " + VideoError.InvalidURL }, answers);
        }

        [UnityTest]
        [UnityPlatform(RuntimePlatform.WindowsEditor)]
        public IEnumerator TheFirstLinkAnswersWhileTheBinaryStillRuns()
        {
            Binary("echo " + Link.Replace("&", "^&"), "ping -n 30 127.0.0.1 >nul");
            Resolve(Page);
            yield return Settle();
            CollectionAssert.AreEqual(new[] { "ok " + Link }, answers);
        }

        [UnityTest]
        public IEnumerator WithoutABinaryAPageUrlIsPassedOn()
        {
            AsoYtDlp.CustomPath = Path.Combine(folder, "missing.exe");
            Resolve(Page);
            yield return Settle();
            CollectionAssert.AreEqual(new[] { "ok " + Page }, answers);
        }

        [UnityTest]
        public IEnumerator ABinaryThatCannotStartIsAPlayerError()
        {
            string path = Path.Combine(folder, "yt-dlp.exe");
            File.WriteAllText(path, "not a program");
            AsoYtDlp.CustomPath = path;
            Resolve(Page);
            yield return Settle();
            CollectionAssert.AreEqual(new[] { "fail " + VideoError.PlayerError }, answers);
        }

        [UnityTest]
        public IEnumerator AUrlThatCouldLeaveItsQuotesIsRefused()
        {
            Binary("echo " + Link.Replace("&", "^&"));
            Resolve("https://example.com/watch?v=a\" --exec \"calc");
            yield return Settle();
            CollectionAssert.AreEqual(new[] { "fail " + VideoError.InvalidURL }, answers);
        }

        [UnityTest]
        public IEnumerator ADestroyedPlayerGetsNoAnswer()
        {
            GameObject gone = new GameObject("gone");
            Resolve("https://example.com/clip.mp4", gone);
            Object.DestroyImmediate(gone);
            yield return Settle();
            Assert.IsEmpty(answers);
        }

        [UnityTest]
        [UnityPlatform(RuntimePlatform.WindowsEditor)]
        public IEnumerator ANewLoadOfAPlayerReplacesItsPendingOne()
        {
            Binary("ping -n 6 127.0.0.1 >nul", "echo " + Link.Replace("&", "^&"));
            Resolve(Page);
            GameObject other = new GameObject("other");
            Resolve("https://example.com/other.mp4", other);
            Resolve("https://example.com/second.mp4");
            Assert.AreEqual(2, AsoEditorUrlResolver.Pending);
            yield return Settle();
            Object.DestroyImmediate(other);
            CollectionAssert.AreEquivalent(new[] { "ok https://example.com/other.mp4", "ok https://example.com/second.mp4" }, answers);
        }

        [UnityTest]
        public IEnumerator AnAnswerMayStartTheNextLoad()
        {
            int calls = 0;
            Action<string> again = null;
            again = link =>
            {
                answers.Add("ok " + link);
                if (++calls < 3) AsoEditorUrlResolver.Resolve(new VRCUrl("https://example.com/" + calls + ".mp4"), 720, player, again, error => { });
            };
            AsoEditorUrlResolver.Resolve(new VRCUrl("https://example.com/0.mp4"), 720, player, again, error => { });
            yield return Settle();
            CollectionAssert.AreEqual(new[] { "ok https://example.com/0.mp4", "ok https://example.com/1.mp4", "ok https://example.com/2.mp4" }, answers);
        }

        private static int Polls()
        {
            int count = 0;
            if (EditorApplication.update == null) return 0;
            foreach (Delegate subscriber in EditorApplication.update.GetInvocationList())
            {
                if (subscriber.Method.DeclaringType == typeof(AsoEditorUrlResolver)) count++;
            }
            return count;
        }

        [UnityTest]
        public IEnumerator AnEmptyUrlIsAnInvalidUrl()
        {
            foreach (string url in new[] { "", "  " })
            {
                Resolve(url);
                yield return Settle();
            }
            AsoEditorUrlResolver.Resolve(null, 720, player, link => answers.Add("ok " + link), error => answers.Add("fail " + error));
            yield return Settle();
            CollectionAssert.AreEqual(new[] { "fail " + VideoError.InvalidURL, "fail " + VideoError.InvalidURL, "fail " + VideoError.InvalidURL }, answers);
        }

        [UnityTest]
        public IEnumerator PollingStopsWhenNothingIsPending()
        {
            int calls = 0;
            Action<string> again = link =>
            {
                if (++calls < 2) Resolve("https://example.com/next.mp4");
            };
            AsoEditorUrlResolver.Resolve(new VRCUrl("https://example.com/0.mp4"), 720, player, again, error => { });
            AsoEditorUrlResolver.Resolve(new VRCUrl("https://example.com/1.mp4"), 720, player, again, error => { });
            Assert.AreEqual(1, Polls());
            yield return Settle();
            CollectionAssert.AreEqual(new[] { "ok https://example.com/next.mp4" }, answers);
            Assert.AreEqual(0, Polls());
        }

        [UnityTest]
        [UnityPlatform(RuntimePlatform.WindowsEditor)]
        public IEnumerator AChildThatKeepsThePipesOpenDoesNotHoldTheAnswer()
        {
            Binary("start /b ping -n 12 127.0.0.1", "echo ERROR: HTTP Error 429: Too Many Requests 1>&2", "exit /b 1");
            double startedAt = EditorApplication.timeSinceStartup;
            Resolve(Page);
            yield return Settle();
            CollectionAssert.AreEqual(new[] { "fail " + VideoError.RateLimited }, answers);
            Assert.Less(EditorApplication.timeSinceStartup - startedAt, 6.0);
        }

        [UnityTest]
        public IEnumerator AbortDropsEveryPendingAnswer()
        {
            Resolve("https://example.com/clip.mp4");
            AsoEditorUrlResolver.Abort();
            Assert.AreEqual(0, AsoEditorUrlResolver.Pending);
            yield return null;
            yield return null;
            Assert.IsEmpty(answers);
        }

        [Test]
        public void InstallTakesAFreeHookAndLeavesAForeignOneAlone()
        {
            VRCUnityVideoPlayer.StartResolveURLCoroutine = null;
            AsoEditorUrlResolver.Install();
            Assert.IsTrue(AsoEditorUrlResolver.Installed);
            Assert.IsFalse(AsoEditorUrlResolver.Displaced);

            AsoEditorUrlResolver.Uninstall();
            Assert.IsNull(VRCUnityVideoPlayer.StartResolveURLCoroutine);

            Action<VRCUrl, int, Object, Action<string>, Action<VideoError>> foreign = (url, resolution, from, ok, fail) => { };
            VRCUnityVideoPlayer.StartResolveURLCoroutine = foreign;
            AsoEditorUrlResolver.Install();
            Assert.AreSame(foreign, VRCUnityVideoPlayer.StartResolveURLCoroutine);
            Assert.IsFalse(AsoEditorUrlResolver.Installed);
            Assert.IsTrue(AsoEditorUrlResolver.Displaced);

            AsoEditorUrlResolver.Uninstall();
            Assert.AreSame(foreign, VRCUnityVideoPlayer.StartResolveURLCoroutine);
        }

        [Test]
        public void TheSwitchInstallsAndRemovesTheHook()
        {
            VRCUnityVideoPlayer.StartResolveURLCoroutine = null;
            AsoEditorUrlResolver.Enabled = true;
            Assert.IsTrue(AsoEditorUrlResolver.Enabled);
            Assert.IsTrue(AsoEditorUrlResolver.Installed);

            AsoEditorUrlResolver.Enabled = false;
            Assert.IsFalse(AsoEditorUrlResolver.Enabled);
            Assert.IsNull(VRCUnityVideoPlayer.StartResolveURLCoroutine);
        }

        [Test]
        public void TheSettingsPageHasItsMenuItem()
        {
            Assert.AreEqual("Tools/asoyon/Settings", AsoMenuSettings.MENU);
            int found = 0;
            foreach (System.Reflection.MethodInfo method in TypeCache.GetMethodsWithAttribute<MenuItem>())
            {
                if (method.DeclaringType != typeof(AsoMenuSettings)) continue;
                foreach (MenuItem item in method.GetCustomAttributes(typeof(MenuItem), false))
                {
                    if (item.menuItem == AsoMenuSettings.MENU) found++;
                }
            }
            Assert.AreEqual(1, found);
        }
    }
}
