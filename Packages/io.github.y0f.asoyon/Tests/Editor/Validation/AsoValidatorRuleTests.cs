using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Asoyon.Core;
using Asoyon.Editor;
using NUnit.Framework;
using TMPro;
using UdonSharpEditor;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Components;
using VRC.SDK3.Video.Components;
using VRC.SDK3.Video.Components.AVPro;
using VRC.SDKBase;
using Object = UnityEngine.Object;

namespace Asoyon.Tests
{
    public class AsoValidatorRuleTests
    {
        private const string Cues = "1\n00:00:01,000 --> 00:00:02,000\n";

        public sealed class Case
        {
            public string Code;
            public string Name;
            public MessageType Severity = MessageType.Error;
            // Wrong puts the problem in the scene; Right puts in something similar that is valid.
            public Action<AsoValidatorRig> Wrong;
            public Action<AsoValidatorRig> Right;
            public bool Fixed = true;
            public bool Undone = true;

            public override string ToString()
            {
                return Code + " " + Name;
            }
        }

        private static Case Error(string code, string name, Action<AsoValidatorRig> wrong)
        {
            return new Case { Code = code, Name = name, Wrong = wrong };
        }

        private static Case Warning(string code, string name, Action<AsoValidatorRig> wrong)
        {
            return new Case { Code = code, Name = name, Wrong = wrong, Severity = MessageType.Warning };
        }

        private static Case Right(Case test, Action<AsoValidatorRig> right)
        {
            test.Right = right;
            return test;
        }

        // The rule has no button that repairs the scene by itself.
        private static Case ByHand(Case test)
        {
            test.Fixed = false;
            return test;
        }

        private static void Drop(AsoValidatorRig rig, string path)
        {
            Object.DestroyImmediate(rig.Config.transform.Find(path).gameObject);
        }

