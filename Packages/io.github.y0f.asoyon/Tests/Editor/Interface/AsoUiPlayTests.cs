using System;
using System.Collections;
using System.Linq;
using Asoyon.Editor;
using NUnit.Framework;
using TMPro;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using VRC.SDK3.Components;
using VRC.SDKBase;
using VRC.Udon;

namespace Asoyon.Tests
{
    // Runs the panel as compiled Udon programs. An exception in a program logs an error, which fails the test.
    // Entering play mode reloads the domain, so the objects are found again by name.
    public class AsoUiPlayTests
    {
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (EditorApplication.isPlaying) yield return new ExitPlayMode();
        }

        private static void Build()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject host = new GameObject("Player");
            AsoPlayer player = host.AddUdonSharpComponent<AsoPlayer>();
            player.queueStore = Add<AsoQueueStore>("Queue");
            player.historyStore = Add<AsoHistoryStore>("History");
            AsoContent content = player.content = Add<AsoContent>("Content");
            Fill(content);
            player.subtitles = Add<AsoSubtitles>("Subtitles");
            player.diagnostics = Add<AsoDiagnostics>("Diagnostics");
            player.cfgTrustedHosts = new string[0];
            AsoPrefs prefs = player.prefs = Add<AsoPrefs>("Prefs");
            AsoStrings strings = Add<AsoStrings>("Strings");
            strings.table = AsoLocFiles.LoadTable(AsoLocFiles.LocalizationPath, out strings.codes, out strings.names, out strings.draft);
            strings.prefs = prefs;

