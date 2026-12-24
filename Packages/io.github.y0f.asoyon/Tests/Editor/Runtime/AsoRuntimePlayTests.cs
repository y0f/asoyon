using System.Collections;
using System.IO;
using NUnit.Framework;
using UdonSharp;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using VRC.SDK3.Components;
using VRC.SDK3.Persistence;
using VRC.SDKBase;
using VRC.Udon;

namespace Asoyon.Tests
{
    // AsoPrefs and AsoStrings as compiled Udon programs in ClientSim, across two visits of one world.
    // A domain reload clears every local of the test at EnterPlayMode and ExitPlayMode, so each phase finds its objects again.
    public class AsoRuntimePlayTests
    {
        private const string Prefix = "aso:test";
        private const float Timeout = 20f;
        private const string SceneKey = "Asoyon.AsoRuntimePlayTests.scene";
        private const string NoStoreMarker = "none";

        // ClientSim keeps every local PlayerData and PlayerObject save of the project here, so the test parks the folder and puts it back.
        private static string ParkedFolder
        {
            get { return StoreFolder + ".aso-test"; }
        }

        private static string StoreFolder
        {
            get { return Path.Combine(Path.GetDirectoryName(Application.dataPath), "ClientSimStorage"); }
        }

        private static UdonBehaviour Prefs
        {
            get { return GameObject.Find("Prefs").GetComponent<UdonBehaviour>(); }
        }

        private static UdonBehaviour Strings
        {
            get { return GameObject.Find("Strings").GetComponent<UdonBehaviour>(); }
        }

        private static UdonBehaviour Spy
        {
            get { return GameObject.Find("Spy").GetComponent<UdonBehaviour>(); }
        }

        private static object PrefsCall(string method, params object[] args)
        {
            return AsoUdonCall.Call(Prefs, typeof(AsoPrefs), method, args);
        }

        private static object StringsCall(string method, params object[] args)
        {
            return AsoUdonCall.Call(Strings, typeof(AsoStrings), method, args);
        }

        private static string Language
        {
            get
            {
                string[] codes = (string[])Strings.GetProgramVariable("codes");
                return codes[(int)Strings.GetProgramVariable("current")];
            }
        }

        private static void ParkStore()
        {
            if (Directory.Exists(ParkedFolder))
            {
                if (Directory.Exists(StoreFolder)) Directory.Delete(StoreFolder, true);
                return;
            }
            if (Directory.Exists(StoreFolder))
            {
                Directory.Move(StoreFolder, ParkedFolder);
                return;
            }
            Directory.CreateDirectory(ParkedFolder);
            File.WriteAllText(Path.Combine(ParkedFolder, NoStoreMarker), "");
        }

        private static void RestoreStore()
        {
            if (!Directory.Exists(ParkedFolder)) return;
            if (Directory.Exists(StoreFolder)) Directory.Delete(StoreFolder, true);
            if (File.Exists(Path.Combine(ParkedFolder, NoStoreMarker))) Directory.Delete(ParkedFolder, true);
            else Directory.Move(ParkedFolder, StoreFolder);
        }

