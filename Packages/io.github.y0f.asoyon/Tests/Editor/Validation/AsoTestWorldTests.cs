using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Asoyon.Editor;
using NUnit.Framework;
using TMPro;
using UdonSharp;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VRC.SDK3.Components;
using VRC.SDKBase;
using VRC.Udon;
using Object = UnityEngine.Object;

namespace Asoyon.Tests
{
    // The saved scene of the manual checklist. If ASO_SHOTS names a folder, pictures of it are saved there.
    public class AsoTestWorldTests
    {
        private const string ScenePath = "Assets/AsoyonDev/TestWorld/AsoyonTestWorld.unity";
        private const string Scenarios = "Tools/harness/scenarios";

        private Scene scene;

        [SetUp]
        public void SetUp()
        {
            AsoUiText.Ensure();
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        [TearDown]
        public void TearDown()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        // The class is in the project's own assembly, which a test assembly cannot reference.
        private UdonSharpBehaviour[] Stations()
        {
            return AsoSceneProcessor.InScene<UdonSharpBehaviour>(scene).Where(behaviour => behaviour.GetType().Name == "AsoTestStation").OrderBy(station => Get<int>(station, "number")).ToArray();
        }

        private static T Get<T>(object station, string field)
        {
            return (T)station.GetType().GetField(field).GetValue(station);
        }

        [TestCase(BuildTarget.StandaloneWindows64)]
        [TestCase(BuildTarget.Android)]
        public void TheValidatorFindsNothing(BuildTarget target)
        {
            Assert.IsEmpty(AsoValidatorRules.Check(new AsoValidatorScene(scene, target) { AVProStub = true }).Select(finding => finding.Code + ": " + finding.Message));
        }

        [Test]
        public void ItHasWhatAWorldNeeds()
        {
            VRCSceneDescriptor descriptor = AsoSceneProcessor.InScene<VRCSceneDescriptor>(scene).Single();
            Assert.That(descriptor.spawns, Has.Length.EqualTo(1).And.None.Null);
            Assert.IsNotNull(descriptor.ReferenceCamera);
            Assert.IsNotNull(descriptor.GetComponent("PipelineManager"));
            Assert.IsTrue(Physics.Raycast(descriptor.spawns[0].position + Vector3.up, Vector3.down, 2f), "a floor under the spawn point");
            Assert.IsEmpty(AsoSceneProcessor.InScene<Transform>(scene).Where(item => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(item.gameObject) > 0).Select(item => item.name));
            AsoConfig[] players = AsoSceneProcessor.InScene<AsoConfig>(scene).ToArray();
            Assert.AreEqual(2, players.Length);
            Assert.AreEqual(1, players.Count(player => player.debugPanel));
            Assert.AreEqual(1, players.Count(player => player.publishGlobals));
        }

        // A video of any shape must fit on it undistorted.
        [Test]
        public void OneScreenShowsWhatAvatarsSee()
        {
            MeshRenderer screen = AsoSceneProcessor.InScene<MeshRenderer>(scene).Single(renderer => renderer.name == "What avatars see");
            Assert.AreEqual("asoyon/Dev/Global Video", screen.sharedMaterial.shader.name);
            Assert.AreEqual(screen.transform.lossyScale.x / screen.transform.lossyScale.y, screen.sharedMaterial.GetFloat("_Aspect"), 0.001f);
        }

        private static Bounds Around(RectTransform area)
        {
            Vector3[] corners = new Vector3[4];
            area.GetWorldCorners(corners);
            Bounds bounds = new Bounds(corners[0], Vector3.zero);
            foreach (Vector3 corner in corners) bounds.Encapsulate(corner);
            return bounds;
        }

        // The panel is open at start, because the player of the test world has it switched on.
        private GameObject DebugPanel()
        {
            AsoConfig main = AsoSceneProcessor.InScene<AsoConfig>(scene).Single(player => player.debugPanel);
            return new AsoPlayerParts(main).Diagnostics.panel;
        }

        [Test]
        public void TheDebugPanelCoversNothing()
        {
            GameObject panel = DebugPanel();
            panel.SetActive(true);
            Bounds taken = Around((RectTransform)panel.transform);
            foreach (Renderer renderer in AsoSceneProcessor.InScene<Renderer>(scene).Where(renderer => renderer.enabled && renderer.gameObject.activeInHierarchy)) Assert.IsFalse(renderer.bounds.Intersects(taken), renderer.name + " " + renderer.bounds + " " + taken);
            foreach (Canvas canvas in AsoSceneProcessor.InScene<Canvas>(scene).Where(canvas => canvas.isRootCanvas && canvas.gameObject.activeInHierarchy && canvas.gameObject != panel)) Assert.IsFalse(Around((RectTransform)canvas.transform).Intersects(taken), canvas.name);
        }

        [Test]
        public void EveryItemOfTheChecklistHasABoard()
        {
            UdonSharpBehaviour[] stations = Stations();
            Assert.AreEqual(Enumerable.Range(0, 20).ToArray(), stations.Select(station => Get<int>(station, "number")).ToArray());
            foreach (UdonSharpBehaviour station in stations)
            {
                foreach (string field in new[] { "player", "second", "diagnostics", "remote", "status" }) Assert.IsTrue(Get<Object>(station, field) != null, station.name + " " + field);
                int keys = Get<int[]>(station, "actions").Length;
                Assert.LessOrEqual(keys, 4);
                Assert.AreEqual(keys, Get<int[]>(station, "values").Length);
                Assert.AreEqual(keys, Get<VRCUrl[]>(station, "urls").Length);
            }
        }

        [Test]
        public void EveryScenarioFileHasTheNumberOfItsBoard()
        {
            int[] boards = Stations().Select(station => Get<int>(station, "number")).ToArray();
            foreach (string file in Directory.GetFiles(Scenarios, "*.toml"))
            {
                int number = int.Parse(Path.GetFileName(file).Substring(0, 2));
                Assert.Contains(number, boards);
                Assert.That(File.ReadAllText(file), Does.Match(@"(?m)^panel = " + number + @"\r?$"), file);
            }
        }

        [Test]
        public void EveryButtonCallsAnEventOfItsBoard()
        {
            UdonSharpBehaviour[] stations = Stations();
            Dictionary<UdonBehaviour, UdonSharpBehaviour> owners = stations.ToDictionary(UdonSharpEditorUtility.GetBackingUdonBehaviour);
            List<string> calls = new List<string>();
            foreach (Button button in AsoSceneProcessor.InScene<Button>(scene).Where(button => button.GetComponentInParent<AsoConfig>(true) == null))
            {
                Assert.AreEqual(1, button.onClick.GetPersistentEventCount(), button.name);
                UdonSharpBehaviour station = owners[(UdonBehaviour)button.onClick.GetPersistentTarget(0)];
                string call = new SerializedObject(button).FindProperty("m_OnClick.m_PersistentCalls.m_Calls").GetArrayElementAtIndex(0).FindPropertyRelative("m_Arguments.m_StringArgument").stringValue;
                Assert.IsNotNull(station.GetType().GetMethod(call), call);
                calls.Add(Get<int>(station, "number") + call);
            }
            Assert.That(calls, Is.Unique);
            int keys = stations.Sum(station => Get<int[]>(station, "actions").Length);
            Assert.AreEqual(keys + 2 * 19, calls.Count);
        }

        [Test]
        public void EveryTextFitsItsPlace()
        {
            foreach (TextMeshProUGUI text in AsoSceneProcessor.InScene<TextMeshProUGUI>(scene).Where(text => text.GetComponentInParent<AsoConfig>(true) == null && text.text.Length > 0))
            {
                text.ForceMeshUpdate();
                Vector2 room = text.rectTransform.rect.size, taken = text.textBounds.size;
                Assert.Greater(taken.x, 0f, text.text);
                Assert.LessOrEqual(taken.x, room.x + 1f, text.text);
                Assert.LessOrEqual(taken.y, room.y + 1f, text.text);
                Assert.IsEmpty(text.text.Where(letter => letter != '\n' && !text.font.HasCharacter(letter)), text.text);
            }
        }

        [Test]
        public void ItIsLightEnoughForAQuest()
        {
            Assert.IsEmpty(AsoSceneProcessor.InScene<Light>(scene));
            Assert.IsEmpty(AsoSceneProcessor.InScene<ReflectionProbe>(scene));
            Assert.IsNotNull(RenderSettings.skybox);
            Renderer[] renderers = AsoSceneProcessor.InScene<Renderer>(scene).Where(renderer => renderer.enabled && renderer.gameObject.activeInHierarchy).ToArray();
            Assert.LessOrEqual(renderers.Length, 10);
            Assert.LessOrEqual(renderers.SelectMany(renderer => renderer.sharedMaterials).Distinct().Count(), 6);
            Assert.LessOrEqual(AsoSceneProcessor.InScene<Canvas>(scene).Count(canvas => canvas.GetComponentInParent<AsoConfig>(true) == null), 2);
        }

        [Test]
        public void TheWorldDraws()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("Needs a graphics device.");
            DebugPanel().SetActive(true);
            Canvas.ForceUpdateCanvases();
            Camera camera = new GameObject("Eye").AddComponent<Camera>();
            RenderTexture target = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            Texture2D picture = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            camera.targetTexture = target;
            camera.nearClipPlane = 0.05f;
            camera.fieldOfView = 70f;
            Dictionary<string, Vector3[]> views = new Dictionary<string, Vector3[]>
            {
                ["spawn"] = new[] { new Vector3(0f, 1.6f, 0f), new Vector3(0f, 0f, 0f) },
                ["left"] = new[] { new Vector3(-3f, 1.6f, 5f), new Vector3(0f, -80f, 0f) },
                ["right"] = new[] { new Vector3(3f, 1.6f, 5f), new Vector3(0f, 80f, 0f) },
                ["board"] = new[] { new Vector3(-6.4f, 1.4f, 0.8f), new Vector3(0f, -90f, 0f) },
                ["second"] = new[] { new Vector3(0f, 1.6f, -3f), new Vector3(0f, 180f, 0f) },
            };
            string folder = Environment.GetEnvironmentVariable("ASO_SHOTS");
            RenderTexture before = RenderTexture.active;
            try
            {
                foreach (KeyValuePair<string, Vector3[]> view in views)
                {
                    camera.transform.SetPositionAndRotation(view.Value[0], Quaternion.Euler(view.Value[1]));
                    camera.Render();
                    RenderTexture.active = target;
                    picture.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                    Color32[] pixels = picture.GetPixels32();
                    Assert.IsFalse(pixels.Any(pixel => pixel.r == 255 && pixel.g == 0 && pixel.b == 255), view.Key + ": a shader does not compile");
                    Assert.Greater(pixels.Count(pixel => pixel.r > 200), 500, view.Key + ": no text or shape in sight");
                    if (!string.IsNullOrEmpty(folder)) File.WriteAllBytes(Path.Combine(Directory.CreateDirectory(folder).FullName, "World " + view.Key + ".png"), picture.EncodeToPNG());
                }
            }
            finally
            {
                RenderTexture.active = before;
                Object.DestroyImmediate(camera.gameObject);
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(picture);
            }
        }
    }
}
