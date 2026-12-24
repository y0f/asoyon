using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Asoyon.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using VRC.SDKBase.Editor.BuildPipeline;

namespace Asoyon.Tests
{
    public class AsoValidatorTests
    {
        private const string Pages = "docs/codes.md";

        private AsoValidatorRig rig;
        private bool fail;

        // UdonSharp hides the behaviours of a new scene one frame later, and complains when a test has closed that scene.
        [UnitySetUp]
        public IEnumerator LetTheLastTestEnd()
        {
            bool before = LogAssert.ignoreFailingMessages;
            LogAssert.ignoreFailingMessages = true;
            yield return null;
            yield return null;
            LogAssert.ignoreFailingMessages = before;
        }

        [SetUp]
        public void SetUp()
        {
            fail = LogAssert.ignoreFailingMessages;
            rig = new AsoValidatorRig();
        }

        [TearDown]
        public void TearDown()
        {
            LogAssert.ignoreFailingMessages = fail;
            rig.Dispose();
        }

        private static bool Request(VRCSDKRequestedBuildType type, BuildTarget target = BuildTarget.StandaloneWindows64)
        {
            // As the SDK does it: through the interface, with every callback in a class of its own.
            IVRCSDKBuildRequestedCallback callback = new AsoValidator();
            bool allowed = callback.OnBuildRequested(type, target);
            if (target == EditorUserBuildSettings.activeBuildTarget) Assert.AreEqual(allowed, callback.OnBuildRequested(type), "both overloads");
            return allowed;
        }

        [Test]
        public void ASoundSceneBuilds()
        {
            Assert.IsTrue(Request(VRCSDKRequestedBuildType.Scene));
        }

        [Test]
        public void AnErrorStopsTheBuildAndIsLogged()
        {
            UnityEngine.Object.DestroyImmediate(UnityEngine.Object.FindObjectOfType<AsoLoadScheduler>().gameObject);
            LogAssert.Expect(LogType.Error, new Regex(@"^\[asoyon\] ASO0005: .*\n.*ASO0005\.md"));
            LogAssert.ignoreFailingMessages = true;
            Assert.IsFalse(Request(VRCSDKRequestedBuildType.Scene));
        }

        [Test]
        public void AWarningDoesNotStopTheBuild()
        {
            rig.List(AsoValidatorRig.Entry("http://vimeo.com/1"));
            LogAssert.Expect(LogType.Warning, new Regex(@"^\[asoyon\] ASO0022: "));
            Assert.IsTrue(Request(VRCSDKRequestedBuildType.Scene));
        }

        [Test]
        public void ThePlatformOfTheBuildCounts()
        {
            rig.List(AsoValidatorRig.Entry("http://vimeo.com/1"));
            LogAssert.ignoreFailingMessages = true;
            Assert.IsFalse(Request(VRCSDKRequestedBuildType.Scene, BuildTarget.Android));
        }

        [Test]
        public void AnAvatarBuildIsNotChecked()
        {
            rig.Config.queueCap = 500;
            Assert.IsTrue(Request(VRCSDKRequestedBuildType.Avatar));
        }

        [Test]
        public void TheSdkFindsTheCallback()
        {
            LogAssert.ignoreFailingMessages = true;
            rig.Config.queueCap = 500;
            Assert.IsFalse(VRCBuildPipelineCallbacks.OnVRCSDKBuildRequested(VRCSDKRequestedBuildType.Scene));
        }

        [Test]
        public void TheInspectorShowsTheFindingsOfItsPlayer()
        {
            AsoConfig second = rig.Scene.Add();
            second.queueCap = 500;
            Assert.IsEmpty(AsoValidator.Of(rig.Config).Where(finding => finding.Code == "ASO0032"));
            Assert.AreEqual(1, AsoValidator.Of(second).Count(finding => finding.Code == "ASO0032"));
        }

        [TestCase(BuildTarget.StandaloneWindows64)]
        [TestCase(BuildTarget.Android)]
        public void TheDemoSceneHasNoFindings(BuildTarget target)
        {
            AsoUiText.Ensure();
            AsoValidatorScene facts = new AsoValidatorScene(EditorSceneManager.OpenScene(AsoDemoBuilder.ScenePath, OpenSceneMode.Single), target) { AVProStub = true };
            Assert.AreEqual(1, facts.Players.Count);
            Assert.IsEmpty(AsoValidatorRules.Check(facts).Select(finding => finding.Code + ": " + finding.Message));
        }

        [Test]
        public void EveryCodeHasAPageAndEveryPageACode()
        {
            string[] codes = AsoValidatorCodes.All.Select(entry => entry[0]).ToArray();
            Assert.That(codes, Is.Unique);
            Assert.That(codes, Is.Ordered);
            string page = File.ReadAllText(Pages).Replace("\r", "");
            Assert.That(Regex.Matches(page, @"^## (ASO\d{4})$", RegexOptions.Multiline).Cast<Match>().Select(match => match.Groups[1].Value), Is.EqualTo(codes));
            foreach (string[] entry in AsoValidatorCodes.All) StringAssert.Contains("## " + entry[0] + "\n\n**" + entry[1] + ".** ", page);
        }

