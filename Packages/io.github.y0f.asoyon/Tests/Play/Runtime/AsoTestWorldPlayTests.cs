using System;
using System.Collections;
using System.Linq;
using System.Text.RegularExpressions;
using Asoyon.Core;
using Asoyon.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Asoyon.Tests
{
    // The boards of the test world, pressed through their buttons in the compiled scene. The video component is a stand-in.
    public partial class AsoWorldPlayTests
    {
        private const string TestWorld = "Assets/AsoyonDev/TestWorld/AsoyonTestWorld.unity";

        [UnityTest]
        [Timeout(240000)]
        public IEnumerator TheBoardsOfTheTestWorldWork()
        {
            // The numbers in the names of parameters differ from compile to compile, and a call between programs of two compiles loses its arguments.
            AsoDevSkeleton.CompileUdon();
            AsoShellRig.NewScene();
            EditorSceneManager.OpenScene(TestWorld, OpenSceneMode.Single);
            foreach (AsoConfig config in UnityEngine.Object.FindObjectsOfType<AsoConfig>())
            {
                config.timing.settleFallback = 0.5;
                config.persistenceScope = Guid.NewGuid().ToString("N").Substring(0, 8);
                StandInFor(config, AsoK.BACKEND_UNITY);
            }
            SessionState.SetBool(InPlay, true);
            yield return new EnterPlayMode();
            yield return PressTheBoards();
        }

        private static void PressBoard(int number, string label)
        {
            SceneManager.GetActiveScene().GetRootGameObjects().Where(root => root.name.StartsWith("Boards", StringComparison.Ordinal))
                .Select(root => root.transform.Find("Item " + number + "/" + label)).Single(key => key != null).GetComponent<Button>().onClick.Invoke();
        }

        private static int Waiting(Running player)
        {
            return ((int[])player.Get<AsoQueueStore>("qId")).Length;
        }

        private static IEnumerator PressTheBoards()
        {
            LogAssert.Expect(LogType.Log, new Regex(@"^\[asoyon\] I TEST\.BEGIN t=-?\d+ p=Main_player n=3$"));
            LogAssert.Expect(LogType.Log, new Regex(@"^\[asoyon\] I TEST\.END t=-?\d+ p=Main_player n=3$"));
            Running main = new Running("Main player"), second = new Running("Second player");
            yield return Until(() => (bool)main.Ask("get_IsAuthority") && (bool)second.Ask("get_IsAuthority"), 15, "requests are taken");
            Assert.AreEqual("", main.Url, "it is silent at first");

            PressBoard(6, "Both play");
            yield return Until(() => main.Plays && second.Plays, 30, "both players play");
            Assert.AreEqual("Sintel", main.Title);

            PressBoard(3, "Begin");
            PressBoard(3, "Queue 3");
            yield return Until(() => Waiting(main) == 3, 5, "three videos wait");
            PressBoard(3, "End");

            float from = (float)main.Ask("get_SharedPosition");
            PressBoard(9, "20 seeks");
            yield return Until(() => (float)main.Ask("get_SharedPosition") > from + 25f, 10, "it seeks");

            PressBoard(5, "Lock");
            yield return Until(() => (bool)main.Ask("get_IsLocked"), 5, "locked");
            PressBoard(5, "Unlock");
            yield return Until(() => !(bool)main.Ask("get_IsLocked"), 5, "unlocked");

            int before = (int)main.Ask("get_MediaId");
            PressBoard(4, "Skip together");
            yield return Until(() => (int)main.Ask("get_MediaId") != before, 20, "it skips at the mark");
            Assert.AreNotEqual(0, (int)main.Ask("get_EntryId"), "the first of the queue plays");

            PressBoard(0, "Show my remote");
            Assert.IsTrue(main.Root.GetComponentsInChildren<AsoUI>().Any(panel => panel.handheld && panel.vrRoot.activeInHierarchy), "the remote is in sight");

            PressBoard(0, "Stop both players");
            yield return Until(() => main.Url == "" && second.Url == "" && Waiting(main) == 0, 5, "both players are empty");
        }
    }
}
