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
using VRC.SDK3.Components;
using VRC.SDKBase;
using VRC.Udon;

namespace Asoyon.Tests
{
    // The panel as compiled Udon programs. An exception in a program stops its behaviour and logs an error, and an error in the
    // log fails a test. Entering play mode reloads the domain, so the objects are found again by name.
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
            player.content = Add<AsoContent>("Content");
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
            foreach (UdonSharp.UdonSharpBehaviour one in new UdonSharp.UdonSharpBehaviour[] { player, strings, ui, ui.overlay, keys }) UdonSharpEditorUtility.CopyProxyToUdon(one);
        }

        private static T Add<T>(string name) where T : UdonSharp.UdonSharpBehaviour
        {
            return new GameObject(name).AddUdonSharpComponent<T>();
        }

        // The programs start once there is a player in the world.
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
            for (int i = 0; i < 5; i++) yield return null;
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
                    for (int i = 0; i < 2; i++) yield return null;
                    Assert.IsTrue(ui.enabled, "layout " + layout + ", page " + page);
                }
            }

            foreach (string press in new[]
            {
                "_UI_Tab0", "_UI_Settings", "_UI_BrightnessMinus", "_UI_OffsetPlus", "_UI_ResolutionPlus", "_UI_BackendPlus", "_UI_UrlPlus", "_UI_SubSizePlus", "_UI_Follow", "_UI_Latency", "_UI_Attach",
                "_UI_Tracks", "_UI_SubPage", "_UI_SubLanguagePlus", "_UI_SubAdd", "_UI_Back", "_UI_Language", "_UI_ScrollPick", "_UI_Back", "_UI_AddLink", "_UI_LinkChanged", "_UI_LinkPlay", "_UI_Close",
                "_UI_Clear", "_UI_Play", "_UI_Next", "_UI_Repeat", "_UI_AB", "_UI_Speed", "_UI_SpeedPlus", "_UI_SpeedRelease", "_UI_Lock", "_UI_Reload", "_UI_Fullscreen", "_Tick",
                "_UI_TipReload", "_UI_TipOff", "_UI_SeekDown", "_UI_SeekUp", "_UI_VolumeDown", "_RefusalOver", "_SpeedSend", "_SpeedIdle",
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
            for (int i = 0; i < 2; i++) yield return null;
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
            for (int i = 0; i < 5; i++) yield return null;
            UdonBehaviour ui = Program<AsoUI>("Controls");
            UdonBehaviour strings = Program<AsoStrings>("Strings");
            string[] codes = (string[])strings.GetProgramVariable("codes");
            Call(ui, "_ShowPage", AsoUI.PG_LANGUAGE);
            for (int i = 0; i < 2; i++) yield return null;
            Call(ui, "_PressRow", AsoUI.ROW_LANGUAGE, Array.IndexOf(codes, "de") + 1);
            for (int i = 0; i < 3; i++) yield return null;
            Assert.AreEqual("Es läuft nichts", Text(ui, AsoUI.LAYOUT_DESKTOP, AsoUI.T_TITLE));
        }
    }
}
