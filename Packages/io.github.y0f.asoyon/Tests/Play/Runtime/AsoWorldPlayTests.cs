using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Asoyon.Core;
using Asoyon.Editor;
using NUnit.Framework;
using TMPro;
using UdonSharp;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.Udon;
using Object = UnityEngine.Object;

namespace Asoyon.Tests
{
    // The packaged prefab, placed by the setup command, baked on Play and run as compiled programs. Only the video component is a
    // stand-in. An error in the log, such as a stopped program, fails the test.
    public partial class AsoWorldPlayTests
    {
        private const string StandIn = "Stand-in";
        private const string CueFile = "Assets/AsoWorldPlayTests.txt";
        private const string BadCueFile = "Assets/AsoWorldPlayTestsBad.txt";
        private const string InPlay = "Asoyon.AsoWorldPlayTests.inPlay";
        private const string Before = "Asoyon.AsoWorldPlayTests.before";
        private const string FIRST = "https://example.com/first.mp4";
        private const string SECOND = "https://example.com/second.mp4";

        private static readonly Color Mint = new Color32(0x7f, 0xe0, 0xc0, 0xff);

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (EditorApplication.isPlaying) yield return new ExitPlayMode();
            SessionState.EraseBool(InPlay);
            AsoShellRig.RestoreScene();
            AssetDatabase.DeleteAsset(CueFile);
            AssetDatabase.DeleteAsset(BadCueFile);
            AssetDatabase.DeleteAsset(AsoPlayerTextures.DataFolder + "/Untitled");
            if (AssetDatabase.IsValidFolder(AsoPlayerTextures.DataFolder) && AssetDatabase.FindAssets("", new[] { AsoPlayerTextures.DataFolder }).Length == 0)
            {
                AssetDatabase.DeleteAsset(AsoPlayerTextures.DataFolder);
            }
        }

        // The test project has no TextMeshPro settings; a world project gets them with its first text.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void BeforeTheSceneStarts()
        {
            if (SessionState.GetBool(InPlay, false)) AsoUiText.Ensure();
        }

        // Must run after the bake and before UdonSharp fills the programs.
        private sealed class StandInProcessor : IProcessSceneWithReport
        {
            public int callbackOrder => -999;

            public void OnProcessScene(Scene scene, BuildReport report)
            {
                foreach (AsoBackendSim sim in AsoSceneProcessor.InScene<AsoBackendSim>(scene).Where(sim => sim.name == StandIn))
                {
                    sim.player = sim.transform.parent.GetComponentInChildren<AsoPlayer>(true);
                    sim.player.backends = sim.player.backends.Select(backend => backend.kind == sim.kind ? sim : backend).ToArray();
                }
            }
        }

        private static AsoConfig Add(string prefab, string name)
        {
            AsoConfig config = AsoMenuSetup.Create(prefab, null).GetComponent<AsoConfig>();
            config.name = name;
            // Stops waiting for a shared state sooner than the default five seconds; no other client exists here.
            config.timing.settleFallback = 0.5;
            // A new scope, so that nothing an earlier run stored is read.
            config.persistenceScope = Guid.NewGuid().ToString("N").Substring(0, 8);
            StandInFor(config, AsoK.BACKEND_UNITY);
            return config;
        }

        private static AsoBackendSim StandInFor(AsoConfig config, int kind)
        {
            GameObject child = new GameObject(StandIn);
            child.transform.SetParent(config.transform);
            AsoBackendSim sim = child.AddUdonSharpComponent<AsoBackendSim>();
            sim.kind = kind;
            sim.loadDelay = 0.2f;
            sim.texture = AssetDatabase.LoadAssetAtPath<Texture>(AsoAssets.StateTextures[AsoK.TEX_STANDBY]);
            return sim;
        }

        // A player in play mode, accessed only through its compiled programs.
        private sealed class Running
        {
            public readonly GameObject Root;
            public readonly UdonBehaviour Player, Panel, Backend;

