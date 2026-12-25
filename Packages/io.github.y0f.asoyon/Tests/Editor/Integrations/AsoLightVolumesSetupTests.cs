using System;
using System.Linq;
using System.Reflection;
using Asoyon.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Asoyon.Tests
{
    [TestFixture(2, false, TestName = "stand-in 2")]
    [TestFixture(3, false, TestName = "stand-in 3")]
    [TestFixture(3, true, TestName = "installed")]
    public class AsoLightVolumesSetupTests
    {
        private const string Light2 = "VRCLightVolumes.PointLightVolume";
        private const string Light3 = "VRCLightVolumes.PointLightVolumeInstance";
        private const string Manager = "VRCLightVolumes.LightVolumeManager";
        private const string Switches2 = "VRCLightVolumes.LightVolumeSetup";
        private const string Average = "VRCLightVolumes.LightVolumeTVGI";
        private const string Volume = "VRCLightVolumes.LightVolumeInstance";

        private readonly int major;
        private readonly bool real;
        private AsoIntegrationScene scene;
        private AsoConfig config;

        private static AsoLightVolumesSetup Setup => AsoIntegrationSetup.LightVolumes;

        private string Light => major == 3 ? Light3 : Light2;
        private string TypeField => major == 3 ? "LightType" : "Type";
        private string DynamicField => major == 3 ? "IsDynamic" : "Dynamic";
        private Texture Output => AsoPlayerTextures.Output(config);

        public AsoLightVolumesSetupTests(int major, bool real)
        {
            this.major = major;
            this.real = real;
        }

        public static AsoIntegrationScene Version(int major)
        {
            // Version 3 still has the version 2 light, for its converter.
            (string, Type)[] types =
            {
                (Manager, typeof(AsoLightVolumeManagerStandIn)), (Volume, typeof(AsoLightVolumeStandIn)), (Average, typeof(AsoLightVolumeAverageStandIn)),
                (Light2, typeof(AsoPointLightVolumeStandIn2)), (Switches2, typeof(AsoLightVolumeSetupStandIn)), (Light3, typeof(AsoPointLightVolumeStandIn3)),
            };
            return new AsoIntegrationScene(types.Take(major == 1 ? 3 : major == 2 ? 5 : 6).ToArray());
        }

        [SetUp]
        public void SetUp()
        {
            scene = real ? AsoIntegrationScene.Real(Setup) : Version(major);
            Assert.AreEqual(major, Setup.Major);
            config = scene.Players.Add();
        }

        [TearDown]
        public void TearDown()
        {
            scene?.Dispose();
            scene = null;
        }

        private Component Lamp(int type, string name = "Lamp")
        {
            Component light = scene.Add(Light, name);
            AsoForeign.Set(light, TypeField, type);
            return light;
        }

        private Component Switches()
        {
            return AsoForeign.InScene(scene.Players.Scene, major == 3 ? Manager : Switches2).Single();
        }

        private void ShowsTheVideo(Component light)
        {
            Assert.AreEqual(Output, AsoForeign.Get(light, "Cookie").objectReferenceValue);
            Assert.AreEqual(2, AsoForeign.Get(light, AsoForeign.Has(light, "Projection") ? "Projection" : "Shape").intValue);
            if (major == 3) Assert.IsTrue(AsoForeign.Is(light, "AutoUpdateCustomTexture", true));
            else Assert.Greater(((AsoPointLightVolumeStandIn2)light).synced, 0);
            Assert.IsTrue(AsoForeign.Is(Switches(), "AutoUpdateTextures", true));
            Assert.IsTrue(((CustomRenderTexture)Output).useMipMap);
        }

        [Test]
        public void TheScreenGetsALightInItsPlace()
        {
            AsoScreen screen = AsoIntegrationScene.Main(config);
            config.transform.SetPositionAndRotation(new Vector3(3f, 0f, -2f), Quaternion.Euler(0f, 70f, 0f));
            Assert.IsNotEmpty(Setup.Missing(config));
            Setup.Setup(config);
            Component light = Setup.Following(config).Single();
            ShowsTheVideo(light);
            Assert.AreEqual(2, AsoForeign.Get(light, TypeField).intValue);
            Assert.AreEqual(1f, AsoForeign.Get(light, "Intensity").floatValue);
            Assert.IsFalse(AsoForeign.Get(light, DynamicField).boolValue);
            Assert.Less(Vector3.Distance(light.transform.position, screen.transform.position), 0.02f);
            // A quad is visible from its negative z side.
            Assert.Less(Vector3.Angle(light.transform.forward, -screen.transform.forward), 0.1f);
            Assert.Less(Vector3.Angle(light.transform.up, screen.transform.up), 0.1f);
            Assert.Less(Vector3.Distance(light.transform.lossyScale, new Vector3(3.2f, 1.8f, 1f)), 0.001f);
            scene.Settled(Setup, config);

            Setup.CreateAreaLight(screen);
            Assert.AreEqual(1, Setup.Following(config).Length, "one light is enough for one screen");
        }

        [Test]
        public void OneUndoTakesTheSetupBack()
        {
            scene.Undone(Setup, config);
        }

        [Test]
        public void APlayerWithoutAFlatScreenIsToldSo()
        {
            UnityEngine.Object.DestroyImmediate(AsoIntegrationScene.Main(config).gameObject);
            Assert.IsEmpty(Setup.Missing(config), "the button cannot help here");
            Assert.AreEqual(1, Setup.Notes(config).Count);
        }

        [Test]
        public void AScreenThatIsSwitchedOffDoesNotLightTheRoom()
        {
            AsoScreen spare = AsoIntegrationScene.Screen(config, "Spare", PrimitiveType.Quad, new Vector3(8f, 4.5f, 1f));
            spare.gameObject.SetActive(false);
            Setup.Setup(config);
            Assert.AreSame(AsoIntegrationScene.Main(config).transform, Setup.Following(config).Single().transform.parent);
        }

        [Test]
        public void TheSwitchForCarriedLightsIsNamed()
        {
            AsoIntegrationScene.Main(config).gameObject.AddComponent<Rigidbody>();
            Setup.Setup(config);
            AsoForeign.Set(Switches(), "AutoUpdateVolumes", false);
            StringAssert.Contains("Auto Update Volumes", Setup.Missing(config).Single());
        }

        [Test]
        public void AScreenOfAnyShapeAndScaleIsCovered()
        {
            AsoScreen screen = AsoIntegrationScene.Screen(config, "Box", PrimitiveType.Cube, new Vector3(4f, 2f, 0.2f));
            screen.transform.rotation = Quaternion.Euler(10f, 40f, 0f);
            GameObject light = Setup.CreateAreaLight(screen);
            Assert.AreEqual(4f, light.transform.lossyScale.x, 0.001f);
            Assert.AreEqual(2f, light.transform.lossyScale.y, 0.001f);
            Assert.Less(Vector3.Distance(light.transform.position, screen.transform.TransformPoint(0f, 0f, -0.55f)), 0.001f, "in front of the box, not inside it");
        }

        [Test]
        public void ALightOfACarriedScreenMovesAlong()
        {
            AsoScreen screen = AsoIntegrationScene.Main(config);
            screen.gameObject.AddComponent<Rigidbody>();
            Component light = Setup.CreateAreaLight(screen).GetComponent(AsoForeign.Find(Light));
            Assert.IsTrue(AsoForeign.Get(light, DynamicField).boolValue);
            Assert.IsTrue(AsoForeign.Is(Switches(), "AutoUpdateVolumes", true));
        }

        [Test]
        public void TheCreatorPicksTheLights()
        {
            Component spot = Lamp(1, "Spot"), area = Lamp(2, "Area"), point = Lamp(0, "Point");
            AsoForeign.Set(spot, "Color", Color.black);
            Setup.Tick(config, spot, true);
            ShowsTheVideo(spot);
            Assert.IsTrue(AsoForeign.Is(spot, "Color", Color.white), "a black light shows no picture");
            Setup.Setup(config);
            Assert.AreSame(spot, Setup.Following(config).Single(), "the others were not picked");
            Assert.IsTrue(AsoForeign.Is(area, "Cookie", null));
            Assert.IsTrue(AsoForeign.Is(point, "Cookie", null));
            scene.Settled(Setup, config);
            Setup.Tick(config, spot, false);
            Assert.IsEmpty(Setup.Following(config));
            Assert.IsTrue(AsoForeign.Is(spot, "Cookie", null));
        }

        [Test]
        public void ALightThatStandsStillIsRepaired()
        {
            Setup.Setup(config);
            AsoForeign.Set(Switches(), "AutoUpdateTextures", false);
            Assert.IsNotEmpty(Setup.Missing(config));
            Setup.Setup(config);
            if (major == 3)
            {
                AsoForeign.Set(Setup.Following(config).Single(), "AutoUpdateCustomTexture", false);
                Assert.IsNotEmpty(Setup.Missing(config));
            }
            Setup.Setup(config);
            scene.Settled(Setup, config);
        }

        [Test]
        public void TheAverageColourNeedsATargetThatTheCreatorPicks()
        {
            Component average = scene.Add(Average), volume = scene.Add(Volume);
            Setup.Setup(config);
            Assert.AreEqual(Output, AsoForeign.Get(average, "TargetRenderTexture").objectReferenceValue);
            Assert.IsEmpty(Setup.Following(config), "the average colour is a light of its own");
            Assert.AreEqual(0, AsoForeign.Get(average, "TargetLightVolumes").arraySize);
            Assert.AreEqual(1, Setup.Notes(config).Count);
            Setup.ColourEverything(average);
            Assert.AreSame(volume, AsoForeign.Get(average, "TargetLightVolumes").GetArrayElementAtIndex(0).objectReferenceValue);
            Assert.IsEmpty(Setup.Notes(config));
            scene.Settled(Setup, config);
        }
    }

    public class AsoLightVolumesVersionTests
    {
        [Test]
        public void VersionOneOnlyHasTheAverageColour()
        {
            using (AsoIntegrationScene scene = AsoLightVolumesSetupTests.Version(1))
            {
                AsoConfig config = scene.Players.Add();
                AsoLightVolumesSetup setup = AsoIntegrationSetup.LightVolumes;
                Assert.AreEqual(1, setup.Major);
                Assert.IsFalse(setup.HasLights);
                Assert.AreEqual(1, setup.Notes(config).Count);
                setup.Setup(config);
                Component average = scene.Add("VRCLightVolumes.LightVolumeTVGI");
                Assert.IsNotEmpty(setup.Missing(config));
                setup.Setup(config);
                Assert.AreEqual(config.outputTexture, AsoForeign.Get(average, "TargetRenderTexture").objectReferenceValue);
                scene.Settled(setup, config);
            }
        }

        // In version 3 the setup writes Cookie and Projection; the component derives CustomTexture and ProjectionMode from them.
        [Test]
        public void TheInstalledComponentTakesThePictureOver()
        {
            AsoLightVolumesSetup setup = AsoIntegrationSetup.LightVolumes;
            using (AsoIntegrationScene scene = AsoIntegrationScene.Real(setup))
            {
                AsoConfig config = scene.Players.Add();
                setup.Setup(config);
                Component light = setup.Following(config).Single();
                light.GetType().GetMethod("EditorApplyAuthoringData", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(light, new object[] { true, false, false });
                foreach (string field in new[] { "Cookie", "CustomTexture" }) Assert.AreEqual(AsoPlayerTextures.Output(config), AsoForeign.Get(light, field).objectReferenceValue);
                foreach (string field in new[] { "Projection", "ProjectionMode" }) Assert.AreEqual(2, AsoForeign.Get(light, field).intValue);
                Assert.IsTrue(AsoForeign.Is(light, "AutoUpdateCustomTexture", true));
            }
        }
    }
}
