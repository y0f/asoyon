using System;
using System.Collections;
using System.IO;
using Asoyon.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.Video;
using VRC.SDK3.Components.Video;
using VRC.SDK3.Video.Components;
using VRC.SDKBase;
using Object = UnityEngine.Object;

namespace Asoyon.Tests
{
    // Entering play mode reloads the domain and the test framework restores no local of the test method,
    // so everything that lives across a yield is static or found again in the scene.
    public class AsoEditorUrlResolverPlayTests
    {
        private const string Name = "AsoEditorUrlResolverPlayTests";

        // A file that does not exist: the load starts no network connection, and the scheme is passed on unchanged.
        private static string Clip
        {
            get { return new Uri(Path.Combine(Path.GetTempPath(), "aso-resolver-play-test", "clip.mp4")).AbsoluteUri; }
        }

        private static string seen;

        private static void Record(VRCUrl url, int resolution, Object videoPlayer, Action<string> resolved, Action<VideoError> failed)
        {
            seen = url.Get() + " " + resolution + " " + (videoPlayer == (Object)Player());
        }

        private static VRCUnityVideoPlayer Player()
        {
            return GameObject.Find(Name).GetComponent<VRCUnityVideoPlayer>();
        }

        [UnityTest]
        public IEnumerator InPlayModeTheSdkLoadsThroughTheResolver()
        {
            if (!AsoEditorUrlResolver.Enabled) Assert.Ignore("The resolver is switched off in the settings of this computer.");
            yield return new EnterPlayMode();

            Assert.IsTrue(AsoEditorUrlResolver.Installed, "the hook is set at editor load");
            new GameObject(Name).AddComponent<VRCUnityVideoPlayer>();
            yield return null;

            VRCUnityVideoPlayer.StartResolveURLCoroutine = Record;
            Player().LoadURL(new VRCUrl("https://example.com/page"));
            VRCUnityVideoPlayer.StartResolveURLCoroutine = null;
            Assert.AreEqual("https://example.com/page 720 True", seen, "the SDK passes the URL, the resolution and the player");

            // The Unity video player logs the missing file at any time, even after the test.
            LogAssert.ignoreFailingMessages = true;
            AsoEditorUrlResolver.Install();
            Player().LoadURL(new VRCUrl(Clip));
            Assert.AreEqual(1, AsoEditorUrlResolver.Pending);
            double until = EditorApplication.timeSinceStartup + 10.0;
            while (AsoEditorUrlResolver.Pending > 0 && EditorApplication.timeSinceStartup < until) yield return null;
            Assert.AreEqual(Clip, Player().GetComponent<VideoPlayer>().url, "the answer reaches the Unity video player");

            Player().LoadURL(new VRCUrl(Clip));
            yield return new ExitPlayMode();
            Assert.AreEqual(0, AsoEditorUrlResolver.Pending, "leaving play mode drops what is pending");
            LogAssert.ignoreFailingMessages = false;
        }
    }
}
