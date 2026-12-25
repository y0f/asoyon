using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using Asoyon.Core;
using NUnit.Framework;
using UdonSharp;
using UnityEditor;
using UnityEngine;
using VRC.SDKBase;

namespace Asoyon.Tests
{
    // Runs AsoAudio as plain C#: delayed events do not fire in EditMode, so each test raises the timer entry points itself.
    public class AsoAudioTests
    {
        private const int Unity = AsoK.BACKEND_UNITY;
        private const int AVPro = AsoK.BACKEND_AVPRO;
        private const int OnUnity = 1 << AsoK.BACKEND_UNITY;
        private const int OnAVPro = 1 << AsoK.BACKEND_AVPRO;
        private const float TapVolume = 0.01f;
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

        private readonly List<UnityEngine.Object> made = new List<UnityEngine.Object>();
        private readonly List<AudioSource> sources = new List<AudioSource>();
        private readonly List<int> backends = new List<int>();
        private readonly List<int> roles = new List<int>();
        private GameObject root;
        private AsoAudio audio;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Audio");
            made.Add(root);
            audio = root.AddComponent<AsoAudio>();
            audio.defaultVolume = 0.5f;
            audio.defaultSpatial = true;
            audio.muteAudioLinkDuringSilence = true;
            sources.Clear();
            backends.Clear();
            roles.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (UnityEngine.Object item in made)
            {
                if (item != null) UnityEngine.Object.DestroyImmediate(item);
            }
            made.Clear();
        }

        private AudioSource Source(string name, float volume)
        {
            GameObject item = new GameObject(name);
            item.transform.SetParent(root.transform, false);
            AudioSource source = item.AddComponent<AudioSource>();
            source.volume = volume;
            return source;
        }

        private AudioSource Speaker(string name, int backendMask, int role)
        {
            AudioSource source = Source(name, role == AsoK.SPK_ROLE_TAP ? TapVolume : 1f);
            if (role == AsoK.SPK_ROLE_TAP) source.spatialBlend = 0f;
            sources.Add(source);
            backends.Add(backendMask);
            roles.Add(role);
            audio.speakers = sources.ToArray();
            audio.speakerBackends = backends.ToArray();
            audio.speakerAudioLinkRole = roles.ToArray();
            return source;
        }

        private AudioSource left, right, center;

        private void DefaultSpeakers()
        {
            left = Speaker("Left", OnAVPro, AsoK.SPK_ROLE_MAIN);
            right = Speaker("Right", OnAVPro, AsoK.SPK_ROLE_RIGHT);
            center = Speaker("Center", OnUnity, AsoK.SPK_ROLE_MAIN);
        }

        private void Bgm(params float[] volumes)
        {
            audio.bgmSources = new AudioSource[volumes.Length];
            for (int i = 0; i < volumes.Length; i++) audio.bgmSources[i] = Source("Bgm" + i, volumes[i]);
        }

        private void Advance(float seconds)
        {
            typeof(AsoAudio).GetMethod("AdvanceBgm", Hidden).Invoke(audio, new object[] { seconds });
        }

        private void LetResumeDelayPass()
        {
            typeof(AsoAudio).GetField("bgmResumeAt", Hidden).SetValue(audio, 0f);
            audio._BgmResume();
        }

        private bool Fading
        {
            get { return (bool)typeof(AsoAudio).GetField("bgmFading", Hidden).GetValue(audio); }
        }

        private float LastFadeTime
        {
            get { return (float)typeof(AsoAudio).GetField("bgmLastTime", Hidden).GetValue(audio); }
            set { typeof(AsoAudio).GetField("bgmLastTime", Hidden).SetValue(audio, value); }
        }

        private void FadeTick(float secondsSinceTheLast)
        {
            LastFadeTime = Time.time - secondsSinceTheLast;
            audio._BgmFade();
        }

        [Test]
        public void EverySpeakerIsSilentUntilABackendIsActive()
        {
            DefaultSpeakers();
            audio._SetMuted(false);
            Assert.IsTrue(left.mute);
            Assert.IsTrue(right.mute);
            Assert.IsTrue(center.mute);
        }

        [Test]
        public void DefaultsAreAppliedOnFirstUse()
        {
            DefaultSpeakers();
            left.spatialBlend = 0f;
            audio._OnBackendActive(Unity);
            Assert.AreEqual(0.5f, audio.Volume);
            Assert.IsFalse(audio.Muted);
            Assert.IsTrue(audio.Spatial);
            foreach (AudioSource speaker in sources)
            {
                Assert.AreEqual(0.25f, speaker.volume, 1e-6f, speaker.name);
                Assert.AreEqual(1f, speaker.spatialBlend, speaker.name);
            }
        }