        [Test]
        public void EveryCodeOfThePackageIsInTheCatalogue()
        {
            string[] used = Directory.GetFiles(AsoAssets.Pkg + "/Editor", "*.cs", SearchOption.AllDirectories).SelectMany(file => Regex.Matches(File.ReadAllText(file), @"ASO\d{4}").Cast<Match>()).Select(match => match.Value).Distinct().ToArray();
            Assert.That(used, Is.EquivalentTo(AsoValidatorCodes.All.Select(entry => entry[0])));
        }

        private static void Repaint(EditorWindow window)
        {
            object view = typeof(EditorWindow).GetField("m_Parent", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(window);
            view.GetType().GetMethod("RepaintImmediately", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null).Invoke(view, null);
        }

        [UnityTest]
        public IEnumerator TheWindowFollowsAChangeOfASetting()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("Needs a graphics device.");
            AsoValidatorWindow window = AsoValidatorWindow.Open();
            try
            {
                Repaint(window);
                Assert.IsEmpty(window.Findings);
                Undo.RecordObject(rig.Config, "Change a setting");
                rig.Config.queueCap = 500;
                Undo.FlushUndoRecordObjects();
                double until = EditorApplication.timeSinceStartup + 5.0;
                while (window.Findings.Count == 0 && EditorApplication.timeSinceStartup < until)
                {
                    yield return null;
                    Repaint(window);
                }
                Assert.AreEqual("ASO0032", window.Findings.Single().Code);
            }
            finally
            {
                window.Close();
            }
        }

        [UnityTest]
        public IEnumerator ARestoreLeavesNoErrorsBehind()
        {
            yield return null;
            UnityEngine.Object.DestroyImmediate(rig.Config.transform.Find("Prefs").gameObject);
            UdonSharpEditor.UdonSharpEditorUtility.DestroyImmediate(rig.Parts.Titles);
            rig.Of("ASO0001")[0].Fix();
            yield return null;
            yield return null;
            Assert.IsEmpty(rig.Of("ASO0001"));
        }

        [Test]
        public void TheWindowFollowsThePlatformOfTheProject()
        {
            const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            AsoValidatorWindow window = AsoValidatorWindow.Open(BuildTarget.iOS);
            try
            {
                Assert.AreEqual(BuildTarget.iOS, typeof(AsoValidatorWindow).GetField("platform", Hidden).GetValue(window), "the platform of the build that was stopped");
                window.Run();
                Assert.AreEqual(BuildTarget.iOS, typeof(AsoValidatorWindow).GetField("platform", Hidden).GetValue(window));
                // As after a switch in the build settings.
                typeof(AsoValidatorWindow).GetField("active", Hidden).SetValue(window, BuildTarget.PS4);
                window.Run();
                Assert.AreEqual(EditorUserBuildSettings.activeBuildTarget, typeof(AsoValidatorWindow).GetField("platform", Hidden).GetValue(window));
            }
            finally
            {
                window.Close();
            }
        }

        // Unity keeps the switches of a window over a compile and loses its findings.
        [Test]
        public void TheWindowChecksAgainAfterACompile()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("Needs a graphics device.");
            rig.Config.queueCap = 500;
            AsoValidatorWindow window = AsoValidatorWindow.Open();
            try
            {
                Repaint(window);
                const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(AsoValidatorWindow).GetMethod("OnDisable", Hidden).Invoke(window, null);
                ((System.Collections.IList)typeof(AsoValidatorWindow).GetField("findings", Hidden).GetValue(window)).Clear();
                typeof(AsoValidatorWindow).GetMethod("OnEnable", Hidden).Invoke(window, null);
                Repaint(window);
                Assert.IsNotEmpty(window.Findings);
            }
            finally
            {
                window.Close();
            }
        }

        [Test]
        public void TheWindowDraws([Values] bool broken)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("Needs a graphics device.");
            if (broken)
            {
                UnityEngine.Object.DestroyImmediate(UnityEngine.Object.FindObjectOfType<AsoLoadScheduler>().gameObject);
                rig.Config.lockTier = AsoTier.InstanceOwner;
                rig.List(new AsoPlaylistEntry(), AsoValidatorRig.Entry("http://videos.example.org/a.mp4"));
            }
            AsoValidatorWindow window = AsoValidatorWindow.Open();
            try
            {
                Assert.AreEqual(broken, window.Findings.Count > 0);
                window.position = new Rect(50, 50, 420, 620);
                object view = typeof(EditorWindow).GetField("m_Parent", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(window);
                MethodInfo repaint = view.GetType().GetMethod("RepaintImmediately", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                repaint.Invoke(view, null);
                repaint.Invoke(view, null);
                string folder = Environment.GetEnvironmentVariable("ASO_SHOTS");
                if (!string.IsNullOrEmpty(folder)) AsoInspectorTests.Save(view, Path.Combine(folder, "Validator " + (broken ? "broken" : "sound") + (EditorGUIUtility.isProSkin ? " dark" : " light") + ".png"), 420, 620);
            }
            finally
            {
                window.Close();
            }
        }
    }
}
