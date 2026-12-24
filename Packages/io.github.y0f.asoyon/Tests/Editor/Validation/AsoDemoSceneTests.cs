using System.Collections.Generic;
using System.Linq;
using Asoyon.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VRC.SDK3.Components;
using Object = UnityEngine.Object;

namespace Asoyon.Tests
{
    // The saved demo scene, as a creator opens it.
    public class AsoDemoSceneTests
    {
        private Scene scene;

        [SetUp]
        public void SetUp()
        {
            AsoUiText.Ensure();
            scene = EditorSceneManager.OpenScene(AsoDemoBuilder.ScenePath, OpenSceneMode.Single);
        }

        [TearDown]
        public void TearDown()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        private IEnumerable<MeshRenderer> Shapes()
        {
            return scene.GetRootGameObjects().Where(root => root.name == "Room" || root.name == "City").SelectMany(root => root.GetComponentsInChildren<MeshRenderer>()).Where(shape => shape.GetComponent<AsoScreen>() == null);
        }

        [TestCase(BuildTarget.StandaloneWindows64)]
        [TestCase(BuildTarget.Android)]
        public void TheValidatorFindsNothing(BuildTarget target)
        {
            Assert.IsEmpty(AsoValidatorRules.Check(new AsoValidatorScene(scene, target) { AVProStub = true }).Select(finding => finding.Code + ": " + finding.Message));
        }

        // What a Quest 3S can draw next to the player and a few avatars.
        [Test]
        public void TheRoomStaysLight()
        {
            MeshRenderer[] shapes = Shapes().ToArray();
            Assert.LessOrEqual(shapes.Sum(shape => shape.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3), 60000, "triangles");
            Assert.LessOrEqual(shapes.Length, 25, "draw calls");
            Assert.LessOrEqual(shapes.SelectMany(shape => shape.sharedMaterials).Distinct().Count(), 12, "materials");
            Assert.LessOrEqual(LightmapSettings.lightmaps.Length, 1, "light maps");
            TextureImporter light = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(LightmapSettings.lightmaps[0].lightmapColor));
            Assert.LessOrEqual(light.GetPlatformTextureSettings("Android").maxTextureSize, 2048, "light map on a headset");
            Assert.IsTrue(AsoSceneProcessor.InScene<Light>(scene).All(light => light.lightmapBakeType == LightmapBakeType.Baked), "no light at run time");
        }

        [Test]
        public void TheLightSwitchAndTheSignAreNoObstacle()
        {
            Transform room = scene.GetRootGameObjects().Single(root => root.name == "Room").transform;
            foreach (string name in new[] { "Light Switch", "Link" })
            {
                Transform item = room.Find(name);
                Assert.IsTrue(item.GetComponent<Collider>().isTrigger, name);
                Assert.IsNotNull(item.GetComponent<VRC.Udon.UdonBehaviour>().programSource, name);
            }
        }

        // A world cannot open a browser, so the address must be right to the letter, and one must be able to copy it.
        [Test]
        public void TheSignHoldsTheAddressToCopy()
        {
            Transform panel = scene.GetRootGameObjects().Single(root => root.name == "Room").transform.Find("Link/Panel");
            Assert.IsFalse(panel.gameObject.activeSelf, "closed until someone asks for it");
            InputField field = panel.GetComponentInChildren<InputField>(true);
            Assert.AreEqual("https://github.com/y0f/asoyon", field.text);
            Assert.IsTrue(field.readOnly);
            Assert.IsTrue(field.interactable);
        }

        // The room must not stand in the way of a hand, a laser or a mouse on any key: from the spawn point and from each seat of the sofa.
        [TestCase("Desktop")]
        [TestCase("VR")]
        [TestCase("Mobile")]
        public void NothingStandsBeforeTheKeys(string layout)
        {
            Transform controls = AsoSceneProcessor.InScene<AsoConfig>(scene).Single().transform.Find("Controls");
            foreach (string name in new[] { "Desktop", "VR", "Mobile" })
            {
                foreach (Transform part in controls.Find(name).GetComponentsInChildren<Transform>(true)) part.gameObject.SetActive(name == layout);
            }
            // What one sees counts, and not only what has a collider.
            foreach (MeshRenderer shape in Shapes().Where(shape => shape.name != "Halos" && shape.name != "Glass")) shape.gameObject.AddComponent<MeshCollider>();
            Transform panels = controls.Find(layout);
            foreach (Canvas canvas in panels.GetComponentsInChildren<Canvas>().Where(canvas => canvas.isRootCanvas))
            {
                Rect area = ((RectTransform)canvas.transform).rect;
                if (!canvas.TryGetComponent(out BoxCollider touch)) touch = canvas.gameObject.AddComponent<BoxCollider>();
                touch.center = area.center;
                touch.size = new Vector3(area.width, area.height, 1f);
            }
            Physics.SyncTransforms();

            Vector3 spawn = AsoSceneProcessor.InScene<VRCSceneDescriptor>(scene).Single().spawns[0].position + Vector3.up * 1.6f;
            Vector3[] eyes = { spawn, new Vector3(-0.97f, 1.15f, -0.85f), new Vector3(0f, 1.15f, -0.85f), new Vector3(0.97f, 1.15f, -0.85f) };
            Selectable[] keys = panels.GetComponentsInChildren<Selectable>();
            Assert.Greater(keys.Length, 5);
            foreach (Selectable key in keys)
            {
                RectTransform area = (RectTransform)key.transform;
                Vector3 middle = area.TransformPoint(area.rect.center);
                // A page that is scrolled ends outside its panel, where nobody can press it.
                Rect panel = ((RectTransform)key.GetComponentInParent<Canvas>().rootCanvas.transform).rect;
                if (!panel.Contains(key.GetComponentInParent<Canvas>().rootCanvas.transform.InverseTransformPoint(middle))) continue;
                foreach (Vector3 eye in eyes)
                {
                    Assert.IsTrue(Physics.Raycast(eye, middle - eye, out RaycastHit hit, 20f), key.name);
                    Assert.IsTrue(hit.transform.IsChildOf(panels), key.name + " at " + middle + " is behind " + hit.transform.name + " at " + hit.point + ", seen from " + eye);
                }
            }
        }

        [Test]
        public void ThePanelForVrStandsAtTheHeightOfAHand()
        {
            RectTransform panel = (RectTransform)AsoSceneProcessor.InScene<AsoConfig>(scene).Single().transform.Find("Controls/VR/Panel");
            Vector3[] corners = new Vector3[4];
            panel.GetWorldCorners(corners);
            Assert.That(corners.Min(corner => corner.y), Is.InRange(0.85f, 1f));
            Assert.That(corners.Max(corner => corner.y), Is.InRange(1.7f, 1.9f));
        }
    }
}
