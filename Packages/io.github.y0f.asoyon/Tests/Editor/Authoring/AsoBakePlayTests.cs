using System.Collections;
using System.IO;
using Asoyon.Core;
using Asoyon.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using VRC.SDK3.Components;
using VRC.Udon;

namespace Asoyon.Tests
{
    // The processor in its real place: Unity runs it on Play, before UdonSharp fills the programs.
    // A domain reload clears every local of the test at EnterPlayMode and ExitPlayMode.
    public class AsoBakePlayTests
    {
        private const float Timeout = 20f;
        private const string OwnStoreKey = "Asoyon.AsoBakePlayTests.ownStore";

        // ClientSim keeps the saves of the project here. The test takes the folder away again if it was not there before.
        private static string StoreFolder => Path.Combine(Path.GetDirectoryName(Application.dataPath), "ClientSimStorage");

        [UnityTearDown]
        public IEnumerator PutBack()
        {
            if (EditorApplication.isPlaying) yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (SessionState.GetBool(OwnStoreKey, false) && Directory.Exists(StoreFolder)) Directory.Delete(StoreFolder, true);
            SessionState.EraseBool(OwnStoreKey);
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator PressingPlayGivesTheProgramsTheirValues()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                if (SceneManager.GetSceneAt(i).isDirty) Assert.Ignore("An open scene has unsaved changes; this test replaces the open scenes.");
            }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool(OwnStoreKey, !Directory.Exists(StoreFolder));
            GameObject world = new GameObject("World");
            world.AddComponent<VRCSceneDescriptor>().spawns = new[] { world.transform };
            AsoConfig config = AsoMenuSetup.Create(AsoMenuSetup.PrefabPath, null).GetComponent<AsoConfig>();
            config.name = "Player";
            config.queueCap = 19;

            yield return new EnterPlayMode();
            float deadline = Time.realtimeSinceStartup + Timeout;
            UdonBehaviour sync = GameObject.Find("Player/Sync").GetComponent<UdonBehaviour>();
            while (sync.GetProgramVariable("cfgI") == null)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, "the program did not start");
                yield return null;
            }
            Assert.AreEqual(19, ((int[])sync.GetProgramVariable("cfgI"))[AsoK.CI_QUEUE_CAP]);
            Assert.IsNotNull(sync.GetProgramVariable("scheduler"));
            Assert.IsNull(Object.FindObjectOfType<AsoConfig>(), "authoring components are gone in play mode");

            yield return new ExitPlayMode();
            AsoConfig kept = GameObject.Find("Player").GetComponent<AsoConfig>();
            Assert.AreEqual(19, kept.queueCap);
            AsoPlayer player = kept.GetComponentInChildren<AsoPlayer>(true);
            Assert.IsTrue(player.cfgI == null || player.cfgI.Length == 0, "the edited scene has no baked values");
        }
    }
}