            public Running(string name)
            {
                Root = SceneManager.GetActiveScene().GetRootGameObjects().Single(o => o.name == name);
                Player = Program<AsoPlayer>();
                Panel = UdonSharpEditorUtility.GetBackingUdonBehaviour(Root.GetComponentsInChildren<AsoUI>(true).Single(ui => ui.name == "Controls"));
                Backend = Program<AsoBackendSim>();
            }

            private UdonBehaviour Program<T>() where T : UdonSharpBehaviour
            {
                return UdonSharpEditorUtility.GetBackingUdonBehaviour(Root.GetComponentInChildren<T>(true));
            }

            public object Of<T>(string method, params object[] args) where T : UdonSharpBehaviour
            {
                return AsoUdonCall.Call(Program<T>(), typeof(T), method, args);
            }

            public object Get<T>(string field) where T : UdonSharpBehaviour
            {
                return Program<T>().GetProgramVariable(field);
            }

            public object[] Bag => (object[])Player.GetProgramVariable("_bag");
            public bool Plays => Bag != null && I(AsoK.I_LOCAL) == AsoK.L_PLAYING && (bool)Backend.GetProgramVariable("playing");
            public string Url => ((VRCUrl[])Bag[AsoK.BAG_U])[AsoK.U_MAIN].Get();
            public int Loads => (int)Backend.GetProgramVariable("loadCount");
            public int Layout => (int)Panel.GetProgramVariable("slot");
            public string Title => Text(AsoUI.T_TITLE);

            public int I(int index)
            {
                return ((int[])Bag[AsoK.BAG_I])[index];
            }

            public object Ask(string method, params object[] args)
            {
                return AsoUdonCall.Call(Player, typeof(AsoPlayer), method, args);
            }

            public string Text(int id)
            {
                return ((TextMeshProUGUI[])Panel.GetProgramVariable("texts"))[Layout * AsoUI.T_COUNT + id].text;
            }

            // The row that plays now is bold.
            private static string Name(AsoUIRow row)
            {
                return row.title.text.Replace("<font-weight=600>", "");
            }

            // The titles of the visible rows.
            public string[] Rows()
            {
                return Root.GetComponentsInChildren<AsoUIRow>().Where(row => row.title.isActiveAndEnabled).Select(Name).ToArray();
            }

            public Button Key(int key)
            {
                return ((Button[])Panel.GetProgramVariable("keyButton"))[Layout * AsoUI.K_COUNT + key];
            }

            public void Press(int key)
            {
                Button button = Key(key);
                Assert.IsTrue(button.isActiveAndEnabled && button.interactable, "key " + key + " can be pressed");
                button.onClick.Invoke();
            }

            public void PressRow(string title)
            {
                AsoUIRow row = Root.GetComponentsInChildren<AsoUIRow>().First(r => r.title.isActiveAndEnabled && Name(r) == title);
                row.GetComponentInChildren<Button>().onClick.Invoke();
            }

            public void Show(int page)
            {
                AsoUdonCall.Call(Panel, typeof(AsoUI), "_ShowPage", page);
            }

            public IEnumerator Playing(string url)
            {
                yield return Until(() => Plays && Url == url, 20, Root.name + " plays " + url);
            }
        }

        private static IEnumerator Until(Func<bool> done, double seconds, string what)
        {
            return AsoShellRig.Until(done, seconds, what);
        }

        private static string Said(string code, string key)
        {
            string[][] table = AsoLocFiles.LoadTable(AsoLocFiles.LocalizationPath, out string[] codes, out _, out _);
            return table[Array.IndexOf(codes, code)][Array.IndexOf(AsoStr.Keys, key)];
        }