        private static IEnumerable<Case> Cases()
        {
            yield return Error("ASO0001", "a deleted object", rig => Drop(rig, "Prefs"));
            yield return Error("ASO0001", "a deleted object with children", rig => Drop(rig, "Backends"));
            yield return Error("ASO0001", "a renamed object", rig => rig.Config.transform.Find("Output").name = "My output");
            yield return Error("ASO0001", "a renamed object with children", rig => rig.Config.transform.Find("Backends").name = "My backends");
            yield return Error("ASO0001", "a deleted script", rig => UdonSharpEditorUtility.DestroyImmediate(rig.Parts.Titles));
            Case unplugged = Error("ASO0001", "a script without its behaviour", Unplug);
            // UdonSharp keeps the repaired reference when an undo would empty it again.
            unplugged.Undone = false;
            yield return unplugged;
            yield return Error("ASO0001", "a script without its behaviour, unpacked", rig =>
            {
                PrefabUtility.UnpackPrefabInstance(rig.Config.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                Unplug(rig);
            });
            yield return Error("ASO0001", "a deleted object of an unpacked player", rig =>
            {
                PrefabUtility.UnpackPrefabInstance(rig.Config.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                Drop(rig, "Subtitles");
            });
            yield return Error("ASO0002", "a script on Continuous", rig => UdonSharpEditorUtility.GetBackingUdonBehaviour(rig.Parts.QueueStore).SyncMethod = Networking.SyncType.Continuous);
            yield return Error("ASO0003", "no AVPro screen", rig => Object.DestroyImmediate(rig.Parts.AVPro.GetComponent<VRCAVProVideoScreen>()));
            yield return Error("ASO0003", "no animator, unpacked", rig =>
            {
                PrefabUtility.UnpackPrefabInstance(rig.Config.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                Object.DestroyImmediate(rig.Parts.Unity.GetComponent<Animator>());
            });
            yield return Error("ASO0004", "no speaker at all", rig => { foreach (AsoSpeaker speaker in rig.Config.GetComponentsInChildren<AsoSpeaker>(true)) Object.DestroyImmediate(speaker.gameObject); });
            yield return Error("ASO0004", "a backend that no speaker has", rig => { foreach (AsoSpeaker speaker in rig.Config.GetComponentsInChildren<AsoSpeaker>(true)) speaker.backends = AsoSpeakerBackends.AVPro; });
            yield return Error("ASO0005", "none", rig => Object.DestroyImmediate(Object.FindObjectOfType<AsoLoadScheduler>().gameObject));
            yield return Error("ASO0005", "two", rig => new GameObject("Second").AddUdonSharpComponent<AsoLoadScheduler>());
            yield return Error("ASO0005", "switched off", rig => Object.FindObjectOfType<AsoLoadScheduler>().gameObject.SetActive(false));
            yield return Right(Error("ASO0006", "the same texture", rig => rig.Scene.Add().outputTexture = rig.Config.outputTexture), rig => rig.Scene.Add());
            yield return Right(Error("ASO0007", "two publishers", rig => rig.Scene.Add().publishGlobals = true), rig => rig.Scene.Add());
            yield return Error("ASO0008", "another material", rig =>
            {
                AsoPlayerTextures.MakeOwn(rig.Config);
                rig.Config.outputTexture.material = AsoAssets.Load<Material>(AsoAssets.Screen);
            });
            yield return Error("ASO0008", "a deleted texture", rig =>
            {
                AsoPlayerTextures.MakeOwn(rig.Config);
                Object.DestroyImmediate(rig.Config.rawTexture, true);
            });
            yield return ByHand(Right(Error("ASO0009", "a screen between two players", rig =>
            {
                rig.Scene.Add();
                rig.Add<MeshRenderer>().gameObject.AddComponent<AsoScreen>();
            }), rig =>
            {
                rig.Scene.Add();
                rig.Add<MeshRenderer>().gameObject.AddComponent<AsoScreen>().config = rig.Config;
            }));
            yield return ByHand(Right(Error("ASO0009", "an area between two players", rig =>
            {
                rig.Scene.Add();
                rig.Add<BoxCollider>().gameObject.AddUdonSharpComponent<AsoArea>();
            }), rig =>
            {
                rig.Scene.Add();
                rig.Add<BoxCollider>().gameObject.AddUdonSharpComponent<AsoArea>().player = rig.Parts.Player;
            }));
            yield return ByHand(Error("ASO0010", "another synced script", rig =>
                UdonSharpEditorUtility.GetBackingUdonBehaviour(rig.Parts.Player.gameObject.AddUdonSharpComponent<AsoListenerSpy>()).SyncMethod = Networking.SyncType.Manual));
            yield return ByHand(Error("ASO0010", "an object sync", rig => rig.Parts.Player.gameObject.AddComponent<VRCObjectSync>()));
            yield return ByHand(Right(Error("ASO0010", "a graph bridge", rig => rig.Parts.Player.gameObject.AddUdonSharpComponent<AsoGraphBridge>().player = rig.Parts.Player),
                rig => new GameObject("Bridge").AddUdonSharpComponent<AsoGraphBridge>().player = rig.Parts.Player));
            yield return ByHand(Error("ASO0010", "two configs", rig => rig.Config.gameObject.AddComponent<AsoConfig>()));
            yield return Warning("ASO0011", "a line that was never filled", rig => rig.Config.hooks = new AsoHook[1]);
            yield return Right(Warning("ASO0012", "a foreign material", rig => Direct(rig, new Material(Shader.Find("Unlit/Texture")))), rig => Direct(rig, AsoAssets.Load<Material>(AsoAssets.Screen)));
            yield return Warning("ASO0014", "off", rig => rig.Parts.Player.gameObject.SetActive(false));
            yield return ByHand(Warning("ASO0015", "no stub", rig => rig.Project = scene => scene.AVProStub = false));
            yield return Right(Error("ASO0017", "a solid collider", rig => rig.Add<BoxCollider>().gameObject.AddUdonSharpComponent<AsoArea>()),
                rig => rig.Add<BoxCollider>().gameObject.AddUdonSharpComponent<AsoArea>().GetComponent<Collider>().isTrigger = true);
            yield return Error("ASO0017", "a solid mesh that is not convex", rig =>
            {
                MeshCollider mesh = rig.Add<MeshCollider>();
                mesh.sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                mesh.gameObject.AddUdonSharpComponent<AsoArea>();
            });
            yield return ByHand(Error("ASO0017", "no collider", rig => new GameObject("Room").AddUdonSharpComponent<AsoArea>()));
            yield return Error("ASO0019", "a test script", rig => new GameObject("Spy").AddUdonSharpComponent<AsoListenerSpy>());

            yield return ByHand(Right(Error("ASO0020", "an empty link", rig => rig.List(new AsoPlaylistEntry { title = "Empty" })), rig => rig.List(AsoValidatorRig.Entry("https://vimeo.com/1"))));
            yield return ByHand(Right(Error("ASO0020", "an empty start", rig => rig.Config.autoplay = AsoAutoplay.DefaultUrl), rig => Start(rig, "https://vimeo.com/1")));
            yield return ByHand(Right(Error("ASO0021", "a long link", rig => rig.List(AsoValidatorRig.Entry("https://vimeo.com/" + new string('1', 500)))), rig => rig.List(AsoValidatorRig.Entry("https://vimeo.com/" + new string('1', 494)))));
            yield return ByHand(Error("ASO0021", "a long subtitle link", rig =>
            {
                AsoPlaylistEntry entry = AsoValidatorRig.Entry("https://vimeo.com/1");
                entry.subtitles = new[] { new AsoPlaylistSubtitle { url = new VRCUrl("https://pastebin.com/" + new string('1', 250)) } };
                rig.List(entry);
            }));
            yield return ByHand(Error("ASO0021", "a long start", rig => Start(rig, "https://vimeo.com/" + new string('1', 500))));
            yield return ByHand(Error("ASO0022", "only http on Quest", rig => { rig.Target = BuildTarget.Android; rig.List(AsoValidatorRig.Entry("http://vimeo.com/1")); }));
            yield return ByHand(Warning("ASO0022", "a secure second link on Quest", rig => { rig.Target = BuildTarget.Android; rig.List(AsoValidatorRig.Entry("http://vimeo.com/1", "https://vimeo.com/1")); }));
            yield return ByHand(Warning("ASO0022", "http on PC", rig => rig.List(AsoValidatorRig.Entry("http://vimeo.com/1"))));
            yield return ByHand(Warning("ASO0022", "an http start", rig => Start(rig, "http://vimeo.com/1")));
            yield return ByHand(Right(Warning("ASO0023", "an unknown site", rig => rig.List(AsoValidatorRig.Entry("https://videos.example.org/a.mp4"))), rig => rig.List(AsoValidatorRig.Entry("https://www.youtube.com/watch?v=1"))));
            yield return ByHand(Right(Warning("ASO0024", "too many", rig => Many(rig, AsoValidatorRules.ManyTracks + 1)), rig => Many(rig, AsoValidatorRules.ManyTracks)));
            yield return Right(Warning("ASO0026", "a stream on Unity", rig => Live(rig, AsoBackendChoice.Unity)), rig => Live(rig, AsoBackendChoice.Auto));
            yield return Warning("ASO0026", "a stream on Unity for Quest only", rig =>
            {
                AsoPlaylistEntry entry = AsoValidatorRig.Entry("https://vimeo.com/1", "rtspt://stream.vrcdn.live/live/a");
                entry.backend = AsoBackendChoice.Unity;
                rig.List(entry);
            });
            yield return ByHand(Right(Error("ASO0027", "no cue", rig => Subtitle(rig, "nothing")), rig => Subtitle(rig, Cues + "Hello\n")));
            yield return ByHand(Error("ASO0027", "no file", rig => rig.List(AsoValidatorRig.Subtitled(null))));
            yield return ByHand(Error("ASO0027", "too large", rig => Subtitle(rig, Cues + new string('a', AsoSubParse.MAX_CHARS))));
            yield return ByHand(Error("ASO0027", "another encoding", rig => rig.List(AsoValidatorRig.Subtitled(AsoValidatorRig.Import<TextAsset>("Latin.txt", Encoding.GetEncoding(1252).GetBytes(Cues + "Schön\n"))))));
            yield return Right(Warning("ASO0028", "a screen without a text", rig => Captioned(rig, true)), rig => Captioned(rig, false));

            yield return Right(Warning("ASO0030", "an empty name", rig => rig.Config.allowlistNames = new[] { "Ann", "" }), rig => rig.Config.allowlistNames = new[] { "Ann", "Bob" });
            yield return Warning("ASO0030", "a double name", rig => rig.Config.allowlistNames = new[] { "Ann", "Ann" });
            yield return ByHand(Right(Warning("ASO0031", "only the owner", rig => rig.Config.lockTier = AsoTier.InstanceOwner), rig =>
            {
                rig.Config.lockTier = AsoTier.InstanceOwner;
                rig.Config.allowlistNames = new[] { "Ann" };
            }));
            yield return ByHand(Right(Warning("ASO0031", "the master does not count", rig => rig.Config.masterCounts = false), rig =>
            {
                rig.Config.masterCounts = false;
                rig.Config.lockTier = AsoTier.Granted;
                rig.Config.allowlistNames = new[] { "Ann" };
            }));
            yield return Right(Error("ASO0032", "a limit", rig => rig.Config.queueCap = 500), rig => rig.Config.queueCap = 64);
            yield return Error("ASO0032", "the speeds swapped", rig => { rig.Config.speedMin = 1.5f; rig.Config.speedMax = 0.5f; });
            yield return ByHand(Warning("ASO0033", "locked for all", rig => { rig.Config.defaultLocked = true; rig.Config.lockTier = AsoTier.Allowlist; }));
            yield return Right(Error("ASO0034", "a whole link", rig => Filter(rig, "https://vimeo.com/1")), rig => Filter(rig, "vimeo.com"));
            yield return Error("ASO0034", "nonsense", rig => Filter(rig, "???"));

            yield return Right(Warning("ASO0040", "not connected", rig => rig.AudioLink()), rig => { rig.AudioLink(); AsoIntegrationSetup.Setup(AsoIntegrationSetup.AudioLink, rig.Config); });
            yield return Warning("ASO0040", "another source", rig =>
            {
                AsoAudioLinkStandIn link = rig.AudioLink();
                AsoIntegrationSetup.Setup(AsoIntegrationSetup.AudioLink, rig.Config);
                link.audioSource = null;
            });
            yield return Right(Warning("ASO0041", "not connected", rig => rig.Add<AsoLtcgiControllerStandIn>()), rig => rig.Add<AsoLtcgiControllerStandIn>().VideoTexture = AsoPlayerTextures.Output(rig.Config));
            yield return Right(Error("ASO0042", "no mipmaps on Quest", rig => { rig.Target = BuildTarget.Android; Reflect(rig, AsoMipmaps.Off); }), rig => { rig.Target = BuildTarget.Android; Reflect(rig, AsoMipmaps.On); });
            yield return Right(Warning("ASO0042", "no mipmaps on PC", rig => Reflect(rig, AsoMipmaps.Off)), rig => Reflect(rig, AsoMipmaps.Off).FastSampling = false);
            yield return Right(Error("ASO0043", "a light that stands still", rig => Shine(rig, false)), rig => Shine(rig, true));
            yield return Error("ASO0043", "a light of version 2", rig =>
            {
                rig.LightVolumesTwo();
                rig.Add<AsoLightVolumeSetupStandIn>();
                AsoPointLightVolumeStandIn2 light = rig.Add<AsoPointLightVolumeStandIn2>();
                light.Type = AsoPointLightVolumeStandIn2.LightType.AreaLight;
                light.Cookie = AsoPlayerTextures.Output(rig.Config);
            });
            yield return Right(Warning("ASO0044", "no texture", rig => rig.Add<AsoVrslPanelStandIn>()), rig => rig.Add<AsoVrslPanelStandIn>().videoSampleTargetTexture = Texture2D.whiteTexture);
            yield return Right(Error("ASO0045", "the texture of another player", rig => { Dmx(rig); AsoPlayerTextures.MakeOwn(rig.Config); }), Dmx);
            yield return Right(Warning("ASO0046", "two players", rig => Hear(rig, rig.Scene.Add())), rig => { rig.Scene.Add(); Hear(rig); });
            yield return Right(Warning("ASO0047", "a wide texture", rig => { rig.Config.outputAspect = AsoOutputAspect.Custom; rig.Config.outputAspectCustom = 2.4f; }), rig => rig.Config.outputAspect = AsoOutputAspect.Custom);
            yield return ByHand(Warning("ASO0047", "a stretched screen", rig =>
            {
                rig.Config.outputAspect = AsoOutputAspect.Custom;
                AsoScreen screen = rig.Config.GetComponentInChildren<AsoScreen>();
                screen.mode = AsoScreenMode.OutputTexture;
                screen.transform.localScale = Vector3.Scale(screen.transform.localScale, new Vector3(1.5f, 1f, 1f));
            }));
            yield return ByHand(Error("ASO0050", "an unknown text", rig =>
            {
                AsoLocalizedText text = rig.Add<AsoLocalizedText>();
                text.key = "no.such.text";
            }));
            yield return ByHand(Error("ASO0050", "a missing text", rig => Localisation(rig, "en", text => text.Replace("\"ui.queue\"", "\"ui.gone\""))));
            yield return ByHand(Error("ASO0050", "a damaged file", rig => Localisation(rig, "ja", text => text.Substring(0, text.Length / 2))));
            yield return ByHand(Right(Warning("ASO0051", "letters without a glyph", rig => Localisation(rig, "de", text => text.Replace("\": \"", "\": \"\u1200"))), rig => Localisation(rig, "de", text => text)));
            yield return ByHand(Right(Error("ASO0052", "a letter without a glyph", rig => Subtitle(rig, Cues + "\u1200\n")), rig => Subtitle(rig, Cues + "\u3042 \uAC00 \u200B\n")));
            yield return ByHand(Warning("ASO0053", "white on white", rig => { rig.Config.theme.background = Color.white; rig.Config.theme.text = Color.white; }));
            yield return Right(Warning("ASO0054", "off", rig => Presets(rig, false)), rig => Presets(rig, true));
            yield return Right(Warning("ASO0055", "a fallback font", rig => Presets(rig, true, 1)), rig => Presets(rig, true));
            yield return ByHand(Error("ASO0060", "an old SDK", rig => rig.Project = scene => scene.Sdk = "3.10.6"));
            yield return ByHand(Right(Warning("ASO0060", "a new SDK", rig => rig.Project = scene => scene.Sdk = "3.11.0-beta.1"), rig => rig.Project = scene => scene.Sdk = "3.10.9"));
            yield return ByHand(Right(Warning("ASO0062", "another player", rig => rig.Add<VRCUnityVideoPlayer>()), rig => rig.Add<VRCUnityVideoPlayer>().gameObject.SetActive(false)));
        }

        private static void Unplug(AsoValidatorRig rig)
        {
            // UdonSharp restores a reference that is cleared through a SerializedObject.
            typeof(UdonSharp.UdonSharpBehaviour).GetField("_udonSharpBackingUdonBehaviour", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(rig.Parts.Titles, null);
            EditorUtility.SetDirty(rig.Parts.Titles);
        }

        private static void Direct(AsoValidatorRig rig, Material material)
        {
            AsoScreen screen = rig.Config.GetComponentInChildren<AsoScreen>();
            screen.mode = AsoScreenMode.Direct;
            screen.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static void Start(AsoValidatorRig rig, string url)
        {
            rig.Config.autoplay = AsoAutoplay.DefaultUrl;
            rig.Config.defaultUrl = new VRCUrl(url);
        }

        private static void Many(AsoValidatorRig rig, int count)
        {
            AsoPlaylistEntry entry = AsoValidatorRig.Entry("https://vimeo.com/1");
            rig.List(Enumerable.Repeat(entry, count).ToArray());
        }

        private static void Live(AsoValidatorRig rig, AsoBackendChoice backend)
        {
            AsoPlaylistEntry entry = AsoValidatorRig.Entry("rtspt://stream.vrcdn.live/live/a");
            entry.backend = backend;
            rig.List(entry);
        }

        private static void Subtitle(AsoValidatorRig rig, string text)
        {
            rig.List(AsoValidatorRig.Subtitled(AsoValidatorRig.Text("Subtitle.txt", text)));
        }

        private static void Captioned(AsoValidatorRig rig, bool shows)
        {
            Subtitle(rig, Cues + "Hello\n");
            AsoScreen wall = GameObject.CreatePrimitive(PrimitiveType.Quad).AddComponent<AsoScreen>();
            wall.showSubtitles = shows;
        }

        private static void Filter(AsoValidatorRig rig, string site)
        {
            rig.Config.domainFilterMode = AsoDomainFilter.AllowList;
            rig.Config.domainList = new[] { "youtube.com", site };
        }

        private static AsoLtcgiControllerStandIn Reflect(AsoValidatorRig rig, AsoMipmaps mipmaps)
        {
            rig.Config.outputMipmaps = mipmaps;
            AsoPlayerTextures.Apply(rig.Config);
            AsoLtcgiControllerStandIn controller = rig.Add<AsoLtcgiControllerStandIn>();
            controller.FastSampling = true;
            controller.VideoTexture = AsoPlayerTextures.Output(rig.Config);
            return controller;
        }

        private static void Shine(AsoValidatorRig rig, bool follow)
        {
            rig.Add<AsoLightVolumeManagerStandIn>().AutoUpdateTextures = follow;
            AsoPointLightVolumeStandIn3 light = rig.Add<AsoPointLightVolumeStandIn3>();
            light.LightType = 2;
            light.Cookie = AsoPlayerTextures.Output(rig.Config);
            light.AutoUpdateCustomTexture = follow;
        }

        private static void Dmx(AsoValidatorRig rig)
        {
            rig.Add<MeshRenderer>("DMX").sharedMaterial = AsoAssets.Load<Material>(AsoVrslSetup.DmxMaterial);
        }

        private static void Hear(AsoValidatorRig rig, params AsoConfig[] others)
        {
            AsoAudioLinkStandIn link = rig.AudioLink();
            foreach (AsoConfig config in others.Append(rig.Config)) Claim(config, link);
        }

        private static void Claim(AsoConfig config, AsoAudioLinkStandIn link)
        {
            AsoAudio audio = new AsoPlayerParts(config).Audio;
            audio.audioLink = link;
            audio.claimsAudioLink = true;
        }

        private static void Localisation(AsoValidatorRig rig, string language, Func<string, string> change)
        {
            string root = AsoValidatorRig.Folder() + "/Localization~";
            foreach (string file in Directory.GetFiles(AsoLocFiles.LocalizationPath, "*.json", SearchOption.AllDirectories))
            {
                string copy = root + file.Substring(AsoLocFiles.LocalizationPath.Length).Replace('\\', '/');
                Directory.CreateDirectory(Path.GetDirectoryName(copy));
                string text = File.ReadAllText(file);
                File.WriteAllText(copy, copy.Contains("/" + language + "/") ? change(text) : text);
            }
            rig.Project = scene => scene.Texts = root;
        }

        private static void Presets(AsoValidatorRig rig, bool on, int fallbacks = 0)
        {
            TMP_Settings settings = ScriptableObject.CreateInstance<TMP_Settings>();
            SerializedObject data = new SerializedObject(settings);
            data.FindProperty("m_matchMaterialPreset").boolValue = on;
            data.FindProperty("m_fallbackFontAssets").arraySize = fallbacks;
            data.ApplyModifiedPropertiesWithoutUndo();
            rig.Project = scene => scene.TextSettings = settings;
        }

        private AsoValidatorRig rig;

        [TearDown]
        public void TearDown()
        {
            rig?.Dispose();
            rig = null;
            string copies = AsoPlayerTextures.DataFolder + "/Localization~";
            if (Directory.Exists(copies)) Directory.Delete(copies, true);
        }

        [TestCaseSource(nameof(Cases))]
        public void TheProblemIsFoundAndRepaired(Case test)
        {
            rig = new AsoValidatorRig();
            Assert.IsEmpty(rig.Of(test.Code), "before");
            test.Wrong(rig);
            Record(rig);
            List<AsoFinding> all = rig.Check();
            AsoFinding[] found = all.Where(finding => finding.Code == test.Code).ToArray();
            Assert.IsNotEmpty(found);
            foreach (AsoFinding finding in found)
            {
                Assert.AreEqual(test.Severity, finding.Severity, finding.Message);
                Assert.Greater(finding.Message.Length, 20);
                Assert.AreEqual(finding.Fix != null, !string.IsNullOrEmpty(finding.FixLabel), "a button needs a name");
            }
            if (!test.Fixed) return;

            string[] parts = Everything(rig), wrong = Messages(found);
            Undo.IncrementCurrentGroup();
            found[0].Fix();
            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();
            Assert.AreEqual(parts, Everything(rig), "one undo takes the repair back");
            all = rig.Check();
            found = all.Where(finding => finding.Code == test.Code).ToArray();
            if (test.Undone) Assert.AreEqual(wrong, Messages(found), "one undo takes the repair back");

            string[] others = all.Select(finding => finding.Code).Where(code => code != test.Code).ToArray();
            // Several things may be missing, with one button for each.
            for (int i = 0; i < 3 && found.Length > 0; i++)
            {
                Assert.IsNotNull(found[0].Fix);
                found[0].Fix();
                all = rig.Check();
                found = all.Where(finding => finding.Code == test.Code).ToArray();
            }
            Assert.IsEmpty(found.Select(finding => finding.Message));
            Assert.IsEmpty(all.Where(finding => !others.Contains(finding.Code)).Select(finding => finding.Code + ": " + finding.Message), "the repair made a new problem");
            Assert.AreEqual(rig.Parts.Own.Length, rig.Config.GetComponentsInChildren<UdonSharp.UdonSharpBehaviour>(true).Count(rig.Parts.Own.Contains), "every script once");
            foreach (UdonSharp.UdonSharpBehaviour script in rig.Parts.Own)
            {
                int behaviours = script.GetComponents<VRC.Udon.UdonBehaviour>().Length, scripts = script.GetComponents<UdonSharp.UdonSharpBehaviour>().Length;
                Assert.AreEqual(scripts, behaviours, script.name + " has one behaviour for each script");
            }
            Assert.IsEmpty(Messages(rig.CheckSaved().Where(finding => finding.Code == test.Code)), "the repair is in the saved scene");
        }

        // The inspector does this after every change. Without it an undo goes back to the values of the prefab.
        private static void Record(AsoValidatorRig rig)
        {
            foreach (Transform item in rig.Scene.Scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true)).Where(PrefabUtility.IsPartOfPrefabInstance))
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(item.gameObject);
                foreach (Component part in item.GetComponents<Component>()) PrefabUtility.RecordPrefabInstancePropertyModifications(part);
            }
        }

        private static string[] Messages(IEnumerable<AsoFinding> findings)
        {
            return findings.Select(finding => finding.Message).ToArray();
        }

        private static IEnumerable<Case> NearMisses()
        {
            return Cases().Where(test => test.Right != null);
        }

        [TestCaseSource(nameof(NearMisses))]
        public void ASoundSceneIsLeftAlone(Case test)
        {
            rig = new AsoValidatorRig();
            test.Right(rig);
            Assert.IsEmpty(rig.Of(test.Code).Select(finding => finding.Message));
        }

        [Test]
        public void ASoundSceneHasNoFindings([Values("Basic", "With Playlist", "Stream", "Multi-screen", "Mobile-first", "Pickup Screen")] string preset, [Values] bool mobile)
        {
            rig = new AsoValidatorRig(AsoMenuSetup.Preset(preset)) { Target = mobile ? BuildTarget.Android : BuildTarget.StandaloneWindows64 };
            Assert.IsEmpty(rig.Check().Select(finding => finding.Code + ": " + finding.Message));
        }

        [Test]
        public void ASceneWithoutAPlayerHasNoFindings()
        {
            rig = new AsoValidatorRig();
            Object.DestroyImmediate(rig.Config.gameObject);
            Assert.IsEmpty(rig.Check().Select(finding => finding.Code + ": " + finding.Message));
        }

        [Test]
        public void ARepairedPlayerStillBakes()
        {
            rig = new AsoValidatorRig();
            Drop(rig, "Backends");
            Drop(rig, "Audio");
            foreach (string code in new[] { "ASO0001", "ASO0004" })
            {
                foreach (AsoFinding finding in rig.Of(code)) finding.Fix();
            }
            GameObject player = rig.Config.gameObject;
            rig.Scene.Bake();
            AsoPlayer baked = AsoPlayerScene.Of<AsoPlayer>(player);
            Assert.AreEqual(2, baked.backends.Length);
            Assert.That(baked.backends, Has.None.Null);
        }

        [Test]
        public void ARepairCanBeUndone()
        {
            rig = new AsoValidatorRig();
            AsoValidatorFixes.Change(rig.Config, () => rig.Config.allowlistNames = new[] { "Ann", "" });
            Undo.IncrementCurrentGroup();
            rig.Of("ASO0030")[0].Fix();
            Undo.FlushUndoRecordObjects();
            Assert.AreEqual(new[] { "Ann" }, rig.Config.allowlistNames);
            Undo.PerformUndo();
            Assert.AreEqual(new[] { "Ann", "" }, rig.Config.allowlistNames);
        }

        [Test]
        public void ALostScriptStopsTheBuild()
        {
            rig = new AsoValidatorRig();
            AsoHookSpy hook = new GameObject("Hook").AddUdonSharpComponent<AsoHookSpy>();
            rig.Config.hooks = new AsoHook[] { hook, null };
            Object.DestroyImmediate(hook.gameObject);
            AsoFinding found = rig.Of("ASO0011").Single();
            Assert.AreEqual(MessageType.Error, found.Severity);
            StringAssert.Contains("Hooks", found.Message);
            found.Fix();
            Assert.IsEmpty(rig.Config.hooks);
            Assert.IsEmpty(rig.Of("ASO0011"));
        }

        [Test]
        public void AScreenWithoutATextIsFineWhileNoVideoHasSubtitles()
        {
            rig = new AsoValidatorRig();
            GameObject.CreatePrimitive(PrimitiveType.Quad).AddComponent<AsoScreen>();
            Assert.IsEmpty(rig.Of("ASO0028"));
        }

        [Test]
        public void APlaylistThatIsSwitchedOffIsNotChecked()
        {
            rig = new AsoValidatorRig();
            AsoPlaylist list = rig.List(new AsoPlaylistEntry());
            Assert.IsNotEmpty(rig.Of("ASO0020"));
            list.gameObject.SetActive(false);
            Assert.IsEmpty(rig.Of("ASO0020"));
        }

        private static string[] Everything(AsoValidatorRig rig)
        {
            return rig.Scene.Scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Component>(true)).Select(part => AsoPlayerParts.PathOf(part) + " " + part.GetType().Name).OrderBy(name => name, StringComparer.Ordinal).ToArray();
        }

        private static IEnumerable<TestCaseData> Losses()
        {
            yield return new TestCaseData("ASO0001", (Action<AsoValidatorRig>)(rig => Drop(rig, "Prefs"))).SetName("ARestoredPartCanBeUndone(an object)");
            yield return new TestCaseData("ASO0001", (Action<AsoValidatorRig>)(rig => UdonSharpEditorUtility.DestroyImmediate(rig.Parts.Titles))).SetName("ARestoredPartCanBeUndone(a script)");
            yield return new TestCaseData("ASO0003", (Action<AsoValidatorRig>)(rig => Object.DestroyImmediate(rig.Parts.AVPro.GetComponent<VRCAVProVideoScreen>()))).SetName("ARestoredPartCanBeUndone(a component)");
        }

        [TestCaseSource(nameof(Losses))]
        public void ARestoredPartCanBeUndone(string code, Action<AsoValidatorRig> lose)
        {
            rig = new AsoValidatorRig();
            lose(rig);
            string[] before = Everything(rig);
            Undo.IncrementCurrentGroup();
            rig.Of(code)[0].Fix();
            Undo.FlushUndoRecordObjects();
            Assert.IsEmpty(rig.Of(code));
            Undo.PerformUndo();
            Assert.AreEqual(before, Everything(rig));
        }

        [Test]
        public void RestoringOnePlayerLeavesTheOtherAlone()
        {
            rig = new AsoValidatorRig();
            AsoConfig second = rig.Scene.Add();
            GameObject room = new GameObject("Room");
            foreach (AsoConfig config in new[] { rig.Config, second }) config.transform.SetParent(room.transform);
            PrefabUtility.SaveAsPrefabAssetAndConnect(room, AsoValidatorRig.Folder() + "/Room.prefab", InteractionMode.AutomatedAction);
            foreach (AsoConfig config in new[] { rig.Config, second }) Object.DestroyImmediate(config.transform.Find("Prefs").gameObject);
            rig.Of("ASO0001").Single(finding => finding.Player == rig.Config).Fix();
            Assert.IsNotNull(rig.Config.transform.Find("Prefs"));
            Assert.IsNull(second.transform.Find("Prefs"));
        }

        [Test]
        public void ARenamedContainerIsNotDoubled()
        {
            rig = new AsoValidatorRig();
            rig.Config.transform.Find("Backends").name = "My backends";
            rig.Of("ASO0001")[0].Fix();
            Assert.AreEqual(1, rig.Config.GetComponentsInChildren<AsoBackendUnity>(true).Length);
        }

        [TestCase(AsoAutoplay.None, 0)]
        [TestCase(AsoAutoplay.DefaultUrl, 2)]
        public void AStartLinkCountsOnlyWhenThePlayerStartsWithIt(AsoAutoplay autoplay, int findings)
        {
            rig = new AsoValidatorRig { Target = BuildTarget.Android };
            rig.Config.defaultUrl = new VRCUrl("http://vimeo.com/" + new string('1', 600));
            rig.Config.autoplay = autoplay;
            Assert.AreEqual(findings, rig.Check().Count(finding => finding.Severity == MessageType.Error));
        }

        [Test]
        public void ThePickedPlayerFeedsAudioLink()
        {
            rig = new AsoValidatorRig();
            AsoConfig second = rig.Scene.Add();
            AsoAudioLinkStandIn link = rig.AudioLink();
            rig.Of("ASO0040")[0].Fix();
            Claim(second, link);
            Assert.IsTrue(link.audioSource.transform.IsChildOf(rig.Config.transform));
            rig.Of("ASO0046").Single(finding => finding.Player == second).Fix();
            Assert.IsTrue(link.audioSource.transform.IsChildOf(second.transform), "it reads the speaker of the picked one");
            Assert.IsTrue(new AsoPlayerParts(second).Audio.claimsAudioLink);
            Assert.IsFalse(rig.Parts.Audio.claimsAudioLink);
            Assert.IsEmpty(rig.Of("ASO0046"));
        }

        [Test]
        public void APackageOfAnUnknownVersionIsAFindingAndTheOtherRulesGoOn()
        {
            rig = new AsoValidatorRig();
            Func<string, Type> known = AsoForeign.Find;
            AsoForeign.Find = name => name == AsoIntegrationSetup.AudioLink.Type ? typeof(AsoVrslPanelStandIn) : known(name);
            rig.Add<AsoVrslPanelStandIn>();
            AsoFinding found = rig.Of("ASO0040").Single();
            StringAssert.Contains("cannot work with this version", found.Message);
            Assert.IsNull(found.Fix);
            Assert.AreEqual(1, rig.Of("ASO0044").Length);
        }

        [Test]
        public void WhatReadsThePictureFollowsToANewTexture()
        {
            rig = new AsoValidatorRig();
            UnityEngine.UI.RawImage image = rig.Add<UnityEngine.UI.RawImage>();
            image.texture = AsoPlayerTextures.Output(rig.Config);
            Material poster = new Material(Shader.Find("Unlit/Texture")) { mainTexture = image.texture };
            rig.Add<MeshRenderer>().sharedMaterial = poster;
            AsoValidatorFixes.UseMipmaps(rig.Config);
            Assert.IsFalse(AsoPlayerTextures.IsPackaged(AsoPlayerTextures.Output(rig.Config)));
            Assert.AreEqual(AsoPlayerTextures.Output(rig.Config), image.texture);
            Assert.AreEqual(AsoPlayerTextures.Output(rig.Config), poster.mainTexture);
        }

        [Test]
        public void MergingSchedulersMovesTheReferences()
        {
            rig = new AsoValidatorRig();
            AsoLoadScheduler second = new GameObject("Second").AddUdonSharpComponent<AsoLoadScheduler>();
            rig.Parts.Player.scheduler = second;
            rig.Of("ASO0005")[0].Fix();
            Assert.IsTrue(second == null);
            Assert.AreSame(Object.FindObjectOfType<AsoLoadScheduler>(), rig.Parts.Player.scheduler);
        }

        [Test]
        public void ANewTextureStaysConnectedToTheLights()
        {
            rig = new AsoValidatorRig();
            AsoLtcgiControllerStandIn controller = Reflect(rig, AsoMipmaps.Off);
            rig.Of("ASO0042")[0].Fix();
            Assert.IsTrue(AsoPlayerTextures.Output(rig.Config).useMipMap);
            Assert.AreEqual(AsoPlayerTextures.Output(rig.Config), controller.VideoTexture);
        }

        [Test]
        public void ConnectingAudioLinkGivesItTheSpeaker()
        {
            rig = new AsoValidatorRig();
            AsoAudioLinkStandIn link = rig.AudioLink();
            rig.Of("ASO0040")[0].Fix();
            Assert.AreSame(link, rig.Parts.Audio.audioLink);
            Assert.IsNotNull(link.audioSource);
            Assert.IsFalse(link.autoSetMediaState);
        }

        [Test]
        public void ManyBadLinksAreOneFinding()
        {
            rig = new AsoValidatorRig();
            AsoPlaylist list = rig.List(Enumerable.Range(0, 30).Select(row => row % 2 == 0 ? new AsoPlaylistEntry() : AsoValidatorRig.Entry("https://vimeo.com/1")).ToArray());
            AsoFinding[] found = rig.Of("ASO0020");
            Assert.AreEqual(1, found.Length);
            StringAssert.StartsWith("Videos 1, 3, 5, 7, 9, 11, 13, 15 and 7 more", found[0].Message);
            Assert.AreSame(list, found[0].Target);
            found[0].Fix();
            Assert.AreSame(list.gameObject, Selection.activeGameObject);
        }

        [Test]
        public void TheLargestCoreFitsWithEveryLinkAtItsLimit()
        {
            rig = new AsoValidatorRig();
            rig.Config.maxUrlLength = 1024;
            rig.Config.maxSubtitleUrlLength = 256;
            Assert.LessOrEqual(AsoValidatorRules.CoreBytes(rig.Config), AsoK.CORE_BUDGET);
        }

        [Test]
        public void AFontIsMadeOfTheMissingLetters()
        {
            rig = new AsoValidatorRig();
            string letter = char.ConvertFromUtf32(0x3D1);
            Subtitle(rig, Cues + "ok " + letter + "\n");
            TMP_Text[] texts = AsoBakeText.SubtitleTexts(rig.Parts, rig.Config.GetComponentsInChildren<AsoScreen>(true), rig.Config.GetComponentsInChildren<AsoOverlay>(true)).ToArray();
            Assert.AreEqual(1, rig.Of("ASO0052").Length);
            Font source = AsoValidatorRig.Import<Font>("Source.ttf", File.ReadAllBytes(EditorApplication.applicationContentsPath + "/Resources/Fonts/RobotoMono-Regular.ttf"));
            Material outline = texts[0].fontSharedMaterial;

            AsoValidatorFont.Result made = AsoValidatorFont.Make(texts, new[] { 0x3D1, 0x1200 }, source);

            Assert.AreEqual(new[] { 0x1200 }, made.Left);
            Assert.AreEqual(256, made.Size);
            Assert.IsEmpty(rig.Of("ASO0052").Select(finding => finding.Message));
            Assert.IsFalse(AsoPlayerTextures.IsPackaged(texts[0].font));
            Assert.AreSame(outline, texts[0].fontSharedMaterial, "the outline is kept");
            Assert.AreEqual(AtlasPopulationMode.Static, made.Font.atlasPopulationMode);
            Assert.IsNotNull(made.Font.atlasTexture);
            Assert.IsNotNull(made.Font.material);
        }

        [Test]
        public void ASecondFontOfLettersKeepsTheFirst()
        {
            rig = new AsoValidatorRig();
            TMP_Text[] texts = AsoBakeText.SubtitleTexts(rig.Parts, rig.Config.GetComponentsInChildren<AsoScreen>(true), new AsoOverlay[0]).ToArray();
            Font source = AsoValidatorRig.Import<Font>("Source.ttf", File.ReadAllBytes(EditorApplication.applicationContentsPath + "/Resources/Fonts/RobotoMono-Regular.ttf"));
            string first = AssetDatabase.GetAssetPath(AsoValidatorFont.Make(texts, new[] { 0x3D1 }, source).Font), id = AssetDatabase.AssetPathToGUID(first);
            TMP_FontAsset second = AsoValidatorFont.Make(texts, new[] { 0x3D6 }, source).Font;
            Assert.That(second.characterTable.Select(character => character.unicode), Is.EquivalentTo(new uint[] { 0x3D1, 0x3D6 }));
            // Fonts of other scenes may refer to it.
            Assert.AreEqual(id, AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(second)));
            Assert.AreEqual(2, AssetDatabase.LoadAllAssetsAtPath(first).Count(part => !(part is TMP_FontAsset)), "no parts of the earlier one");
            Assert.AreEqual(1, texts[0].font.fallbackFontAssetTable.Count(font => font != null && font.name.StartsWith(AsoValidatorFont.LettersName)));
        }
    }
}
