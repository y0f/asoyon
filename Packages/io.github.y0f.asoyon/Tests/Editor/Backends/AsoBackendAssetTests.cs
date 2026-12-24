using System;
using System.IO;
using System.Linq;
using Asoyon.Core;
using Asoyon.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Video;
using Object = UnityEngine.Object;
using VRC.SDK3.Video.Components.AVPro;

namespace Asoyon.Tests
{
    // The assets of the backends: the animator controllers and what they drive, the capture shader, the AVPro stub.
    public class AsoBackendAssetTests : AsoBackendRig
    {
        private const string Pkg = "Packages/io.github.y0f.asoyon";
        private const string Animators = Pkg + "/Runtime/Animators/";
        private const string StubScript = Pkg + "/Samples/AVProStubs/Runtime/Scripts/Components/MediaPlayer.cs";
        private const string StubGuid = "638c870cac4da414fba921606d504407";

        private static Type Stub()
        {
            Type type = Type.GetType(AsoAVProStubInstaller.StubType, false);
            Assert.IsNotNull(type, "the AVPro stub is not compiled");
            return type;
        }

        private static RuntimeAnimatorController Controller(string name)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Animators + name + ".controller");
            Assert.IsNotNull(controller, name);
            return controller;
        }

        private static float Rate(Component media)
        {
            return new SerializedObject(media).FindProperty("_playbackRate").floatValue;
        }

        [Test]
        public void TheStubHasTheIdentityOfTheRealClass()
        {
            Assert.AreEqual(StubGuid, AssetDatabase.AssetPathToGUID(StubScript));
            Type type = Stub();
            Assert.AreEqual("RenderHeads.Media.AVProVideo.MediaPlayer", type.FullName);
            Assert.AreEqual("AVProVideo.Runtime", type.Assembly.GetName().Name);
            Assert.IsTrue(typeof(MonoBehaviour).IsAssignableFrom(type));
            MonoScript script = AssetDatabase.LoadAssetAtPath<MonoScript>(StubScript);
            Assert.AreSame(type, script.GetClass());
            Component media = NewObject("Media").AddComponent(type);
            Assert.AreEqual(1f, Rate(media));
        }

        [Test]
        public void TheInstallerLeavesAProjectThatHasTheClassAlone()
        {
            Assert.IsTrue(AsoAVProStubInstaller.Present);
            Assert.IsFalse(AsoAVProStubInstaller.Install());
            Assert.IsFalse(Directory.Exists(AsoAVProStubInstaller.Destination));
        }

        [Test]
        public void TheInstallerCopiesTheStubWithItsMetaFilesAndOverwritesNothing()
        {
            string target = Path.Combine("Temp", "AsoStubCopy");
            if (Directory.Exists(target)) Directory.Delete(target, true);
            try
            {
                AsoAVProStubInstaller.Copy(Pkg + "/Samples/AVProStubs", target);
                string script = Path.Combine(target, "Runtime", "Scripts", "Components", "MediaPlayer.cs");
                Assert.IsTrue(File.Exists(script));
                StringAssert.Contains("guid: " + StubGuid, File.ReadAllText(script + ".meta"));
                Assert.IsTrue(File.Exists(Path.Combine(target, "Runtime", "_AVProVideo.Runtime.asmdef.meta")));
                Assert.IsTrue(File.Exists(Path.Combine(target, "Runtime", "Scripts.meta")));
                Assert.IsTrue(File.Exists(Path.Combine(target, "Runtime.meta")));

                File.WriteAllText(script, "kept");
                File.Delete(script + ".meta");
                AsoAVProStubInstaller.Copy(Pkg + "/Samples/AVProStubs", target);
                Assert.AreEqual("kept", File.ReadAllText(script));
                Assert.IsTrue(File.Exists(script + ".meta"), "a missing file is added");
            }
            finally
            {
                if (Directory.Exists(target)) Directory.Delete(target, true);
            }
        }

        [Test]
        public void TheInstallerSharesAProjectWithAnotherStub()
        {
            string root = Path.Combine("Temp", "AsoStubInstall");
            string source = Path.Combine(root, "Samples~", "AVProStubs");
            string target = Path.Combine(root, "Assets", "AvProVideo");
            string theirs = Path.Combine(target, "Runtime", "_AVProVideo.Runtime.asmdef");
            string script = Path.Combine(target, "Runtime", "Scripts", "Components", "MediaPlayer.cs");
            if (Directory.Exists(root)) Directory.Delete(root, true);
            try
            {
                AsoAVProStubInstaller.Copy(Pkg + "/Samples/AVProStubs", source);
                Directory.CreateDirectory(Path.GetDirectoryName(theirs));
                File.WriteAllText(theirs, "theirs");

                Assert.IsTrue(AsoAVProStubInstaller.InstallFrom(source, target), "the script is missing");
                Assert.IsTrue(File.Exists(script));
                string[] definitions = Directory.GetFiles(target, "*.asmdef", SearchOption.AllDirectories);
                Assert.AreEqual(1, definitions.Length, "two assembly definitions in one folder break the project");
                Assert.AreEqual("theirs", File.ReadAllText(theirs));

                File.Delete(theirs);
                Assert.IsFalse(AsoAVProStubInstaller.InstallFrom(source, target), "the script is on disk");
                Assert.IsFalse(File.Exists(theirs), "nothing is added to a stub that is there");
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        // Every backend test overrides Raise, so none of them notices an event that is left out.
        [Test]
        public void TheBackendsRaiseEveryEventOnTheirPlayer()
        {
            string source = File.ReadAllText(Pkg + "/Runtime/Udon/AsoBackend.cs");
            foreach (string name in new[] { "Ready", "Start", "End", "Loop", "Error", "Texture" })
            {
                Assert.IsNotNull(typeof(AsoPlayer).GetMethod("_OnBackend" + name), name);
                StringAssert.Contains("player._OnBackend" + name + "(this, ", source);
            }
        }

        [Test]
        public void TheCaptureShaderHoldsTheFrame()
        {
            Shader shader = Shader.Find("asoyon/Capture");
            Assert.IsNotNull(shader);
            Assert.IsTrue(shader.isSupported);
            Assert.AreEqual(Pkg + "/Runtime/Shaders/Capture.shader", AssetDatabase.GetAssetPath(shader));
            Material material = Keep(new Material(shader));
            Assert.IsTrue(material.HasProperty("_MainTex"));
            Texture frame = Keep(new Texture2D(32, 32));
            material.SetTexture("_MainTex", frame);
            Assert.AreSame(frame, material.GetTexture("_MainTex"));
        }

        private static readonly object[] Bindings =
        {
            new object[] { "Unity Speed Min", typeof(VideoPlayer), "m_PlaybackSpeed", 0f },
            new object[] { "Unity Speed Max", typeof(VideoPlayer), "m_PlaybackSpeed", 8f },
            new object[] { "AVPro Speed Min", null, "_playbackRate", 0f },
            new object[] { "AVPro Speed Max", null, "_playbackRate", 8f },
            new object[] { "AVPro Resolution Min", typeof(VRCAVProVideoPlayer), "maximumResolution", 0f },
            new object[] { "AVPro Resolution Max", typeof(VRCAVProVideoPlayer), "maximumResolution", 8192f },
            new object[] { "AVPro Latency Off", typeof(VRCAVProVideoPlayer), "useLowLatency", 0f },
            new object[] { "AVPro Latency On", typeof(VRCAVProVideoPlayer), "useLowLatency", 1f },
        };

        [TestCaseSource(nameof(Bindings))]
        public void EachClipDrivesOneFieldOnTheBackendObject(string name, Type type, string property, float value)
        {
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Animators + name + ".anim");
            Assert.IsNotNull(clip, name);
            EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(clip);
            Assert.AreEqual(1, bindings.Length);
            Assert.AreEqual("", bindings[0].path);
            Assert.AreEqual(type ?? Stub(), bindings[0].type);
            Assert.AreEqual(property, bindings[0].propertyName);
            AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, bindings[0]);
            Assert.AreEqual(1, curve.length);
            Assert.AreEqual(value, curve[0].value);
        }

        [Test]
        public void TheAVProSpeedClipsNameTheStubByItsGuid()
        {
            foreach (string name in new[] { "AVPro Speed Min", "AVPro Speed Max" })
            {
                StringAssert.Contains("guid: " + StubGuid, File.ReadAllText(Animators + name + ".anim"), name);
            }
            foreach (string path in Directory.GetFiles(Animators).Where(p => Path.GetFileName(p).StartsWith("Unity") || p.EndsWith("asoyon Unity.controller")))
            {
                StringAssert.DoesNotContain(StubGuid, File.ReadAllText(path), path);
            }
        }

        [Test]
        public void TheControllersHaveTheParametersTheBackendsSet()
        {
            AnimatorController unity = (AnimatorController)Controller("asoyon Unity");
            CollectionAssert.AreEqual(new[] { "Speed:1" }, unity.parameters.Select(p => p.name + ":" + p.defaultFloat).ToArray());
            AnimatorController avpro = (AnimatorController)Controller("asoyon AVPro");
            CollectionAssert.AreEqual(new[] { "Speed:1", "MaxResolution:1080", "LowLatency:0" },
                avpro.parameters.Select(p => p.name + ":" + p.defaultFloat).ToArray());
            foreach (AnimatorControllerParameter parameter in unity.parameters.Concat(avpro.parameters))
            {
                Assert.AreEqual(AnimatorControllerParameterType.Float, parameter.type, parameter.name);
            }
            Assert.AreEqual(3, avpro.layers.Length);
            Assert.AreEqual(1f, avpro.layers[1].defaultWeight);
            Assert.AreEqual(1f, avpro.layers[2].defaultWeight);
        }

        private AsoProbeUnity UnityBackend(out VideoPlayer component)
        {
            GameObject go = NewObject("Unity");
            component = go.AddComponent<VideoPlayer>();
            component.playOnAwake = false;
            Animator animator = go.AddComponent<Animator>();
            animator.runtimeAnimatorController = Controller("asoyon Unity");
            AsoProbeUnity backend = go.AddComponent<AsoProbeUnity>();
            backend.kind = AsoK.BACKEND_UNITY;
            backend.videoPlayer = go.AddComponent<AsoFakeVideoPlayer>();
            backend.captureRenderer = go.AddComponent<MeshRenderer>();
            backend.animator = animator;
            backend.textureProperty = "_MainTex";
            return backend;
        }

        private AsoProbeAVPro AVProBackend(out VRCAVProVideoPlayer component, out Component media)
        {
            GameObject go = NewObject("AVPro");
            component = go.AddComponent<VRCAVProVideoPlayer>();
            media = go.AddComponent(Stub());
            Animator animator = go.AddComponent<Animator>();
            animator.runtimeAnimatorController = Controller("asoyon AVPro");
            AsoProbeAVPro backend = go.AddComponent<AsoProbeAVPro>();
            backend.kind = AsoK.BACKEND_AVPRO;
            backend.videoPlayer = go.AddComponent<AsoFakeVideoPlayer>();
            backend.captureRenderer = go.AddComponent<MeshRenderer>();
            backend.animator = animator;
            backend.textureProperty = "_MainTex";
            backend.defaultMaxResolution = 1080;
            return backend;
        }

        // 0.25 to 2 in steps of 0.05, as the kernel computes them, and the ends of the clips.
        private static float[] Speeds()
        {
            float[] speeds = new float[38];
            for (int i = 0; i < 36; i++) speeds[i] = (float)(0.25 + i * 0.05);
            speeds[36] = 4f;
            speeds[37] = 8f;
            return speeds;
        }

        [Test]
        public void TheUnitySpeedIsAppliedAtOnceAndExactly()
        {
            VideoPlayer component;
            AsoProbeUnity backend = UnityBackend(out component);
            foreach (float speed in Speeds())
            {
                backend._SetSpeed(speed);
                Assert.AreEqual(speed, component.playbackSpeed, "speed " + speed);
            }
        }

        [Test]
        public void TheAVProRateIsExact()
        {
            VRCAVProVideoPlayer component;
            Component media;
            AsoProbeAVPro backend = AVProBackend(out component, out media);
            foreach (float speed in Speeds())
            {
                backend._SetSpeed(speed);
                Assert.AreEqual(speed, Rate(media), "speed " + speed);
            }
        }

        private static readonly int[] Resolutions = { 144, 240, 360, 480, 720, 1080, 1440, 2160, 4320 };

        [Test]
        public void TheVariantIsWrittenBeforeTheMediaOpens([ValueSource(nameof(Resolutions))] int resolution, [Values(false, true)] bool lowLatency)
        {
            VRCAVProVideoPlayer component;
            Component media;
            AsoProbeAVPro backend = AVProBackend(out component, out media);
            AsoFakeVideoPlayer video = (AsoFakeVideoPlayer)backend.videoPlayer;
            int seenResolution = -1;
            bool seenLatency = !lowLatency;
            float seenRate = -1f;
            backend._SetActive(true);
            backend._SetSpeed(1.5f);
            backend._SetVariant(resolution, lowLatency);
            // What AVPro would read while the media opens.
            video.onLoad = () =>
            {
                seenResolution = component.MaximumResolution;
                seenLatency = component.UseLowLatency;
                seenRate = Rate(media);
            };
            backend._Load(Url("https://example.com/a.m3u8"), 1);
            Assert.AreEqual(resolution, seenResolution);
            Assert.AreEqual(lowLatency, seenLatency);
            Assert.AreEqual(1.5f, seenRate);
        }

        [Test]
        public void WithoutAViewerChoiceTheBakedVariantApplies()
        {
            VRCAVProVideoPlayer component;
            Component media;
            AsoProbeAVPro backend = AVProBackend(out component, out media);
            backend.defaultMaxResolution = 720;
            backend.defaultLowLatency = true;
            backend._SetActive(true);
            backend._Load(Url("https://example.com/a.m3u8"), 1);
            Assert.AreEqual(720, component.MaximumResolution);
            Assert.IsTrue(component.UseLowLatency);
            Assert.AreEqual(1f, Rate(media));
        }

        [Test]
        public void ALatencyChoiceKeepsTheBakedResolution()
        {
            VRCAVProVideoPlayer component;
            Component media;
            AsoProbeAVPro backend = AVProBackend(out component, out media);
            backend.defaultMaxResolution = 720;
            backend.defaultLowLatency = true;
            backend._SetActive(true);
            // Zero is the viewer's "as the world sets it".
            backend._SetVariant(0, false);
            backend._Load(Url("https://example.com/a.m3u8"), 1);
            Assert.AreEqual(720, component.MaximumResolution);
            Assert.IsFalse(component.UseLowLatency);
        }

        [Test]
        public void AnUnbakedResolutionKeepsTheDefaultOfTheController()
        {
            VRCAVProVideoPlayer component;
            Component media;
            AsoProbeAVPro backend = AVProBackend(out component, out media);
            backend.defaultMaxResolution = 0;
            backend._SetActive(true);
            backend._Load(Url("https://example.com/a.m3u8"), 1);
            Assert.AreEqual(1080, component.MaximumResolution);
            Assert.IsFalse(component.UseLowLatency);
        }

        [Test]
        public void TheSpeedFollowsAVideoPlayerMadeAfterAnError()
        {
            VideoPlayer first;
            AsoProbeUnity backend = UnityBackend(out first);
            backend._SetActive(true);
            backend._SetSpeed(1.5f);
            backend._Load(Url("https://example.com/a.mp4"), 1);
            Assert.AreEqual(1.5f, first.playbackSpeed);

            // The SDK's Unity player destroys its VideoPlayer on an error and makes a new one for the next load.
            Object.DestroyImmediate(first);
            VideoPlayer second = backend.gameObject.AddComponent<VideoPlayer>();
            backend._Load(Url("https://example.com/a.mp4"), 2);
            Assert.AreEqual(1.5f, second.playbackSpeed, "made inside the load");

            Object.DestroyImmediate(second);
            VideoPlayer third = backend.gameObject.AddComponent<VideoPlayer>();
            backend.OnVideoReady();
            Assert.AreEqual(1.5f, third.playbackSpeed, "made when the URL was resolved, after the load returned");
        }

        [Test]
        public void TheRateFollowsAMediaPlayerMadeSinceTheLastLoad()
        {
            VRCAVProVideoPlayer component;
            Component media;
            AsoProbeAVPro backend = AVProBackend(out component, out media);
            backend._SetActive(true);
            backend._SetSpeed(1.5f);
            backend._Load(Url("https://example.com/a.m3u8"), 1);
            Assert.AreEqual(1.5f, Rate(media));

            Object.DestroyImmediate(media);
            Component second = backend.gameObject.AddComponent(Stub());
            float seen = -1f;
            ((AsoFakeVideoPlayer)backend.videoPlayer).onLoad = () => seen = Rate(second);
            backend._Load(Url("https://example.com/a.m3u8"), 2);
            Assert.AreEqual(1.5f, seen, "the rate is there before the media opens");
        }

        [Test]
        public void ABackendWithoutAnAnimatorStillLoads()
        {
            VideoPlayer component;
            AsoProbeUnity backend = UnityBackend(out component);
            backend.animator = null;
            backend._SetActive(true);
            backend._SetSpeed(2f);
            backend._Load(Url("https://example.com/a.mp4"), 1);
            CollectionAssert.AreEqual(new[] { "load https://example.com/a.mp4" }, ((AsoFakeVideoPlayer)backend.videoPlayer).calls);
        }
    }
}