        [UnityTest]
        [Timeout(240000)]
        public IEnumerator AnEveningWithThePlayer()
        {
            AsoShellRig.NewScene();
            File.WriteAllText(CueFile, "WEBVTT\n\n00:00.000 --> 00:58.000\nRabbits &amp; butterflies\n");
            File.WriteAllText(BadCueFile, "<!DOCTYPE html><p>Sign in</p>");
            AssetDatabase.ImportAsset(CueFile);
            AssetDatabase.ImportAsset(BadCueFile);
            AsoConfig config = Add(AsoMenuSetup.Preset("With Playlist"), "Player");
            config.theme.accent = Mint;
            config.subtitlesDefaultOn = true;
            AsoPlaylist films = config.GetComponentInChildren<AsoPlaylist>(true);
            films.entries[0].subtitles = Subtitles("en", CueFile);
            films.entries[1].subtitles = Subtitles("de", BadCueFile);
            SessionState.SetBool(InPlay, true);
            yield return new EnterPlayMode();
            yield return AnEveningWithThePlayerInPlay();
        }

        private static AsoPlaylistSubtitle[] Subtitles(string language, string path)
        {
            return new[] { new AsoPlaylistSubtitle { lang = language, file = AssetDatabase.LoadAssetAtPath<TextAsset>(path) } };
        }

        private static IEnumerator AnEveningWithThePlayerInPlay()
        {
            LogAssert.Expect(LogType.Log, new Regex(@"I SUB\.LOAD t=\d+ p=Player media=\d+ lang=en cues=1$"));
            LogAssert.Expect(LogType.Log, new Regex(@"W SUB\.ERROR t=\d+ p=Player media=\d+ lang=de error=-?\d+$"));
            Running a = new Running("Player");

            yield return Until(() => a.Plays, 20, "the playlist starts");
            Assert.AreEqual(1, a.Loads);
            yield return Until(() => a.Title == "Big Buck Bunny", 5, "the panel names the film: " + a.Title);
            Assert.AreEqual(AsoUI.LAYOUT_DESKTOP, a.Layout);

            Assert.AreEqual((Color32)Mint, (Color32)((Color[])a.Panel.GetProgramVariable("palette"))[AsoUI.PAL_ACCENT]);
            Graphic[] painted = a.Root.GetComponentsInChildren<Graphic>(true);
            Assert.IsTrue(painted.Any(graphic => AsoPalette.Same(graphic.color, Mint)));

            TMP_Text line = a.Root.transform.Find("Screen/Subtitle Overlay/Text").GetComponent<TMP_Text>();
            yield return Until(() => line.text == "Rabbits & butterflies", 10, "the cue is on the screen: " + line.text);
            a.Press(AsoUI.K_SUBTITLES);
            yield return Until(() => line.text == "", 2, "subtitles off");
            a.Press(AsoUI.K_SUBTITLES);
            yield return Until(() => line.text != "", 5, "subtitles on again");

            a.Press(AsoUI.K_PLAY);
            yield return Until(() => !a.Plays && (a.I(AsoK.I_FLAGS) & AsoK.F_PAUSED) != 0, 5, "paused");
            yield return Until(() => a.Text(AsoUI.T_STATUS) == Said("en", "ui.state.paused"), 5, "the panel says so");
            a.Press(AsoUI.K_PLAY);
            yield return Until(() => a.Plays, 5, "plays again");
            Assert.AreEqual(1, a.Loads, "a pause loads nothing");
            a.Press(AsoUI.K_MUTE);
            Assert.AreEqual(true, a.Get<AsoAudio>(nameof(AsoAudio.Muted)));
            a.Press(AsoUI.K_MUTE);

            a.Press(AsoUI.K_LIST);
            a.Panel.SendCustomEvent("_UI_Tab1");
            yield return Until(() => a.Rows().SequenceEqual(new[] { "Blender films" }), 5, "the playlists");
            a.PressRow("Blender films");
            yield return Until(() => a.Rows().SequenceEqual(new[] { "Big Buck Bunny", "Sintel", "Tears of Steel" }), 5, "the films");
            Assert.Greater((int)a.Ask("Enqueue", new VRCUrl(FIRST), VRCUrl.Empty, "First guest", 0), 0);
            Assert.Greater((int)a.Ask("Enqueue", new VRCUrl(SECOND), VRCUrl.Empty, "Second guest", 0), 0);
            a.Show(AsoUI.PG_QUEUE);
            yield return Until(() => a.Rows().SequenceEqual(new[] { "First guest", "Second guest" }), 15, "the queue");
            a.Press(AsoUI.K_NEXT);
            yield return a.Playing(FIRST);
            yield return Until(() => a.Title == "First guest", 5, "the title follows");
            Assert.AreEqual(2, a.Loads);
            yield return Until(() => line.text == "", 2, "no cue of the film before it");
            a.Show(AsoUI.PG_HISTORY);
            yield return Until(() => a.Rows().Contains("Big Buck Bunny"), 5, "the history");

            a.Show(AsoUI.PG_LANGUAGE);
            yield return Until(() => a.Rows().Contains("Deutsch"), 5, "the languages");
            a.PressRow("Deutsch");
            a.Show(AsoUI.PG_QUEUE);
            yield return Until(() => a.Root.GetComponentsInChildren<TextMeshProUGUI>().Any(text => text.text.EndsWith(Said("de", "ui.queue"), StringComparison.Ordinal)), 5, "German tabs");
            Assert.AreNotEqual(Said("en", "ui.queue"), Said("de", "ui.queue"));

            a.Panel.SendCustomEvent("_UI_Fullscreen");
            Assert.AreEqual(true, a.Of<AsoOverlay>("get_Fullscreen"));
            TMP_Text message = a.Root.transform.Find("Controls/Overlay/Subtitles/Messages/Line").GetComponent<TMP_Text>();
            StringAssert.StartsWith("F8 / Esc", message.text);
            StringAssert.EndsWith(Said("de", "ui.fullscreen.exit"), message.text);
            yield return Until(() => !message.gameObject.activeSelf, 5, "the message goes away");
            a.Panel.SendCustomEvent("_UI_Fullscreen");

            // After the queue the playlist continues where it was; a file that is not a subtitle gives an error.
            a.Press(AsoUI.K_NEXT);
            yield return a.Playing(SECOND);
            a.Press(AsoUI.K_NEXT);
            yield return Until(() => a.Plays && a.Title == "Sintel", 20, "the next film");
            string notice = "<font-weight=600>" + Said("de", "subtitles.notice.empty");
            yield return Until(() => a.Text(AsoUI.T_STATUS) == notice, 10, notice);
        }

