using System.Linq;
using Asoyon.Core;
using Asoyon.Editor;
using NUnit.Framework;
using UnityEngine;
using VRC.SDK3.Components;

namespace Asoyon.Tests
{
    [TestFixture(false, TestName = "stand-in")]
    [TestFixture(true, TestName = "installed")]
    public class AsoAudioLinkSetupTests
    {
        private readonly bool real;
        private AsoIntegrationScene scene;
        private Component link;
        private AsoConfig config;

        private static AsoAudioLinkSetup Setup => AsoIntegrationSetup.AudioLink;

        public AsoAudioLinkSetupTests(bool real)
        {
            this.real = real;
        }

        [SetUp]
        public void SetUp()
        {
            scene = real ? AsoIntegrationScene.Real(Setup) : new AsoIntegrationScene((Setup.Type, typeof(AsoAudioLinkStandIn)));
            config = scene.Players.Add();
            link = scene.Add(Setup.Type);
        }

        [TearDown]
        public void TearDown()
        {
            scene?.Dispose();
            scene = null;
        }

        private static AudioSource Source(AsoConfig player, string name)
        {
            return player.transform.Find("Audio/" + name).GetComponent<AudioSource>();
        }

        private static AsoAudio Audio(AsoConfig player)
        {
            return player.GetComponentInChildren<AsoAudio>(true);
        }

        [Test]
        public void AudioLinkListensToThePlayer()
        {
            Assert.IsNotEmpty(Setup.Missing(config));
            Setup.Setup(config);
            Assert.AreSame(link, Audio(config).audioLink);
            Assert.IsTrue(Audio(config).claimsAudioLink);
            Assert.IsTrue(AsoForeign.Is(link, "audioSource", Source(config, "Left")));
            Assert.IsTrue(AsoForeign.Is(link, "optionalRightAudioSource", Source(config, "Right")));
            Assert.IsTrue(AsoForeign.Is(link, "autoSetMediaState", false));
            scene.Settled(Setup, config);
        }

        [Test]
        public void TheUnityPlayerHasOneStereoSource()
        {
            config.defaultBackend = AsoBackendChoice.Unity;
            Setup.Setup(config);
            Assert.IsTrue(AsoForeign.Is(link, "audioSource", Source(config, "Center")));
            Assert.IsTrue(AsoForeign.Is(link, "optionalRightAudioSource", null));
        }

        [Test]
        public void OneUndoTakesTheSetupBack()
        {
            scene.Undone(Setup, config);
        }

        [Test]
        public void APlayerWithSpeakersForOneBackendConnects()
        {
            Object.DestroyImmediate(Source(config, "Left").gameObject);
            Object.DestroyImmediate(Source(config, "Right").gameObject);
            Setup.Setup(config);
            Assert.IsTrue(AsoForeign.Is(link, "audioSource", Source(config, "Center")));
            scene.Settled(Setup, config);
        }

        [Test]
        public void APlayerWithoutSpeakersLeavesAudioLinkAlone()
        {
            foreach (AsoSpeaker speaker in config.GetComponentsInChildren<AsoSpeaker>(true)) Object.DestroyImmediate(speaker);
            AudioSource music = new GameObject("Music").AddComponent<AudioSource>();
            AsoForeign.Set(link, "audioSource", music);
            Setup.Setup(config);
            Assert.IsTrue(AsoForeign.Is(link, "audioSource", music), "the source of the creator");
            Assert.IsEmpty(Setup.Missing(config), "the button cannot help here");
            Assert.IsNotEmpty(Setup.Notes(config));
        }

        [Test]
        public void AnAudioLinkThatIsSwitchedOffIsNoticed()
        {
            Setup.Setup(config);
            Assert.IsEmpty(Setup.Notes(config));
            link.gameObject.SetActive(false);
            Assert.IsNotEmpty(Setup.Notes(config));
        }

