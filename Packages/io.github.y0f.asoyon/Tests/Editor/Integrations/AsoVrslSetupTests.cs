using System.Linq;
using Asoyon.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Asoyon.Tests
{
    [TestFixture(false, TestName = "stand-in")]
    [TestFixture(true, TestName = "installed")]
    public class AsoVrslSetupTests
    {
        private readonly bool real;
        private AsoIntegrationScene scene;
        private AsoConfig config;
        private Component panel;

        private static AsoVrslSetup Setup => AsoIntegrationSetup.Vrsl;

        public AsoVrslSetupTests(bool real)
        {
            this.real = real;
        }

        [SetUp]
        public void SetUp()
        {
            scene = real ? AsoIntegrationScene.Real(Setup) : new AsoIntegrationScene((Setup.Type, typeof(AsoVrslPanelStandIn)));
            config = scene.Players.Add();
            panel = real ? AsoForeign.AddPrefab(scene.Players.Scene, "VRSL-LocalUIControlPanel", Setup.Type) : scene.Add(Setup.Type);
        }

        [TearDown]
        public void TearDown()
        {
            scene?.Dispose();
            scene = null;
        }

        // The reader of VRSL is a camera with a quad in front of it.
        private Renderer Reader()
        {
            string path = real ? AssetDatabase.FindAssets("VRSL-DMXTextureReader-Horizontal t:Prefab").Select(AssetDatabase.GUIDToAssetPath).Single() : null;
            GameObject reader = real ? (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path)) : new GameObject("Reader");
            if (!real)
            {
                new GameObject("DMX-Cam", typeof(Camera)).transform.SetParent(reader.transform);
                GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = AsoVrslSetup.DmxQuad;
                quad.transform.SetParent(reader.transform);
            }
            return reader.GetComponentsInChildren<Renderer>().Single(item => item.name == AsoVrslSetup.DmxQuad);
        }

        [Test]
        public void StageLightsSampleTheVideo()
        {
            Assert.IsNotEmpty(Setup.Missing(config));
            Setup.Setup(config);
            Assert.AreEqual(AsoPlayerTextures.Output(config), AsoForeign.Get(panel, "videoSampleTargetTexture").objectReferenceValue);
            scene.Settled(Setup, config);
        }

        [Test]
        public void DmxReadsTheRawPicture()
        {
            Renderer quad = Reader();
            Assert.IsNotEmpty(Setup.Missing(config));
            Setup.Setup(config);
            Assert.AreEqual(config.rawTexture, quad.sharedMaterial.mainTexture);
            Assert.AreEqual("Unlit/Texture", quad.sharedMaterial.shader.name);
            scene.Settled(Setup, config);
            scene.Players.Bake();
            Assert.AreEqual(quad.sharedMaterial.mainTexture, AsoSceneProcessor.InScene<AsoOutput>(scene.Players.Scene).Single().rawTexture);
        }

        [Test]
        public void EachPlayerHasItsOwnDmxMaterial()
        {
            Renderer quad = Reader();
            Setup.Setup(config);
            Material first = quad.sharedMaterial;
            AsoConfig second = scene.Players.Add();
            Setup.Setup(second);
            Assert.AreNotSame(first, quad.sharedMaterial);
            Assert.AreEqual(second.rawTexture, quad.sharedMaterial.mainTexture);
            Assert.AreEqual(config.rawTexture, first.mainTexture, "the first material still shows the first player");
            Assert.IsTrue(AssetDatabase.Contains(quad.sharedMaterial));
            scene.Settled(Setup, second);

            AsoPlayerTextures.MakeOwn(second);
            Assert.AreEqual(second.rawTexture, quad.sharedMaterial.mainTexture, "the quad follows textures that are replaced");
        }

        [Test]
        public void OneUndoTakesTheSetupBack()
        {
            Reader();
            scene.Undone(Setup, config);
        }

        // A player copied by hand still draws into the textures of the first one.
        [Test]
        public void ASharedRawPictureIsNotHandedOut()
        {
            Object.DestroyImmediate(panel.gameObject);
            Renderer quad = Reader();
            Setup.Setup(config);
            AsoConfig copy = Object.Instantiate(config);
            Setup.Setup(copy);
            Assert.AreNotEqual(config.rawTexture, copy.rawTexture);
            Assert.AreEqual(copy.rawTexture, quad.sharedMaterial.mainTexture);
        }

        [Test]
        public void TheRawPictureIsOnlyDrawnForSomebody()
        {
            Texture raw = config.rawTexture;
            Assert.IsFalse(AsoTextureReaders.Any(scene.Players.Scene, raw));
            Renderer other = GameObject.CreatePrimitive(PrimitiveType.Quad).GetComponent<Renderer>();
            // Reads the raw texture indirectly, through the material of another custom render texture.
            CustomRenderTexture chain = new CustomRenderTexture(8, 8) { material = new Material(Shader.Find("Unlit/Texture")) { mainTexture = raw } };
            other.sharedMaterial = new Material(Shader.Find("Unlit/Texture")) { mainTexture = chain };
            Assert.IsTrue(AsoTextureReaders.Any(scene.Players.Scene, raw));
            Object.DestroyImmediate(other.gameObject);
            AsoOutput output = config.GetComponentInChildren<AsoOutput>(true);
            scene.Players.Bake();
            Assert.IsNull(output.rawTexture);
        }
    }
}