            GameObject controls = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(AsoUiBuilder.ControlsPath));
            controls.name = "Controls";
            AsoUI ui = controls.GetComponent<AsoUI>();
            ui.player = player;
            ui.strings = strings;
            AsoLocalizedText[] texts = controls.GetComponentsInChildren<AsoLocalizedText>(true);
            ui.locTargets = texts.Select(t => t.GetComponent<TMP_Text>()).ToArray();
            ui.locKeys = texts.Select(t => Array.IndexOf(AsoStr.Keys, t.key)).ToArray();
            ui.locArgs = texts.Select(t => t.formatArgument).ToArray();
            ui.overlay.player = player;
            AsoShortcuts keys = controls.GetComponentInChildren<AsoShortcuts>(true);
            keys.player = player;
            strings.subscribers = new UdonSharp.UdonSharpBehaviour[] { ui };
            foreach (UdonSharp.UdonSharpBehaviour one in new UdonSharp.UdonSharpBehaviour[] { player, content, strings, ui, ui.overlay, keys }) UdonSharpEditorUtility.CopyProxyToUdon(one);
        }

        // One long playlist.
        private static void Fill(AsoContent content)
        {
            const int tracks = 5000;
            content.listName = new[] { "Long" };
            content.listStart = new[] { 0, tracks };
            content.trackMain = Enumerable.Range(1, tracks).Select(i => new VRCUrl("https://clips.example/" + i + ".mp4")).ToArray();
            content.trackAlt = Enumerable.Repeat(VRCUrl.Empty, tracks).ToArray();
            content.trackTitle = Enumerable.Range(1, tracks).Select(i => "Track " + i).ToArray();
            content.trackFlags = new byte[tracks];
            content.variantStart = new int[tracks + 1];
            content.variantUrl = new VRCUrl[0];
            content.variantRule = new int[0];
            content.subStart = new int[tracks + 1];
            content.subLang = new string[0];
            content.subLabel = new string[0];
            content.subAsset = new TextAsset[0];
            content.subUrl = new VRCUrl[0];
        }

        private static T Add<T>(string name) where T : UdonSharp.UdonSharpBehaviour
        {
            return new GameObject(name).AddUdonSharpComponent<T>();
        }

        // The world stays inactive until there is a local player, so the programs start after it.
        private static void Sleep()
        {
            GameObject world = new GameObject("World");
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects()) if (root != world) root.transform.SetParent(world.transform);
            world.SetActive(false);
            GameObject spawn = new GameObject("Spawn");
            spawn.AddComponent<VRCSceneDescriptor>().spawns = new[] { spawn.transform };
        }

        private static IEnumerator Wake()
        {
            AsoUiText.Ensure();
            float deadline = Time.realtimeSinceStartup + 20f;
            while (!Utilities.IsValid(Networking.LocalPlayer))
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, "ClientSim did not start");
                yield return null;
            }
            SceneManager.GetActiveScene().GetRootGameObjects().Single(o => o.name == "World").SetActive(true);
        }

        // The editor may step a test more often than the game draws a frame.
        private static IEnumerator Frames(int count)
        {
            int last = Time.frameCount + count;
            while (Time.frameCount < last) yield return null;
        }

        private static UdonBehaviour Program<T>(string name) where T : UdonSharp.UdonSharpBehaviour
        {
            return UdonSharpEditorUtility.GetBackingUdonBehaviour(GameObject.Find("World/" + name).GetComponent<T>());
        }

        private static void Call(UdonBehaviour ui, string method, params object[] args)
        {
            AsoUdonCall.Call(ui, typeof(AsoUI), method, args);
        }

        private static string Text(UdonBehaviour ui, int layout, int id)
        {
            return ((TextMeshProUGUI[])ui.GetProgramVariable("texts"))[layout * AsoUI.T_COUNT + id].text;
        }

        [UnityTest]
        public IEnumerator EveryLayoutPageAndSettingRunsInUdon()
        {
            AsoUiText.Ensure();
            Build();
            Sleep();
            yield return new EnterPlayMode();
            yield return Wake();
            yield return Frames(5);
            UdonBehaviour ui = Program<AsoUI>("Controls");
            Assert.AreEqual("Nothing playing", Text(ui, AsoUI.LAYOUT_DESKTOP, AsoUI.T_TITLE));

            for (int layout = 0; layout < AsoUI.LAYOUT_COUNT; layout++)
            {
                Call(ui, "_Activate", layout);
                Assert.AreEqual(layout, ui.GetProgramVariable("slot"));
                for (int page = AsoUI.PG_QUEUE; page <= AsoUI.PG_ADD_LINK; page++)
                {
                    Call(ui, "_ShowPage", page);
                    Assert.AreEqual(page, ui.GetProgramVariable("page"));
                    yield return Frames(2);
                    Assert.IsTrue(ui.enabled, "layout " + layout + ", page " + page);
                }
            }

            foreach (string press in new[]
            {
                "_UI_Tab0", "_UI_Settings", "_UI_BrightnessMinus", "_UI_OffsetPlus", "_UI_ResolutionPlus", "_UI_BackendPlus", "_UI_UrlPlus", "_UI_SubSizePlus", "_UI_Follow", "_UI_Latency", "_UI_Attach",
                "_UI_Tracks", "_UI_SubPage", "_UI_SubLanguagePlus", "_UI_SubAdd", "_UI_Back", "_UI_Language", "_UI_ScrollPick", "_UI_Back", "_UI_AddLink", "_UI_LinkChanged", "_UI_LinkPlay", "_UI_FocusAlternate", "_UI_Blur", "_UI_Close",
                "_UI_Clear", "_UI_Play", "_UI_Next", "_UI_Repeat", "_UI_AB", "_UI_Speed", "_UI_SpeedPlus", "_UI_SpeedRelease", "_UI_Lock", "_UI_Reload", "_UI_Fullscreen", "_Tick",
                "_UI_TipReload", "_UI_TipOff", "_UI_SeekDown", "_UI_SeekUp", "_UI_SkipBack", "_UI_SkipAhead", "_SkipSend", "_UI_RowNext", "_UI_VolumeDown", "_UI_Mute", "_RefusalOver", "_SpeedSend", "_SpeedIdle",
            })
            {
                ui.SendCustomEvent(press);
                yield return null;
                Assert.IsTrue(ui.enabled, press);
            }

            ui.SendCustomEvent("_UI_FocusMain");
            Assert.AreEqual(AsoUI.F_MAIN, ui.GetProgramVariable("focused"));
            ui.gameObject.SetActive(false);
            Assert.AreEqual(-1, ui.GetProgramVariable("focused"), "a disabled panel holds no field");
            ui.gameObject.SetActive(true);
            yield return Frames(2);
            Assert.IsTrue(ui.enabled);
        }

        private static string FirstRow()
        {
            return GameObject.Find("World/Controls").GetComponentsInChildren<AsoUIRow>().Where(r => r.title.isActiveAndEnabled)
                .OrderByDescending(r => ((RectTransform)r.transform).anchoredPosition.y).First().title.text;
        }

        [UnityTest]
        public IEnumerator ALongPlaylistKeepsItsPlaceInUdon()
        {
            AsoUiText.Ensure();
            Build();
            Sleep();
            yield return new EnterPlayMode();
            yield return Wake();
            yield return Frames(5);
            UdonBehaviour ui = Program<AsoUI>("Controls");
            Call(ui, "_Activate", AsoUI.LAYOUT_VR);
            Call(ui, "_ShowPage", AsoUI.PG_PLAYLISTS);
            yield return Frames(3);
            Call(ui, "_PressRow", AsoUI.ROW_PLAYLIST, 0);
            yield return Frames(3);
            Assert.AreEqual("Track 1", FirstRow());
            ui.SendCustomEvent("_UI_PageDown");
            yield return Frames(3);
            Assert.AreEqual("Track 7", FirstRow());
            foreach (string press in new[] { "_UI_Settings", "_UI_Close" })
            {
                ui.SendCustomEvent(press);
                yield return Frames(3);
            }
            Assert.AreEqual("Track 7", FirstRow());
            Call(ui, "_PressRow", AsoUI.ROW_TRACK, 9);
            foreach (string press in new[] { "_UI_TrackAdd", "_UI_PageUp", "_UI_HistoryAdd" })
            {
                ui.SendCustomEvent(press);
                yield return Frames(3);
                Assert.IsTrue(ui.enabled, press);
            }
            Assert.AreEqual("Track 1", FirstRow());
        }

        // Typing goes through the event of the field, as in the world.
        [UnityTest]
        public IEnumerator ALongPlaylistIsSearchedInUdon()
        {
            AsoUiText.Ensure();
            Build();
            Sleep();
            yield return new EnterPlayMode();
            yield return Wake();
            yield return Frames(5);
            UdonBehaviour ui = Program<AsoUI>("Controls");
            Call(ui, "_Activate", AsoUI.LAYOUT_VR);
            Call(ui, "_ShowPage", AsoUI.PG_PLAYLISTS);
            yield return Frames(3);
            Call(ui, "_PressRow", AsoUI.ROW_PLAYLIST, 0);
            yield return Frames(3);
            InputField field = ((InputField[])ui.GetProgramVariable("searchField"))[AsoUI.LAYOUT_VR];
            Assert.IsTrue(field.isActiveAndEnabled);
            field.text = "4998 TRACK";
            Assert.Less((int)ui.GetProgramVariable("trackSearched"), 5000, "not in one frame");
            yield return Frames(5000 / AsoUI.SEARCH_SLICE + 3);
            Assert.AreEqual("Track 4998", FirstRow());
            Call(ui, "_PressRow", AsoUI.ROW_TRACK, 0);
            Assert.AreEqual(4997, ui.GetProgramVariable("selectedTrack"));
            field.text = "nowhere";
            yield return Frames(5000 / AsoUI.SEARCH_SLICE + 3);
            Assert.IsTrue(((GameObject[])ui.GetProgramVariable("searchNone"))[AsoUI.LAYOUT_VR].activeInHierarchy);
            field.text = "";
            yield return Frames(3);
            Assert.AreEqual("Track 1", FirstRow());
            // Clearing the field raises its event in the middle of the change of layout.
            field.text = "4998";
            Call(ui, "_Activate", AsoUI.LAYOUT_MOBILE);
            Call(ui, "_ShowPage", AsoUI.PG_PLAYLIST);
            yield return Frames(3);
            Assert.AreEqual("", field.text);
            Assert.AreEqual("Track 1", FirstRow());
            Assert.IsTrue(ui.enabled);
        }

        [UnityTest]
        public IEnumerator ATypedLinkIsJudgedInUdon()
        {
            AsoUiText.Ensure();
            Build();
            Sleep();
            yield return new EnterPlayMode();
            yield return Wake();
            yield return Frames(5);
            UdonBehaviour ui = Program<AsoUI>("Controls");
            VRCUrlInputField field = ((VRCUrlInputField[])ui.GetProgramVariable("field"))[AsoUI.F_MAIN];
            Call(ui, "_ShowPage", AsoUI.PG_QUEUE);
            field.SetUrl(new VRCUrl("youtu.be/abc"));
            ui.SendCustomEvent("_UI_LinkChanged");
            yield return Frames(2);
            Assert.AreEqual("<font-weight=600>The link has to start with https://", Text(ui, AsoUI.LAYOUT_DESKTOP, AsoUI.T_LINK_ERROR));
            Assert.AreEqual(false, ui.GetProgramVariable("linkLive"));
            field.SetUrl(new VRCUrl("https://www.twitch.tv/someone"));
            ui.SendCustomEvent("_UI_LinkChanged");
            yield return Frames(2);
            Assert.AreEqual(true, ui.GetProgramVariable("linkLive"));
            Assert.IsTrue(ui.enabled);
        }

        [UnityTest]
        public IEnumerator ALanguageOfTheListIsDrawnByThePanel()
        {
            AsoUiText.Ensure();
            Build();
            Sleep();
            yield return new EnterPlayMode();
            yield return Wake();
            yield return Frames(5);
            UdonBehaviour ui = Program<AsoUI>("Controls");
            UdonBehaviour strings = Program<AsoStrings>("Strings");
            string[] codes = (string[])strings.GetProgramVariable("codes");
            Call(ui, "_ShowPage", AsoUI.PG_LANGUAGE);
            yield return Frames(2);
            // After Automatic and the heading of the drafts.
            Call(ui, "_PressRow", AsoUI.ROW_LANGUAGE, Array.IndexOf(codes, "de") + 2);
            yield return Frames(3);
            Assert.AreEqual("Es läuft nichts", Text(ui, AsoUI.LAYOUT_DESKTOP, AsoUI.T_TITLE));
        }

        [UnityTest]
        public IEnumerator TheOfferedLanguageIsDrawnAndChosen()
        {
            AsoUiText.Ensure();
            Build();
            AsoStrings baked = GameObject.Find("Strings").GetComponent<AsoStrings>();
            // Without settings there is no earlier choice to wait for.
            baked.prefs = null;
            UdonSharpEditorUtility.CopyProxyToUdon(baked);
            Sleep();
            yield return new EnterPlayMode();
            yield return Wake();
            yield return Frames(5);
            UdonBehaviour ui = Program<AsoUI>("Controls");
            GameObject key = ((RectTransform[])ui.GetProgramVariable("offerKey"))[AsoUI.LAYOUT_DESKTOP].gameObject;
            Program<AsoStrings>("Strings").RunEvent("_onLanguageChanged", ("language", "de"));
            yield return Frames(3);
            Assert.IsTrue(key.activeSelf);
            Assert.AreEqual("Deutsch", key.GetComponentInChildren<TextMeshProUGUI>().text);
            ui.SendCustomEvent("_UI_OfferedLanguage");
            yield return Frames(3);
            Assert.IsFalse(key.activeSelf);
            Assert.AreEqual("Es läuft nichts", Text(ui, AsoUI.LAYOUT_DESKTOP, AsoUI.T_TITLE));
        }
    }
}
