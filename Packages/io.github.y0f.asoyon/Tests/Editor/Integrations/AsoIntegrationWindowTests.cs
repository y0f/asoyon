using System;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Asoyon.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Asoyon.Tests
{
    // Draws the setup window. If ASO_SHOTS names a folder, each picture is saved there.
    public class AsoIntegrationWindowTests
    {
        private const int Width = 440;
        private const int Height = 820;

        private AsoIntegrationScene scene;
        private AsoConfig config;

        [SetUp]
        public void SetUp()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("Needs a graphics device.");
            scene = new AsoIntegrationScene(
                (AsoIntegrationSetup.AudioLink.Type, typeof(AsoAudioLinkStandIn)),
                (AsoIntegrationSetup.Ltcgi.Type, typeof(AsoLtcgiControllerStandIn)), (AsoLtcgiSetup.Screen, typeof(AsoLtcgiScreenStandIn)),
                (AsoIntegrationSetup.LightVolumes.Type, typeof(AsoLightVolumeManagerStandIn)), ("VRCLightVolumes.PointLightVolumeInstance", typeof(AsoPointLightVolumeStandIn3)),
                (AsoIntegrationSetup.Vrsl.Type, typeof(AsoVrslPanelStandIn)));
            config = scene.Players.Add();
        }

        [TearDown]
        public void TearDown()
        {
            scene?.Dispose();
            scene = null;
        }

        private static void Draw(AsoConfig player, string name)
        {
            AsoIntegrationWindow window = ScriptableObject.CreateInstance<AsoIntegrationWindow>();
            try
            {
                typeof(AsoIntegrationWindow).GetField("config", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(window, player);
                window.ShowPopup();
                window.position = new Rect(50, 50, Width, Height);
                // An error in the window is logged, and a logged error fails the test.
                AsoWindowShot.Draw(window);
                AsoWindowShot.Draw(window, name);
            }
            finally
            {
                window.Close();
            }
        }

        [Test]
        public void TheWindowDrawsEveryState()
        {
            Draw(config, "Integrations 1 new");
            scene.Add(AsoIntegrationSetup.AudioLink.Type);
            scene.Add(AsoIntegrationSetup.Ltcgi.Type);
            scene.Add(AsoIntegrationSetup.Vrsl.Type);
            Draw(config, "Integrations 2 open");
            AsoIntegrationSetup.SetupAll(config);
            foreach (AsoIntegration package in AsoIntegrationSetup.All) Assert.IsEmpty(package.Missing(config), package.Name);
            Draw(config, "Integrations 3 connected");
            AsoConfig second = scene.Players.Add();
            Draw(second, "Integrations 4 second player");
            AsoForeign.Find = name => null;
            Draw(config, "Integrations 5 no packages");
            Object.DestroyImmediate(config.gameObject);
            Object.DestroyImmediate(second.gameObject);
            Draw(null, "Integrations 6 no player");
        }

        // An old version has the type but not the fields. The other packages must still be set up.
        [Test]
        public void AVersionThatIsNotKnownStopsNobodyElse()
        {
            Func<string, Type> known = AsoForeign.Find;
            AsoForeign.Find = name => name == AsoIntegrationSetup.AudioLink.Type ? typeof(AsoVrslPanelStandIn) : known(name);
            scene.Add(AsoIntegrationSetup.AudioLink.Type, "AudioLink");
            scene.Add(AsoIntegrationSetup.Ltcgi.Type);
            Draw(config, "Integrations 7 old version");
            LogAssert.Expect(LogType.Error, new Regex("AudioLink.*autoSetMediaState"));
            AsoIntegrationSetup.SetupAll(config);
            Assert.IsEmpty(AsoIntegrationSetup.Ltcgi.Missing(config));
            Assert.IsNull(config.GetComponentInChildren<AsoAudio>(true).audioLink, "a setup that fails leaves nothing behind");
            Assert.IsNotNull(AsoIntegrationSetup.AudioLink.Problem(config));
            Assert.IsNull(AsoIntegrationSetup.AudioLink.Problem(scene.Players.Add()), "another player has no problem yet");
            Draw(config, "Integrations 8 old version after");
        }

        [Test]
        public void PlayersOfEveryOpenSceneAreOffered()
        {
            string folder = AsoPlayerTextures.SceneFolder(scene.Players.Scene);
            EditorSceneManager.SaveScene(scene.Players.Scene, folder + "/First.unity");
            AsoConfig here = AsoSceneProcessor.InScene<AsoConfig>(scene.Players.Scene).Single();
            UnityEngine.SceneManagement.Scene second = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            AsoConfig there = scene.Players.Add();
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(there.gameObject, second);
            there.name = "a/b";
            here.name = "a/b";
            CollectionAssert.AreEquivalent(new[] { here, there }, AsoIntegrationWindow.Players());
            string[] names = AsoIntegrationWindow.Names(new[] { here, there }).Select(name => name.text).ToArray();
            CollectionAssert.AllItemsAreUnique(names, "the menu shows equal names once");
            Assert.IsFalse(names.Any(name => name.Contains("/")), "a slash opens a submenu");
            Draw(there, "Integrations 10 two scenes");
        }

        [Test]
        public void ALargeSceneIsDrawnFast()
        {
            foreach (AsoIntegration package in AsoIntegrationSetup.All) scene.Add(package.Type);
            AsoIntegrationSetup.SetupAll(config);
            for (int i = 0; i < 200; i++)
            {
                Transform parent = new GameObject("Group").transform;
                for (int j = 0; j < 100; j++) new GameObject("Item", typeof(MeshFilter), typeof(MeshRenderer), typeof(BoxCollider)).transform.SetParent(parent, false);
            }
            Draw(config, "Integrations 9 large scene");
            System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            Draw(config, "Integrations 9 large scene");
            Debug.Log("Large scene: " + clock.ElapsedMilliseconds + " ms");
            Assert.Less(clock.ElapsedMilliseconds, 1000);
        }

        [Test]
        public void TheMenuOpensTheWindow()
        {
            Selection.activeObject = AsoIntegrationScene.Main(config).gameObject;
            Assert.IsTrue(EditorApplication.ExecuteMenuItem(AsoMenuIntegrations.MENU));
            AsoIntegrationWindow window = Resources.FindObjectsOfTypeAll<AsoIntegrationWindow>().Single();
            window.Close();
        }
    }
}