        [UnityTest]
        [Timeout(240000)]
        public IEnumerator TheControlsAndTheSoundGoWithAPickupScreen()
        {
            AsoShellRig.NewScene();
            Add(AsoMenuSetup.Preset("Pickup Screen"), "Player");
            SessionState.SetBool(InPlay, true);
            yield return new EnterPlayMode();
            yield return CarriedAway();
        }

        private static IEnumerator CarriedAway()
        {
            Transform player = new Running("Player").Root.transform;
            Transform screen = player.Find("Screen");
            Transform[] parts = new[] { "Controls", "Audio/Left", "Audio/Right", "Audio/Center" }.Select(player.Find).ToArray();
            Vector3[] places = parts.Select(part => Seen(screen, part)).ToArray();
            screen.SetPositionAndRotation(new Vector3(4f, 0.8f, -3f), Quaternion.Euler(20f, 130f, 10f));
            yield return Until(() => parts.Select((part, i) => Vector3.Distance(places[i], Seen(screen, part))).Max() < 0.001f, 5, "the parts follow");
            Assert.AreEqual(0f, Quaternion.Angle(screen.rotation, parts[0].rotation), 0.1f, "the controls turn with it");
        }

        private static Vector3 Seen(Transform screen, Transform part)
        {
            return Quaternion.Inverse(screen.rotation) * (part.position - screen.position);
        }

