using System;
using System.Linq;
using System.Reflection;
using Asoyon.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Asoyon.Tests
{
    [TestFixture(false, TestName = "stand-in")]
    [TestFixture(true, TestName = "installed")]
    public class AsoLtcgiSetupTests
    {
        private readonly bool real;
        private AsoIntegrationScene scene;
        private Component controller;
        private AsoConfig config;

        private static AsoLtcgiSetup Setup => AsoIntegrationSetup.Ltcgi;

        public AsoLtcgiSetupTests(bool real)
        {
            this.real = real;
        }

        [SetUp]
        public void SetUp()
        {
            scene = real ? AsoIntegrationScene.Real(Setup) : new AsoIntegrationScene((Setup.Type, typeof(AsoLtcgiControllerStandIn)), (AsoLtcgiSetup.Screen, typeof(AsoLtcgiScreenStandIn)));
            config = scene.Players.Add();
            // The real controller needs the textures of its prefab.
            controller = real ? AsoForeign.AddPrefab(scene.Players.Scene, "LTCGI Controller", Setup.Type) : scene.Add(Setup.Type);
        }

        [TearDown]
        public void TearDown()
        {
            scene?.Dispose();
            scene = null;
        }

        private static Component Emitter(AsoScreen screen)
        {
            return AsoLtcgiSetup.Emitter(screen);
        }

        [Test]
        public void TheScreenLightsTheRoomInTheColoursOfTheVideo()
        {
            CustomRenderTexture packaged = config.outputTexture;
            Assert.IsNotEmpty(Setup.Missing(config));
            Setup.Setup(config);
            Assert.AreEqual(AsoPlayerTextures.Output(config), AsoForeign.Get(controller, "VideoTexture").objectReferenceValue);
            Component emitter = Emitter(AsoIntegrationScene.Main(config));
            Assert.AreEqual(1, AsoForeign.Get(emitter, "ColorMode").intValue, "a new LTCGI screen is a white lamp");
            Assert.AreEqual(0, AsoForeign.Get(emitter, "TextureIndex").intValue);
            Assert.IsFalse(AsoForeign.Get(emitter, "Dynamic").boolValue);
            Assert.IsTrue(AsoPlayerTextures.Output(config).useMipMap, "Fast Sampling reads the mipmaps of the texture itself");
            Assert.IsFalse(packaged.useMipMap, "the assets of the package stay as they are");
            Assert.AreNotEqual(packaged, config.outputTexture);
            if (!real) Assert.Greater(((AsoLtcgiControllerStandIn)controller).updates, 0);
            scene.Settled(Setup, config);
        }

        [Test]
        public void OneUndoTakesTheSetupBack()
        {
            scene.Undone(Setup, config);
        }

        [Test]
        public void TheAdapterOfAnotherVideoPlayerIsNotForgotten()
        {
            GameObject other = new GameObject("Other player");
            AsoForeign.Set(controller, "ConfiguredAdapter", other);
            Setup.Setup(config);
            Assert.AreSame(other, AsoForeign.Get(controller, "ConfiguredAdapter").objectReferenceValue, "LTCGI needs it to remove that adapter");
            Assert.IsTrue(Setup.Notes(config).Any(note => note.Contains("Other player")), "it can replace the picture while the world runs");
            scene.Settled(Setup, config);
        }

        [Test]
        public void AScreenThatIsSwitchedOffDoesNotLightTheRoom()
        {
            AsoScreen spare = AsoIntegrationScene.Screen(config, "Spare", PrimitiveType.Quad, new Vector3(8f, 4.5f, 1f));
            spare.gameObject.SetActive(false);
            Setup.Setup(config);
            Assert.IsNull(Emitter(spare));
            Assert.IsNotNull(Emitter(AsoIntegrationScene.Main(config)));
        }

        [Test]
        public void ACurvedScreenThatTheCreatorMeasuredIsUsed()
        {
            AsoScreen curved = AsoIntegrationScene.Screen(config, "Curved", PrimitiveType.Cylinder, Vector3.one);
            // LTCGI logs an error about the shape at once, before the creator can mark it as a cylinder.
            LogAssert.ignoreFailingMessages = true;
            Component emitter = AsoForeign.Add(curved.gameObject, AsoLtcgiSetup.Screen);
            LogAssert.ignoreFailingMessages = false;
            AsoForeign.Set(emitter, "Cylinder", true);
            Assert.IsFalse(Setup.Notes(config).Any(note => note.Contains("Curved")));
            Setup.Setup(config);
            Assert.AreEqual(1, AsoForeign.Get(emitter, "ColorMode").intValue);
        }

        [Test]
        public void MipmapsThatWereSwitchedOffComeBack()
        {
            config.outputMipmaps = AsoMipmaps.Off;
            AsoForeign.Set(controller, "FastSampling", true);
            Setup.Setup(config);
            Assert.IsTrue(AsoPlayerTextures.Output(config).useMipMap);
            scene.Settled(Setup, config);
        }

        [Test]
        public void OneScreenShinesUntilTheCreatorPicksMore()
        {
            AsoScreen large = AsoIntegrationScene.Screen(config, "Large", PrimitiveType.Quad, new Vector3(8f, 4.5f, 1f));
            AsoScreen round = AsoIntegrationScene.Screen(config, "Box", PrimitiveType.Cube, new Vector3(20f, 20f, 1f));
            Setup.Setup(config);
            Assert.IsNotNull(Emitter(large));
            Assert.IsNull(Emitter(AsoIntegrationScene.Main(config)));
            Assert.IsNull(Emitter(round));
            Assert.IsTrue(Setup.Notes(config).Any(note => note.Contains("Box")), "a box is no LTCGI screen, and the creator is told");

            Setup.Light(config, AsoIntegrationScene.Main(config), true);
            Assert.IsNotNull(Emitter(AsoIntegrationScene.Main(config)));
            Setup.Light(config, large, false);
            Assert.IsNull(Emitter(large));
            scene.Settled(Setup, config);
        }

        [Test]
        public void AScreenThatIsCarriedIsDynamic()
        {
            AsoIntegrationScene.Main(config).gameObject.AddComponent<Rigidbody>();
            Setup.Setup(config);
            Assert.IsTrue(AsoForeign.Get(Emitter(AsoIntegrationScene.Main(config)), "Dynamic").boolValue);
        }

        [Test]
        public void AScreenThatFollowsTheSoundIsLeftAlone()
        {
            Component emitter = AsoForeign.Add(AsoIntegrationScene.Main(config).gameObject, AsoLtcgiSetup.Screen);
            AsoForeign.Set(emitter, "ColorMode", 3);
            Setup.Setup(config);
            Assert.AreEqual(3, AsoForeign.Get(emitter, "ColorMode").intValue);
            scene.Settled(Setup, config);
        }

        [Test]
        public void TheLinkIsHiddenAndTheOnlyThingLtcgiMayDestroy()
        {
            GameObject link = Setup.Setup(config, controller);
            Assert.AreSame(link, AsoForeign.Get(controller, "ConfiguredAdapter").objectReferenceValue);
            Assert.AreSame(link, Setup.Setup(config, controller));
            Assert.AreSame(config.transform, link.transform.parent);
            Assert.AreEqual(HideFlags.HideInHierarchy, link.hideFlags);
            Assert.AreEqual("EditorOnly", link.tag);
            CollectionAssert.AreEquivalent(new[] { typeof(Transform), typeof(AsoLtcgiLink) }, link.GetComponents<Component>().Select(item => item.GetType()));

            UnityEngine.Object.DestroyImmediate(link);
            Assert.AreEqual(AsoPlayerTextures.Output(config), AsoForeign.Get(controller, "VideoTexture").objectReferenceValue);
            scene.Players.Bake();
        }

        [Test]
        public void TheControllerFollowsATextureThatIsReplaced()
        {
            Setup.Setup(config);
            Texture before = config.outputTexture;
            AsoPlayerTextures.MakeOwn(config);
            Assert.AreNotEqual(before, config.outputTexture);
            Assert.AreEqual(config.outputTexture, AsoForeign.Get(controller, "VideoTexture").objectReferenceValue);
        }

        // A player copied by hand still draws into the textures of the first one.
        [Test]
        public void ASharedTextureIsNotHandedOut()
        {
            Setup.Setup(config);
            AsoConfig copy = UnityEngine.Object.Instantiate(config);
            Setup.Setup(copy);
            Assert.AreNotEqual(config.outputTexture, copy.outputTexture);
            Assert.AreEqual(copy.outputTexture, AsoForeign.Get(controller, "VideoTexture").objectReferenceValue);
            StringAssert.Contains(copy.name, Setup.Missing(config).First());
        }
    }

    public class AsoLtcgiAutoSetupTests
    {
        [Test]
        public void LtcgisOwnButtonsKnowThePlayer()
        {
            Type controller = AsoForeign.FindLoaded(AsoIntegrationSetup.Ltcgi.Type);
            if (controller == null) Assert.Ignore("LTCGI is not installed.");
            object wizards = controller.GetProperty("Wizards", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            Assert.AreEqual(1, ((System.Collections.IEnumerable)wizards).Cast<object>().Count(wizard => wizard.GetType().FullName == "Asoyon.Editor.AsoLtcgiAutoSetup"));
        }
    }
}