        private static bool AnySceneIsDirty()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                if (SceneManager.GetSceneAt(i).isDirty) return true;
            }
            return false;
        }

        // The session state outlives the domain reloads of the test; a static field does not.
        [UnityTearDown]
        public IEnumerator PutEverythingBack()
        {
            if (EditorApplication.isPlaying) yield return new ExitPlayMode();
            RestoreStore();
            string scene = SessionState.GetString(SceneKey, null);
            if (scene == null) yield break;
            SessionState.EraseString(SceneKey);
            if (scene.Length > 0) EditorSceneManager.OpenScene(scene, OpenSceneMode.Single);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        private static void BuildScene()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject world = new GameObject("World");
            VRCSceneDescriptor descriptor = world.AddComponent<VRCSceneDescriptor>();
            descriptor.spawns = new[] { world.transform };

            AsoPrefs prefs = new GameObject("Prefs").AddUdonSharpComponent<AsoPrefs>();
            AsoStrings strings = new GameObject("Strings").AddUdonSharpComponent<AsoStrings>();
            AsoSubscriberSpy spy = new GameObject("Spy").AddUdonSharpComponent<AsoSubscriberSpy>();
            prefs.scope = "test";
            prefs.subscribers = new UdonSharpBehaviour[] { null, strings, spy };
            spy.prefs = prefs;
            spy.strings = strings;
            strings.prefs = prefs;
            strings.subscribers = new UdonSharpBehaviour[] { null, spy };
            strings.codes = new[] { "en", "ja", "de" };
            strings.names = new[] { "English", "\u65e5\u672c\u8a9e", "Deutsch" };
            strings.draft = new[] { false, false, true };
            strings.table = new[]
            {
                new[] { "Hello", "Added by {0}", "English only" },
                new[] { "\u3053\u3093\u306b\u3061\u306f", "{0} \u304c\u8ffd\u52a0", null },
                new[] { "Hallo", "Von {0}", null },
            };
            UdonSharpEditorUtility.CopyProxyToUdon(prefs);
            UdonSharpEditorUtility.CopyProxyToUdon(strings);
            UdonSharpEditorUtility.CopyProxyToUdon(spy);
        }

        private static IEnumerator Restored()
        {
            float deadline = Time.realtimeSinceStartup + Timeout;
            while (GameObject.Find("Prefs") == null || !Equals(Prefs.GetProgramVariable("restored"), true))
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, "OnPlayerRestored did not reach AsoPrefs");
                yield return null;
            }
        }

        private static IEnumerator Wait(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator PrefsAndLanguageSurviveARejoin()
        {
            if (AnySceneIsDirty()) Assert.Ignore("An open scene has unsaved changes; this test replaces the open scenes.");
            SessionState.SetString(SceneKey, SceneManager.GetActiveScene().path);
            ParkStore();
            BuildScene();

            yield return new EnterPlayMode();
            yield return Restored();
            VRCPlayerApi local = Networking.LocalPlayer;

            Assert.AreEqual(1, Spy.GetProgramVariable("restores"));
            Assert.AreEqual(-1f, Spy.GetProgramVariable("volumeAtRestore"), "nothing is stored on the first visit");
            Assert.AreEqual(0.5f, PrefsCall("_GetFloat", "vol", 0.5f));
            Assert.AreEqual(true, PrefsCall("_GetBool", "spatial", true));
            Assert.AreEqual(1080, PrefsCall("_GetInt", "res", 1080));
            Assert.AreEqual("", PrefsCall("_GetString", "sub.lang", ""));

            Strings.RunEvent("_onLanguageChanged", ("language", "en"));
            int changes = (int)Spy.GetProgramVariable("languageChanges");
            Strings.RunEvent("_onLanguageChanged", ("language", "ja"));
            Assert.AreEqual("ja", Language);
            Assert.AreEqual(changes + 1, Spy.GetProgramVariable("languageChanges"));
            Assert.AreEqual("ja", Spy.GetProgramVariable("languageAtChange"));
            Assert.AreEqual("\u3053\u3093\u306b\u3061\u306f", Spy.GetProgramVariable("textAtChange"), "a subscriber reads the new text inside the event");
            Assert.AreEqual("\u3053\u3093\u306b\u3061\u306f", StringsCall("_Get", 0));
            Assert.AreEqual("English only", StringsCall("_Get", 2));
            Assert.AreEqual("", StringsCall("_Get", 99));
            Assert.AreEqual("Mio \u304c\u8ffd\u52a0", StringsCall("_Format1", 1, "Mio"));
            Strings.RunEvent("_onLanguageChanged", ("language", "de"));
            Assert.AreEqual("en", Language, "a draft is not chosen automatically");
            Assert.AreEqual(false, StringsCall("_SetLanguage", "xx"));
            Assert.AreEqual(true, StringsCall("_SetLanguage", "de"));
            Assert.AreEqual("de", Language);
            Strings.RunEvent("_onLanguageChanged", ("language", "ja"));
            Assert.AreEqual("de", Language, "a pick by hand is kept");
            Assert.AreEqual("Von Mio", StringsCall("_Format1", 1, "Mio"));
            Assert.AreEqual("Deutsch", StringsCall("LanguageName", 2));
            Assert.AreEqual(true, StringsCall("LanguageIsDraft", 2));

            PrefsCall("_SetFloat", "vol", 0.25f);
            PrefsCall("_SetBool", "mute", true);
            PrefsCall("_SetInt", "res", 720);
            PrefsCall("_SetString", "sub.lang", "ja");
            PrefsCall("_SetFloat", "bright", float.NaN);
            PrefsCall("_SetFloat", "offset", 0.1f);
            Assert.AreEqual(0.25f, PrefsCall("_GetFloat", "vol", 0.5f));
            Assert.AreEqual(true, PrefsCall("_GetBool", "mute", false));
            Assert.AreEqual(720, PrefsCall("_GetInt", "res", 1080));
            Assert.AreEqual("ja", PrefsCall("_GetString", "sub.lang", ""));
            Assert.AreEqual(1f, PrefsCall("_GetFloat", "bright", 1f));
            Assert.IsFalse(PlayerData.HasKey(local, Prefix + "vol"), "a change is not written at once");

            yield return Wait(1.2f);
            PrefsCall("_SetFloat", "vol", 0.3f);
            yield return Wait(1.2f);
            Assert.IsFalse(PlayerData.HasKey(local, Prefix + "vol"), "a later change moves the write pass");
            Assert.IsFalse(PlayerData.HasKey(local, Prefix + "lang"));
            yield return Wait(1.3f);

            Assert.IsTrue(PlayerData.TryGetFloat(local, Prefix + "vol", out float volume));
            Assert.AreEqual(0.3f, volume);
            Assert.IsTrue(PlayerData.TryGetBool(local, Prefix + "mute", out bool mute) && mute);
            Assert.IsTrue(PlayerData.TryGetInt(local, Prefix + "res", out int resolution));
            Assert.AreEqual(720, resolution);
            Assert.IsTrue(PlayerData.TryGetString(local, Prefix + "sub.lang", out string subtitleLanguage));
            Assert.AreEqual("ja", subtitleLanguage);
            Assert.IsTrue(PlayerData.TryGetString(local, Prefix + "lang", out string language));
            Assert.AreEqual("de", language);
            Assert.IsTrue(PlayerData.TryGetInt(local, Prefix + "v", out int version));
            Assert.AreEqual(AsoPrefs.SCHEMA, version);
            Assert.IsFalse(PlayerData.HasKey(local, Prefix + "bright"));

            PrefsCall("_SetFloat", "vol", 0.3f);
            PrefsCall("_SetBool", "mute", true);
            Assert.AreEqual(false, Prefs.GetProgramVariable("timerRunning"), "setting the stored value again starts no write pass");

            yield return new ExitPlayMode();
            AsoSubscriberSpy spy = GameObject.Find("Spy").GetComponent<AsoSubscriberSpy>();
            spy.setOffsetAtStart = true;
            spy.offsetAtStart = 0.7f;
            UdonSharpEditorUtility.CopyProxyToUdon(spy);
            yield return new EnterPlayMode();
            yield return Restored();

            Assert.AreEqual(false, Spy.GetProgramVariable("restoredAtStart"), "the spy changed the offset before the restore");
            Assert.AreEqual(0.7f, PrefsCall("_GetFloat", "offset", 0f), "a change made before the restore wins over the stored value");
            Assert.IsTrue(PlayerData.TryGetFloat(Networking.LocalPlayer, Prefix + "offset", out float offset));
            Assert.AreEqual(0.1f, offset, "the held change is not written at the restore");
            yield return Wait(2.5f);
            Assert.IsTrue(PlayerData.TryGetFloat(Networking.LocalPlayer, Prefix + "offset", out offset));
            Assert.AreEqual(0.7f, offset, "the held change is written after the restore without another change");

            Assert.AreEqual(1, Spy.GetProgramVariable("restores"));
            Assert.AreEqual(0.3f, Spy.GetProgramVariable("volumeAtRestore"), "a subscriber reads the stored value inside the event");
            Assert.AreEqual(0.3f, PrefsCall("_GetFloat", "vol", 0.5f));
            Assert.AreEqual(true, PrefsCall("_GetBool", "mute", false));
            Assert.AreEqual(720, PrefsCall("_GetInt", "res", 1080));
            Assert.AreEqual("ja", PrefsCall("_GetString", "sub.lang", ""));
            Assert.AreEqual(1.5f, PrefsCall("_GetFloat", "res", 1.5f), "a key stored as another type gives the fallback");
            Assert.AreEqual("de", Language, "the saved language is applied by the restore event");
            Assert.AreEqual(true, Strings.GetProgramVariable("manual"));
            Strings.RunEvent("_onLanguageChanged", ("language", "ja"));
            Assert.AreEqual("de", Language);

            Assert.AreEqual(true, StringsCall("_SetLanguage", ""));
            Assert.AreEqual(false, Strings.GetProgramVariable("manual"));
            Strings.RunEvent("_onLanguageChanged", ("language", "ja"));
            Assert.AreEqual("ja", Language);
            yield return Wait(2.5f);
            Assert.IsTrue(PlayerData.TryGetString(Networking.LocalPlayer, Prefix + "lang", out string cleared));
            Assert.AreEqual("", cleared);

            yield return new ExitPlayMode();
        }
    }
}