        [TestCase(-1f, 0f)]
        [TestCase(0f, 0f)]
        [TestCase(0.5f, 0.5f)]
        [TestCase(1f, 1f)]
        [TestCase(2f, 1f)]
        [TestCase(float.NaN, 0f)]
        [TestCase(float.PositiveInfinity, 1f)]
        [TestCase(float.NegativeInfinity, 0f)]
        public void VolumeIsClampedAndAppliedSquared(float input, float expected)
        {
            DefaultSpeakers();
            audio._SetVolume(input);
            Assert.AreEqual(expected, audio.Volume);
            foreach (AudioSource speaker in sources) Assert.AreEqual(expected * expected, speaker.volume, 1e-6f, speaker.name);
        }

        [Test]
        public void ALevelScalesTheVolumeOfItsSpeakerOnly()
        {
            DefaultSpeakers();
            AudioSource tap = Speaker("Tap", OnAVPro, AsoK.SPK_ROLE_TAP);
            audio.speakerLevels = new[] { 0.3f, 1f };
            audio._SetVolume(0.5f);
            Assert.AreEqual(0.075f, left.volume, 1e-6f);
            Assert.AreEqual(0.25f, right.volume, 1e-6f);
            Assert.AreEqual(0.25f, center.volume, 1e-6f, "a speaker without a baked level plays in full");
            Assert.AreEqual(TapVolume, tap.volume);
        }

        [Test]
        public void TheActiveBackendPlaysAndTheOtherSetIsSilent()
        {
            DefaultSpeakers();
            AudioSource both = Speaker("Both", OnUnity | OnAVPro, AsoK.SPK_ROLE_NONE);
            AudioSource unbaked = Speaker("Unbaked", 0, AsoK.SPK_ROLE_NONE);

            audio._OnBackendActive(Unity);
            Assert.IsFalse(center.mute);
            Assert.IsTrue(left.mute);
            Assert.IsTrue(right.mute);
            Assert.IsFalse(both.mute);
            Assert.IsFalse(unbaked.mute);

            audio._OnBackendActive(AVPro);
            Assert.IsTrue(center.mute);
            Assert.IsFalse(left.mute);
            Assert.IsFalse(right.mute);
            Assert.IsFalse(both.mute);
            Assert.IsFalse(unbaked.mute);

            audio._OnBackendActive(AsoK.BACKEND_SIM);
            Assert.IsTrue(center.mute);
            Assert.IsTrue(left.mute);
            Assert.IsTrue(both.mute);
            Assert.IsFalse(unbaked.mute);
        }

        [TestCase(0)]
        [TestCase(-1)]
        [TestCase(31)]
        [TestCase(32)]
        [TestCase(33)]
        [TestCase(int.MaxValue)]
        public void AnUnknownBackendKindSilencesEverySpeaker(int kind)
        {
            DefaultSpeakers();
            AudioSource unbaked = Speaker("Unbaked", 0, AsoK.SPK_ROLE_NONE);
            audio._OnBackendActive(Unity);
            audio._OnBackendActive(kind);
            foreach (AudioSource speaker in sources) Assert.IsTrue(speaker.mute, speaker.name);
            Assert.IsTrue(unbaked.mute);
        }

        [Test]
        public void MuteCoversTheActiveSetAndUnmuteLeavesTheOtherSetSilent()
        {
            DefaultSpeakers();
            audio._OnBackendActive(AVPro);
            audio._SetMuted(true);
            Assert.IsTrue(audio.Muted);
            foreach (AudioSource speaker in sources) Assert.IsTrue(speaker.mute, speaker.name);

            audio._SetMuted(false);
            Assert.IsFalse(left.mute);
            Assert.IsFalse(right.mute);
            Assert.IsTrue(center.mute);

            audio._SetMuted(true);
            audio._OnBackendActive(Unity);
            Assert.IsTrue(center.mute, "a backend switch must not unmute a muted viewer");
        }