        [Test]
        public void ThePickedPlayerTakesAudioLinkFromTheOther()
        {
            AsoConfig second = scene.Players.Add();
            Setup.Setup(config);
            StringAssert.Contains(config.name, Setup.Missing(second).First());
            Setup.Setup(second);
            Assert.IsTrue(Audio(second).claimsAudioLink);
            Assert.IsFalse(Audio(config).claimsAudioLink);
            Assert.AreSame(link, Audio(config).audioLink, "it can still claim AudioLink while the world runs");
            Assert.IsTrue(AsoForeign.Is(link, "audioSource", Source(second, "Left")));
            scene.Settled(Setup, second);
        }

        [Test]
        public void ATapHearsAVProAndNothingElse()
        {
            Setup.Setup(config);
            Setup.KeepWhenMuted(config, true);
            AsoSpeaker tap = Setup.Taps(config).Single();
            AudioSource source = tap.GetComponent<AudioSource>();
            Assert.AreEqual(AsoSpeakerBackends.AVPro, tap.backends, "a second source of the Unity player gets the second audio track, not a copy");
            Assert.AreEqual(0f, source.spatialBlend);
            Assert.That(source.volume, Is.GreaterThan(0f).And.LessThanOrEqualTo(0.011f));
            Assert.IsFalse(source.playOnAwake);
            Assert.IsFalse(tap.GetComponent<VRCSpatialAudioSource>().EnableSpatialization);
            Assert.IsTrue(AsoForeign.Is(link, "audioSource", source));
            Assert.IsTrue(AsoForeign.Is(link, "optionalRightAudioSource", null));
            scene.Settled(Setup, config);

            Setup.KeepWhenMuted(config, false);
            Assert.IsEmpty(Setup.Taps(config));
            Assert.IsTrue(AsoForeign.Is(link, "audioSource", Source(config, "Left")));
            scene.Settled(Setup, config);
        }

        [Test]
        public void SpeakersOfTheCreatorGetTheirRole()
        {
            foreach (AsoSpeaker speaker in config.GetComponentsInChildren<AsoSpeaker>(true)) speaker.audioLinkRole = AsoAudioLinkRole.None;
            Assert.IsNotEmpty(Setup.Missing(config));
            Setup.Setup(config);
            Assert.AreEqual(AsoAudioLinkRole.Main, Source(config, "Left").GetComponent<AsoSpeaker>().audioLinkRole);
            Assert.AreEqual(AsoAudioLinkRole.Right, Source(config, "Right").GetComponent<AsoSpeaker>().audioLinkRole);
            Assert.AreEqual(AsoAudioLinkRole.Main, Source(config, "Center").GetComponent<AsoSpeaker>().audioLinkRole);
            scene.Settled(Setup, config);
        }

        [Test]
        public void TheBakeKeepsTheConnection()
        {
            Setup.Setup(config);
            Setup.KeepWhenMuted(config, true);
            AsoAudio audio = Audio(config);
            scene.Players.Bake();
            Assert.AreSame(link, audio.audioLink);
            Assert.IsTrue(audio.claimsAudioLink);
            CollectionAssert.Contains(audio.speakerAudioLinkRole, AsoK.SPK_ROLE_TAP);
        }

        [Test]
        public void ASceneWithoutAudioLinkGetsItsPrefab()
        {
            Object.DestroyImmediate(link.gameObject);
            Assert.IsNotEmpty(Setup.Missing(config));
            if (!real)
            {
                StringAssert.Contains("'AudioLink' is missing", Assert.Throws<AsoForeign.Unsupported>(() => Setup.Setup(config)).Message, "there is no prefab of a stand-in");
                return;
            }
            Setup.Setup(config);
            Assert.IsNotNull(Setup.InSceneOf(config));
            scene.Settled(Setup, config);
        }

        [Test]
        public void NothingIsLookedForWithoutThePackage()
        {
            AsoForeign.Find = name => null;
            foreach (AsoIntegration package in AsoIntegrationSetup.All) Assert.IsFalse(package.Installed, package.Name);
            AsoIntegrationSetup.SetupAll(config);
            Assert.IsNull(Audio(config).audioLink);
        }
    }
}