        [UnityTest]
        [Timeout(240000)]
        public IEnumerator PlayModeLeavesTheTexturesOfTheProjectAlone()
        {
            AsoShellRig.NewScene();
            Add(AsoMenuSetup.PrefabPath, "Player");
            SessionState.SetString(Before, Textures());
            SessionState.SetBool(InPlay, true);
            yield return new EnterPlayMode();
            yield return Changed();
            yield return new ExitPlayMode();
            Assert.AreEqual(SessionState.GetString(Before, ""), Textures());
        }

        private static string Textures()
        {
            AsoConfig config = Object.FindObjectOfType<AsoConfig>();
            return string.Join("\n", AsoPlayerTextures.Textures(config).Select(asset => EditorJsonUtility.ToJson(asset)));
        }

        private static IEnumerator Changed()
        {
            Running a = new Running("Player");
            yield return Until(() => a.Ask("PlayUrl", new VRCUrl(FIRST), VRCUrl.Empty) is int id && id > 0, 15, "requests are taken");
            yield return a.Playing(FIRST);
            Texture video = (Texture)a.Ask("get_VideoTexture");
            StringAssert.DoesNotContain(EditorJsonUtility.ToJson(video), SessionState.GetString(Before, ""), "the world changed the texture");
        }

        [UnityTest]
        [Timeout(240000)]
        public IEnumerator TwoPlayersInOneSceneKeepApart()
        {
            AsoShellRig.NewScene();
            Add(AsoMenuSetup.PrefabPath, "Left");
            Add(AsoMenuSetup.PrefabPath, "Right").transform.position = new Vector3(8f, 0f, 0f);
            SessionState.SetBool(InPlay, true);
            yield return new EnterPlayMode();
            yield return TwoPlayersInOneSceneKeepApartInPlay();
        }

        private static IEnumerator TwoPlayersInOneSceneKeepApartInPlay()
        {
            Running left = new Running("Left"), right = new Running("Right");
            yield return Until(() => left.Title == "Nothing playing" && right.Title == "Nothing playing", 10, "both panels are up");
            Assert.AreEqual(1, Object.FindObjectsOfType<AsoLoadScheduler>().Length);
            Assert.AreSame(left.Player.GetProgramVariable("scheduler"), right.Player.GetProgramVariable("scheduler"));
            yield return Until(() => (int)left.Ask("PlayUrl", new VRCUrl(FIRST), VRCUrl.Empty) > 0, 15, "the left one takes requests");
            yield return left.Playing(FIRST);
            Assert.AreEqual(0, right.Loads);
            Assert.AreEqual("Nothing playing", right.Title);

            Assert.Greater((int)right.Ask("PlayUrl", new VRCUrl(SECOND), VRCUrl.Empty), 0);
            yield return right.Playing(SECOND);
            yield return Until(() => left.Title == "example.com/first.mp4" && right.Title == "example.com/second.mp4", 5, left.Title + " and " + right.Title);

            right.Press(AsoUI.K_PLAY);
            yield return Until(() => !right.Plays, 5, "the right one is paused");
            Assert.IsTrue(left.Plays);
            Assert.AreEqual(FIRST, left.Url);
            object loud = left.Get<AsoAudio>(nameof(AsoAudio.Volume));
            right.Of<AsoAudio>("_SetVolume", 0.1f);
            Assert.AreEqual(0.1f, right.Get<AsoAudio>(nameof(AsoAudio.Volume)));
            Assert.AreEqual(loud, left.Get<AsoAudio>(nameof(AsoAudio.Volume)));

            bool Fullscreen(Running one) => (bool)one.Of<AsoOverlay>("get_Fullscreen");
            for (int press = 0; press < 2; press++)
            {
                foreach (Running one in new[] { left, right }) one.Of<AsoShortcuts>("_Press", KeyCode.F8);
                Assert.AreEqual(press == 0, Fullscreen(left) != Fullscreen(right), "one player answers");
                yield return null;
            }

            List<Texture> pictures = new[] { left, right }.Select(one => (Texture)one.Ask("get_VideoTexture")).ToList();
            Assert.IsNotNull(pictures[0]);
            Assert.AreNotSame(pictures[0], pictures[1], "each draws into its own texture");
        }
    }
}