        [Test]
        public void TheMuteKeyMutesAndUnmutes()
        {
            audio._SetVolume(0.3f);
            audio._ToggleMute();
            Assert.IsTrue(audio.Muted);
            audio._ToggleMute();
            Assert.IsFalse(audio.Muted);
            Assert.AreEqual(0.3f, audio.Volume);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void UnmutingAfterADragToZeroGoesBackToTheVolumeBeforeTheDrag(bool muted)
        {
            audio._SetVolume(0.7f);
            Thread.Sleep(1100);
            foreach (float at in new[] { 0.4f, 0.1f, 0.01f, 0f }) audio._SetVolume(at);
            audio._SetMuted(muted);
            audio._ToggleMute();
            Assert.IsFalse(audio.Muted);
            Assert.AreEqual(0.7f, audio.Volume);
        }

        [TestCase(0.4f, 0.4f)]
        [TestCase(0f, 0.5f)]
        public void UnmutingAVolumeOfZeroFromAnEarlierVisitTakesTheDefault(float byDefault, float expected)
        {
            audio.defaultVolume = byDefault;
            audio._SetVolume(0f);
            audio._ToggleMute();
            Assert.IsFalse(audio.Muted);
            Assert.AreEqual(expected, audio.Volume);
        }

        [Test]
        public void WithoutSpatialAudioLeftAndRightStayApart()
        {
            DefaultSpeakers();
            AudioSource tap = Speaker("Tap", OnAVPro, AsoK.SPK_ROLE_TAP);
            audio.speakerSides = new[] { -1, 1, 0, -1 };
            audio._SetSpatial(false);
            Assert.AreEqual(new[] { -1f, 1f, 0f, 0f }, new[] { left.panStereo, right.panStereo, center.panStereo, tap.panStereo });
            audio._SetSpatial(true);
            Assert.AreEqual(new[] { 0f, 0f, 0f }, new[] { left.panStereo, right.panStereo, center.panStereo }, "their place in the world tells them apart");
        }

        [Test]
        public void SpatialSwitchesTheBlendOfEverySpeaker()
        {
            DefaultSpeakers();
            audio._SetSpatial(false);
            Assert.IsFalse(audio.Spatial);
            foreach (AudioSource speaker in sources) Assert.AreEqual(0f, speaker.spatialBlend, speaker.name);
            audio._SetSpatial(true);
            foreach (AudioSource speaker in sources) Assert.AreEqual(1f, speaker.spatialBlend, speaker.name);
        }

        [Test]
        public void ATapKeepsItsVolumeBlendAndIgnoresTheViewersMute()
        {
            WireAudioLink();
            DefaultSpeakers();
            AudioSource tap = Speaker("Tap", OnAVPro, AsoK.SPK_ROLE_TAP);
            LinkSource = left;
            audio._OnBackendActive(AVPro);
            audio._OnMediaState(AsoK.AL_PLAYING, 0f, AsoK.AL_LOOP_NONE);

            audio._SetVolume(0f);
            audio._SetSpatial(true);
            audio._SetMuted(true);
            Assert.AreEqual(TapVolume, tap.volume);
            Assert.AreEqual(0f, tap.spatialBlend);
            Assert.IsFalse(tap.mute);
            Assert.IsTrue(left.mute);
        }

        [TestCase(AsoK.AL_NONE, true)]
        [TestCase(AsoK.AL_PLAYING, false)]
        [TestCase(AsoK.AL_PAUSED, true)]
        [TestCase(AsoK.AL_STOPPED, true)]
        [TestCase(AsoK.AL_LOADING, true)]
        [TestCase(AsoK.AL_STREAMING, false)]
        [TestCase(AsoK.AL_ERROR, true)]
        [TestCase(99, true)]
        public void ATapIsMutedWhileNothingPlays(int state, bool muted)
        {
            WireAudioLink();
            DefaultSpeakers();
            AudioSource tap = Speaker("Tap", OnAVPro, AsoK.SPK_ROLE_TAP);
            LinkSource = left;
            audio._OnBackendActive(AVPro);
            Assert.IsTrue(tap.mute, "before the first media state");
            audio._OnMediaState(AsoK.AL_PLAYING, 0f, AsoK.AL_LOOP_NONE);
            Assert.IsFalse(tap.mute);
            audio._OnMediaState(state, 0f, AsoK.AL_LOOP_NONE);
            Assert.AreEqual(muted, tap.mute);
            Assert.IsFalse(left.mute, "silence only concerns taps");
        }

        [Test]
        public void ATapStaysOpenWhenSilenceMutingIsOffButNotForAnotherBackend()
        {
            WireAudioLink();
            audio.muteAudioLinkDuringSilence = false;
            DefaultSpeakers();
            AudioSource tap = Speaker("Tap", OnAVPro, AsoK.SPK_ROLE_TAP);
            LinkSource = left;
            audio._OnBackendActive(AVPro);
            Assert.IsFalse(tap.mute);
            audio._OnBackendActive(Unity);
            Assert.IsTrue(tap.mute);
        }

        [Test]
        public void ATapThatNoAudioLinkReadsStaysMuted()
        {
            audio.muteAudioLinkDuringSilence = false;
            DefaultSpeakers();
            AudioSource tap = Speaker("Tap", OnAVPro, AsoK.SPK_ROLE_TAP);
            audio._OnBackendActive(AVPro);
            audio._OnMediaState(AsoK.AL_PLAYING, 0f, AsoK.AL_LOOP_NONE);
            Assert.IsTrue(tap.mute);
            audio._SetMuted(true);
            audio._SetMuted(false);
            Assert.IsTrue(tap.mute);
            Assert.IsFalse(left.mute);
        }

        [TestCase(1.5f, 1.5f)]
        [TestCase(0.25f, 0.25f)]
        [TestCase(0f, 1f)]
        [TestCase(-2f, 1f)]
        [TestCase(float.NaN, 1f)]
        [TestCase(10f, 3f)]
        [TestCase(float.PositiveInfinity, 3f)]
        public void PitchReachesTheActiveSpeakersOnly(float input, float expected)
        {
            DefaultSpeakers();
            AudioSource tap = Speaker("Tap", OnUnity, AsoK.SPK_ROLE_TAP);
            audio._OnBackendActive(Unity);
            audio._SetPitch(input);
            Assert.AreEqual(expected, center.pitch);
            Assert.AreEqual(expected, tap.pitch);
            Assert.AreEqual(1f, left.pitch);
            Assert.AreEqual(1f, right.pitch);
        }

        [Test]
        public void ABackendSwitchResetsThePitch()
        {
            DefaultSpeakers();
            audio._OnBackendActive(Unity);
            audio._SetPitch(2f);
            audio._OnBackendActive(AVPro);
            foreach (AudioSource speaker in sources) Assert.AreEqual(1f, speaker.pitch, speaker.name);
            audio._OnBackendActive(Unity);
            Assert.AreEqual(1f, center.pitch);
        }

        [Test]
        public void BgmDucksWhileAudibleAndReturnsToTheVolumeItHad()
        {
            Bgm(0.3f, 0.8f);
            audio._OnAudible(true);
            Assert.AreEqual(0f, audio.bgmSources[0].volume);
            Assert.AreEqual(0f, audio.bgmSources[1].volume);

            audio._OnAudible(false);
            Assert.AreEqual(0f, audio.bgmSources[0].volume, "the resume waits for its timer");
            audio._BgmResume();
            Assert.AreEqual(0.3f, audio.bgmSources[0].volume, 1e-6f);
            Assert.AreEqual(0.8f, audio.bgmSources[1].volume, 1e-6f);
        }

        [Test]
        public void BgmFadesAtTheConfiguredRate()
        {
            audio.bgmFadeSeconds = 2f;
            Bgm(0.8f);
            AudioSource bgm = audio.bgmSources[0];
            audio._OnAudible(true);
            Assert.AreEqual(0.8f, bgm.volume, 1e-6f);
            Advance(0.5f);
            Assert.AreEqual(0.6f, bgm.volume, 1e-6f);
            Advance(1f);
            Assert.AreEqual(0.2f, bgm.volume, 1e-6f);
            Advance(5f);
            Assert.AreEqual(0f, bgm.volume);

            audio._OnAudible(false);
            audio._BgmResume();
            Advance(1f);
            Assert.AreEqual(0.4f, bgm.volume, 1e-6f);
            Advance(1f);
            Assert.AreEqual(0.8f, bgm.volume, 1e-6f);
        }

        [Test]
        public void TheFadeLoopStepsByElapsedTimeAndStopsAtTheTarget()
        {
            audio.bgmFadeSeconds = 2f;
            Bgm(0.8f);
            AudioSource bgm = audio.bgmSources[0];
            audio._OnAudible(true);
            Assert.IsTrue(Fading);

            FadeTick(0.5f);
            Assert.AreEqual(0.6f, bgm.volume, 1e-3f);
            Assert.IsTrue(Fading);
            Assert.AreEqual(Time.time, LastFadeTime, 1e-3f);

            audio._BgmFade();
            Assert.AreEqual(0.6f, bgm.volume, 0.02f, "a tick counts only the time since the last one");

            FadeTick(1f);
            Assert.AreEqual(0.2f, bgm.volume, 0.02f);
            Assert.IsTrue(Fading);

            FadeTick(1f);
            Assert.AreEqual(0f, bgm.volume);
            Assert.IsFalse(Fading);

            bgm.volume = 0.5f;
            FadeTick(1f);
            Assert.AreEqual(0.5f, bgm.volume, "a late timer after the loop has ended");

            audio._OnAudible(false);
            LetResumeDelayPass();
            Assert.IsTrue(Fading);
            FadeTick(1f);
            Assert.AreEqual(0.4f, bgm.volume, 1e-3f);
            FadeTick(1f);
            Assert.AreEqual(0.8f, bgm.volume, 1e-6f);
            Assert.IsFalse(Fading);
        }

        [Test]
        public void ARunningFadeLoopIsNotRestartedButALostOneIs()
        {
            audio.bgmFadeSeconds = 2f;
            Bgm(0.8f);
            audio._OnAudible(true);
            float recent = Time.time - 0.5f;
            LastFadeTime = recent;
            audio._OnAudible(false);
            LetResumeDelayPass();
            Assert.IsTrue(Fading);
            Assert.AreEqual(recent, LastFadeTime, "the running loop keeps its clock");

            LastFadeTime = Time.time - 1.5f;
            audio._OnAudible(true);
            Assert.IsTrue(Fading);
            Assert.AreEqual(Time.time, LastFadeTime, 1e-3f, "a loop silent for over a second starts again");
        }

        [Test]
        public void BgmResumeWaitsForTheDelayOfTheLastSilence()
        {
            audio.bgmResumeDelay = 3f;
            Bgm(0.8f);
            AudioSource bgm = audio.bgmSources[0];
            audio._OnAudible(true);
            audio._OnAudible(false);
            audio._BgmResume();
            Assert.AreEqual(0f, bgm.volume, "a timer that arrives before the delay has passed");
            LetResumeDelayPass();
            Assert.AreEqual(0.8f, bgm.volume, 1e-6f);
        }

        [Test]
        public void BgmDoesNotResumeWhenMediaIsAudibleAgain()
        {
            Bgm(0.8f);
            AudioSource bgm = audio.bgmSources[0];
            audio._OnAudible(true);
            audio._OnAudible(false);
            audio._OnAudible(true);
            LetResumeDelayPass();
            Assert.AreEqual(0f, bgm.volume);
        }

        [Test]
        public void BgmKeepsItsOriginalVolumeWhenDuckedAgainMidFade()
        {
            audio.bgmFadeSeconds = 2f;
            Bgm(0.8f);
            AudioSource bgm = audio.bgmSources[0];
            audio._OnAudible(true);
            Advance(1f);
            audio._OnAudible(false);
            LetResumeDelayPass();
            Advance(0.5f);
            Assert.AreEqual(0.6f, bgm.volume, 1e-6f);
            audio._OnAudible(true);
            Advance(5f);
            Assert.AreEqual(0f, bgm.volume);
            audio._OnAudible(false);
            LetResumeDelayPass();
            Advance(5f);
            Assert.AreEqual(0.8f, bgm.volume, 1e-6f);
        }

        [Test]
        public void BgmFollowsTheViewersMute()
        {
            Bgm(0.8f);
            AudioSource bgm = audio.bgmSources[0];
            audio._SetMuted(true);
            audio._OnAudible(true);
            Assert.AreEqual(0.8f, bgm.volume, 1e-6f, "muted media is not audible");
            audio._SetMuted(false);
            Assert.AreEqual(0f, bgm.volume);
            audio._SetMuted(true);
            LetResumeDelayPass();
            Assert.AreEqual(0.8f, bgm.volume, 1e-6f);
        }

        [Test]
        public void BgmReturnsWhenTheViewerTurnsTheVolumeToZero()
        {
            Bgm(0.8f);
            AudioSource bgm = audio.bgmSources[0];
            audio._OnAudible(true);
            Assert.AreEqual(0f, bgm.volume);
            audio._SetVolume(0f);
            LetResumeDelayPass();
            Assert.AreEqual(0.8f, bgm.volume, 1e-6f);
            audio._SetVolume(0.1f);
            Assert.AreEqual(0f, bgm.volume);
        }

        private void ViewerAt(Func<float> distance, Action body)
        {
            Func<VRCPlayerApi> localBefore = Networking._LocalPlayer;
            Func<VRCPlayerApi, Vector3> positionBefore = VRCPlayerApi._GetPosition;
            VRCPlayerApi me = new VRCPlayerApi { gameObject = root };
            typeof(VRCPlayerApi).GetField("_isValid", Hidden).SetValue(me, true);
            Networking._LocalPlayer = () => me;
            VRCPlayerApi._GetPosition = _ => new Vector3(distance(), 0f, 0f);
            try
            {
                body();
            }
            finally
            {
                Networking._LocalPlayer = localBefore;
                VRCPlayerApi._GetPosition = positionBefore;
            }
        }

        [Test]
        public void BgmPlaysWhereNoSpeakerOfTheActiveBackendReaches()
        {
            DefaultSpeakers();
            foreach (AudioSource speaker in sources) speaker.maxDistance = 40f;
            center.maxDistance = 500f;
            Speaker("Tap", OnAVPro, AsoK.SPK_ROLE_TAP).maxDistance = 500f;
            Bgm(0.8f);
            AudioSource bgm = audio.bgmSources[0];
            float distance = 41f;
            ViewerAt(() => distance, () =>
            {
                audio._OnBackendActive(AVPro);
                audio._OnAudible(true);
                Assert.AreEqual(0.8f, bgm.volume, 1e-6f, "out of reach");

                distance = 39f;
                audio._BgmListen();
                Assert.AreEqual(0f, bgm.volume, "walked in");

                distance = 43f;
                audio._BgmListen();
                LetResumeDelayPass();
                Assert.AreEqual(0f, bgm.volume, "a step over the edge changes nothing");

                distance = 45f;
                audio._BgmListen();
                LetResumeDelayPass();
                Assert.AreEqual(0.8f, bgm.volume, 1e-6f, "walked out");

                audio._SetSpatial(false);
                Assert.AreEqual(0f, bgm.volume, "the same sound everywhere");
                audio._SetSpatial(true);
                LetResumeDelayPass();
                Assert.AreEqual(0.8f, bgm.volume, 1e-6f);

                audio._OnBackendActive(Unity);
                Assert.AreEqual(0f, bgm.volume, "the other backend has a speaker that reaches further");
            });
        }

        [Test]
        public void TheBakedReachComesBeforeTheOneOfTheSource()
        {
            DefaultSpeakers();
            foreach (AudioSource speaker in sources) speaker.maxDistance = 500f;
            audio.speakerReach = new[] { 10f, 10f, 0f };
            Bgm(0.8f);
            ViewerAt(() => 20f, () =>
            {
                audio._OnBackendActive(AVPro);
                audio._OnAudible(true);
                Assert.AreEqual(0.8f, audio.bgmSources[0].volume, 1e-6f);
                audio._OnBackendActive(Unity);
                Assert.AreEqual(0f, audio.bgmSources[0].volume, "no baked reach");
            });
        }

        [Test]
        public void ABgmVolumeChangedWhileNotDuckedIsTheOneRestored()
        {
            Bgm(0.8f);
            AudioSource bgm = audio.bgmSources[0];
            audio._OnAudible(true);
            audio._OnAudible(false);
            LetResumeDelayPass();
            bgm.volume = 0.4f;
            audio._OnAudible(true);
            audio._OnAudible(false);
            LetResumeDelayPass();
            Assert.AreEqual(0.4f, bgm.volume, 1e-6f);
        }

        [Test]
        public void UnbakedAndMissingReferencesAreTolerated()
        {
            audio._SetVolume(0.7f);
            audio._SetMuted(true);
            audio._SetMuted(false);
            audio._SetSpatial(false);
            audio._SetPitch(1.5f);
            audio._OnBackendActive(Unity);
            audio._OnMediaState(AsoK.AL_PLAYING, 0.5f, AsoK.AL_LOOP_ALL);
            audio._OnAudible(true);
            audio._OnAudible(false);
            audio._BgmResume();
            audio._BgmFade();
            audio._ClaimAudioLink();
            Assert.AreEqual(0.7f, audio.Volume);
        }

        [Test]
        public void ANullOrDestroyedSpeakerIsSkipped()
        {
            DefaultSpeakers();
            Bgm(0.8f, 0.6f);
            audio.speakers[1] = null;
            audio.speakerBackends = new[] { OnAVPro };
            audio.speakerAudioLinkRole = new int[0];
            UnityEngine.Object.DestroyImmediate(audio.bgmSources[0].gameObject);
            audio._OnBackendActive(AVPro);
            UnityEngine.Object.DestroyImmediate(center.gameObject);

            audio._SetVolume(1f);
            audio._SetMuted(true);
            audio._SetSpatial(false);
            audio._SetPitch(2f);
            audio._OnBackendActive(Unity);
            audio._OnAudible(true);
            audio._SetMuted(false);
            audio._OnBackendActive(AVPro);
            Assert.AreEqual(1f, left.volume);
            Assert.IsFalse(left.mute);
            Assert.AreEqual(0f, audio.bgmSources[1].volume);
        }

        [Test]
        public void TheSpeakerPartIsAThreeDimensionalSourceThatKeepsStereo()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Packages/io.github.y0f.asoyon/Runtime/Prefabs/Parts/Speaker.prefab");
            Assert.IsNotNull(prefab);
            Assert.AreEqual(0, prefab.transform.childCount);
            Assert.AreEqual(4, prefab.GetComponents<Component>().Length);
            Assert.IsNotNull(prefab.GetComponent<AsoSpeaker>());

            AudioSource source = prefab.GetComponent<AudioSource>();
            Assert.IsNotNull(source);
            Assert.IsNull(source.clip);
            Assert.IsTrue(source.playOnAwake, "an AVPro speaker only outputs through a playing AudioSource");
            Assert.IsFalse(source.loop);
            Assert.IsFalse(source.mute);
            Assert.AreEqual(1f, source.pitch);
            Assert.AreEqual(1f, source.spatialBlend);
            Assert.AreEqual(0f, source.dopplerLevel);
            Assert.AreEqual(0.25f, source.volume, 1e-6f);

            VRC.SDK3.Components.VRCSpatialAudioSource spatial = prefab.GetComponent<VRC.SDK3.Components.VRCSpatialAudioSource>();
            Assert.IsNotNull(spatial);
            Assert.IsFalse(spatial.EnableSpatialization, "the spatializer folds stereo to mono");
            Assert.IsTrue(spatial.UseAudioSourceVolumeCurve);
        }

        private const string RequireAudioLink = "ASOYON_REQUIRE_AUDIOLINK";
        private static readonly Type LinkType = Type.GetType("AudioLink.AudioLink, AudioLink");
        private UdonSharpBehaviour link;
        private Material linkMaterial;

        // The test assembly has no reference to AudioLink, which is optional; these tests run when it is installed.
        private void WireAudioLink()
        {
            if (LinkType == null)
            {
                if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable(RequireAudioLink))) Assert.Fail(RequireAudioLink + " is set but AudioLink is not installed");
                Assert.Ignore("AudioLink is not installed");
            }
            GameObject item = new GameObject("AudioLink");
            made.Add(item);
            link = (UdonSharpBehaviour)item.AddComponent(LinkType);
            linkMaterial = new Material(Shader.Find("AudioLink/Internal/AudioLink"));
            made.Add(linkMaterial);
            LinkType.GetField("audioMaterial").SetValue(link, linkMaterial);
            LinkType.GetField("autoSetMediaState").SetValue(link, true);
            audio.audioLink = link;
        }

        private AudioSource LinkSource
        {
            get { return (AudioSource)LinkType.GetField("audioSource").GetValue(link); }
            set { LinkType.GetField("audioSource").SetValue(link, value); }
        }

        private AudioSource LinkRight
        {
            get { return (AudioSource)LinkType.GetField("optionalRightAudioSource").GetValue(link); }
        }

        private void AssertMedia(float volume, float playing, float time, float loop)
        {
            Assert.AreEqual(volume, linkMaterial.GetFloat("_MediaVolume"), 1e-6f, "volume");
            Assert.AreEqual(playing, linkMaterial.GetFloat("_MediaPlaying"), "playing");
            Assert.AreEqual(time, linkMaterial.GetFloat("_MediaTime"), 1e-6f, "time");
            Assert.AreEqual(loop, linkMaterial.GetFloat("_MediaLoop"), "loop");
        }

        private void ScrambleMedia()
        {
            linkMaterial.SetFloat("_MediaVolume", 0.9f);
            linkMaterial.SetFloat("_MediaPlaying", 6f);
            linkMaterial.SetFloat("_MediaTime", 0.9f);
            linkMaterial.SetFloat("_MediaLoop", 4f);
        }

        [Test]
        public void AudioLinkIsClaimedAtStartAndItsAutomaticStateIsTurnedOff()
        {
            WireAudioLink();
            DefaultSpeakers();
            audio.claimsAudioLink = true;
            LinkSource = Source("Foreign", 1f);
            audio._OnAudible(false);
            Assert.AreSame(left, LinkSource);
            Assert.AreSame(right, LinkRight);
            Assert.IsFalse((bool)LinkType.GetField("autoSetMediaState").GetValue(link));
            AssertMedia(0.5f, 0f, 0f, 0f);
        }

        [Test]
        public void AudioLinkOfAnotherPlayerIsLeftAlone()
        {
            WireAudioLink();
            DefaultSpeakers();
            AudioSource foreign = Source("Foreign", 1f);
            LinkSource = foreign;
            ScrambleMedia();

            audio._OnBackendActive(AVPro);
            audio._SetVolume(0.2f);
            audio._SetMuted(true);
            audio._OnMediaState(AsoK.AL_PLAYING, 0.5f, AsoK.AL_LOOP_ALL);
            Assert.AreSame(foreign, LinkSource);
            Assert.IsNull(LinkRight);
            AssertMedia(0.9f, 6f, 0.9f, 4f);
            Assert.IsFalse((bool)LinkType.GetField("autoSetMediaState").GetValue(link), "every wired player turns it off");

            audio._ClaimAudioLink();
            Assert.AreSame(left, LinkSource);
            Assert.AreSame(right, LinkRight);
            AssertMedia(0f, 1f, 0.5f, 1f);
        }

        [Test]
        public void ATapIsMutedUnlessThisPlayerFeedsAudioLink()
        {
            WireAudioLink();
            DefaultSpeakers();
            AudioSource tap = Speaker("Tap", OnAVPro, AsoK.SPK_ROLE_TAP);
            LinkSource = Source("Foreign", 1f);

            audio._OnBackendActive(AVPro);
            audio._OnMediaState(AsoK.AL_PLAYING, 0f, AsoK.AL_LOOP_NONE);
            Assert.IsTrue(tap.mute);
            audio._SetMuted(true);
            Assert.IsTrue(tap.mute, "a muted viewer must not hear a tap that no lighting uses");

            audio._ClaimAudioLink();
            Assert.AreSame(tap, LinkSource);
            Assert.IsFalse(tap.mute);
            Assert.IsTrue(left.mute);
        }

        [Test]
        public void ATapOpensWhenThePlayerClaimsAudioLinkAtStart()
        {
            WireAudioLink();
            audio.muteAudioLinkDuringSilence = false;
            audio.claimsAudioLink = true;
            DefaultSpeakers();
            AudioSource tap = Speaker("Tap", OnAVPro, AsoK.SPK_ROLE_TAP);
            LinkSource = Source("Foreign", 1f);
            audio._OnBackendActive(AVPro);
            Assert.AreSame(tap, LinkSource);
            Assert.IsFalse(tap.mute);
        }

        [Test]
        public void ATapOpensWhenABackendSwitchMakesItTheSource()
        {
            WireAudioLink();
            audio.muteAudioLinkDuringSilence = false;
            DefaultSpeakers();
            AudioSource tap = Speaker("Tap", OnAVPro, AsoK.SPK_ROLE_TAP);
            LinkSource = center;
            audio._OnBackendActive(Unity);
            Assert.IsTrue(tap.mute);
            audio._OnBackendActive(AVPro);
            Assert.AreSame(tap, LinkSource);
            Assert.IsFalse(tap.mute);
        }

        [Test]
        public void AnUnsetAudioLinkSourceIsNotTaken()
        {
            WireAudioLink();
            DefaultSpeakers();
            audio._OnBackendActive(Unity);
            Assert.IsNull(LinkSource);
        }

        [Test]
        public void TheAudioLinkSourceFollowsTheBackend()
        {
            WireAudioLink();
            DefaultSpeakers();
            LinkSource = center;

            audio._OnBackendActive(AVPro);
            Assert.AreSame(left, LinkSource);
            Assert.AreSame(right, LinkRight);

            audio._OnBackendActive(Unity);
            Assert.AreSame(center, LinkSource);
            Assert.IsNull(LinkRight, "one stereo source: AudioLink reads its second channel");
        }

        [Test]
        public void ATapIsTheAudioLinkSourceOfItsBackendAndHasNoRightPartner()
        {
            WireAudioLink();
            DefaultSpeakers();
            AudioSource tap = Speaker("Tap", OnAVPro, AsoK.SPK_ROLE_TAP);
            LinkSource = center;

            audio._OnBackendActive(AVPro);
            Assert.AreSame(tap, LinkSource);
            Assert.IsNull(LinkRight);

            audio._OnBackendActive(Unity);
            Assert.AreSame(center, LinkSource);
        }

        [Test]
        public void ABackendWithoutAnAudioLinkSpeakerKeepsTheClaim()
        {
            WireAudioLink();
            left = Speaker("Left", OnAVPro, AsoK.SPK_ROLE_MAIN);
            center = Speaker("Center", OnUnity, AsoK.SPK_ROLE_NONE);
            LinkSource = left;

            audio._OnBackendActive(Unity);
            Assert.AreSame(left, LinkSource);
            audio._SetVolume(0.3f);
            Assert.AreEqual(0.3f, linkMaterial.GetFloat("_MediaVolume"), 1e-6f);
            audio._OnBackendActive(AVPro);
            Assert.AreSame(left, LinkSource);
        }

        [Test]
        public void VolumeAndMuteReachAudioLink()
        {
            WireAudioLink();
            DefaultSpeakers();
            LinkSource = center;
            audio._SetVolume(0.6f);
            Assert.AreEqual(0.6f, linkMaterial.GetFloat("_MediaVolume"), 1e-6f, "the perceptual value, not the gain");
            audio._SetMuted(true);
            Assert.AreEqual(0f, linkMaterial.GetFloat("_MediaVolume"));
            audio._SetMuted(false);
            Assert.AreEqual(0.6f, linkMaterial.GetFloat("_MediaVolume"), 1e-6f);
        }

        [TestCase(AsoK.AL_PLAYING, 0.25f, AsoK.AL_LOOP_ONE, 1f, 0.25f, 2f)]
        [TestCase(AsoK.AL_STREAMING, 0f, AsoK.AL_LOOP_RANDOM_ALL, 5f, 0f, 4f)]
        [TestCase(AsoK.AL_ERROR, 1f, AsoK.AL_LOOP_NONE, 6f, 1f, 0f)]
        [TestCase(7, float.NaN, 5, 0f, 0f, 0f)]
        [TestCase(-1, 2f, -1, 0f, 1f, 0f)]
        [TestCase(int.MinValue, float.NegativeInfinity, int.MaxValue, 0f, 0f, 0f)]
        public void TheMediaStateReachesAudioLinkInRange(int state, float progress, int loop, float playing, float time, float looping)
        {
            WireAudioLink();
            DefaultSpeakers();
            LinkSource = center;
            ScrambleMedia();
            audio._OnMediaState(state, progress, loop);
            Assert.AreEqual(playing, linkMaterial.GetFloat("_MediaPlaying"));
            Assert.AreEqual(time, linkMaterial.GetFloat("_MediaTime"), 1e-6f);
            Assert.AreEqual(looping, linkMaterial.GetFloat("_MediaLoop"));
        }

        [Test]
        public void TheMediaStateIsPushedAgainAfterABackendSwitch()
        {
            WireAudioLink();
            DefaultSpeakers();
            LinkSource = center;
            audio._OnBackendActive(Unity);
            audio._SetVolume(0.7f);
            audio._OnMediaState(AsoK.AL_PAUSED, 0.4f, AsoK.AL_LOOP_RANDOM);
            ScrambleMedia();
            LinkType.GetField("autoSetMediaState").SetValue(link, true);

            audio._OnBackendActive(AVPro);
            AssertMedia(0.7f, 2f, 0.4f, 3f);
            Assert.IsFalse((bool)LinkType.GetField("autoSetMediaState").GetValue(link));
        }
    }
}
