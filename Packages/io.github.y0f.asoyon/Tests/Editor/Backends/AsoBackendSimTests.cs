using System.Collections.Generic;
using Asoyon.Core;
using NUnit.Framework;
using UnityEngine;

namespace Asoyon.Tests
{
    public class AsoBackendSimTests : AsoBackendRig
    {
        private AsoProbeSim sim;
        private List<string> events;

        [SetUp]
        public void MakeSim()
        {
            sim = NewObject("Sim").AddComponent<AsoProbeSim>();
            sim.kind = AsoK.BACKEND_SIM;
            sim.loadDelay = 0.5f;
            sim.duration = 10f;
            events = sim.events;
            sim._SetActive(true);
        }

        private void Load(int serial)
        {
            sim._Load(Url("https://example.com/a.mp4"), serial);
        }

        private void LoadAndPlay(int serial)
        {
            Load(serial);
            sim._Advance(sim.loadDelay);
            sim._Play();
            events.Clear();
        }

        [Test]
        public void ALoadBecomesReadyAfterTheDelay()
        {
            Load(3);
            sim._Advance(0.4f);
            Assert.IsEmpty(events);
            Assert.IsFalse(sim._IsReady());
            sim._Advance(0.2f);
            CollectionAssert.AreEqual(new[] { "ready 3" }, events);
            Assert.IsTrue(sim._IsReady());
            Assert.AreEqual(10f, sim._Duration());
            Assert.AreEqual(1920, sim._Width());
            Assert.AreEqual(1080, sim._Height());
            Assert.AreEqual(1, sim.loadCount);
        }

        [Test]
        public void TheOutcomesAreTakenInOrder()
        {
            sim.outcomes = new[] { 4, AsoBackendSim.OUTCOME_SILENT, 3, AsoBackendSim.OUTCOME_READY };
            for (int serial = 1; serial <= 5; serial++)
            {
                Load(serial);
                sim._Advance(60f);
            }
            CollectionAssert.AreEqual(new[] { "error 1 4", "error 3 3", "ready 4", "ready 5" }, events);
        }

        [Test]
        public void PlaybackAdvancesWithTheSpeed()
        {
            sim._SetSpeed(1.5f);
            LoadAndPlay(1);
            Assert.IsTrue(sim._IsPlaying());
            sim._Advance(2f);
            Assert.AreEqual(3f, sim._Time(), 1e-4f);
            sim._SetSpeed(0.5f);
            sim._Advance(2f);
            Assert.AreEqual(4f, sim._Time(), 1e-4f);
            sim._Pause();
            sim._Advance(2f);
            Assert.AreEqual(4f, sim._Time(), 1e-4f);
            Assert.IsFalse(sim._IsPlaying());
        }

        [Test]
        public void TheFixedRateKindKeepsTheSpeedOfTheLoad()
        {
            sim.speedNeedsReload = true;
            Assert.IsTrue(sim._SpeedNeedsReload());
            sim._SetSpeed(2f);
            LoadAndPlay(1);
            sim._SetSpeed(1f);
            sim._Advance(1f);
            Assert.AreEqual(2f, sim._Time(), 1e-4f, "a speed set after the load is ignored");
            LoadAndPlay(2);
            sim._Advance(1f);
            Assert.AreEqual(1f, sim._Time(), 1e-4f, "the next load opens with the speed set last");
        }

        [Test]
        public void TheFirstPlayRaisesStart()
        {
            Load(2);
            sim._Play();
            Assert.IsEmpty(events, "play before ready does nothing");
            sim._Advance(0.5f);
            sim._Play();
            sim._Pause();
            sim._Play();
            CollectionAssert.AreEqual(new[] { "ready 2", "start 2" }, events);
        }

        [Test]
        public void TheEndStopsPlayback()
        {
            LoadAndPlay(5);
            sim._Advance(11f);
            CollectionAssert.AreEqual(new[] { "end 5" }, events);
            Assert.AreEqual(10f, sim._Time());
            Assert.IsFalse(sim._IsPlaying());
            sim._Advance(5f);
            Assert.AreEqual(1, events.Count);
        }

        [Test]
        public void TheNativeLoopWraps()
        {
            sim._SetLoop(true);
            LoadAndPlay(5);
            sim._Advance(12f);
            CollectionAssert.AreEqual(new[] { "loop 5" }, events);
            Assert.AreEqual(2f, sim._Time(), 1e-4f);
            Assert.IsTrue(sim._IsPlaying());
        }

        [Test]
        public void WithoutANativeLoopEveryPassEnds()
        {
            sim.nativeLoop = false;
            sim._SetLoop(true);
            LoadAndPlay(5);
            sim._Advance(12f);
            CollectionAssert.AreEqual(new[] { "end 5" }, events);
        }

        private static readonly float[] Streams = { float.PositiveInfinity, float.NaN, 0f, -1f };

        [Test]
        public void AStreamNeverEnds([ValueSource(nameof(Streams))] float duration)
        {
            sim.duration = duration;
            LoadAndPlay(1);
            sim._Advance(1000f);
            Assert.IsEmpty(events);
            Assert.AreEqual(duration, sim._Duration());
            Assert.AreEqual(1000f, sim._Time(), 1e-2f);
        }

        [Test]
        public void TheDurationCanArriveLateAndGrow()
        {
            sim.durationDelay = 1f;
            sim.durationGrowth = 1f;
            sim.readyPosition = 8f;
            LoadAndPlay(1);
            Assert.AreEqual(0f, sim._Duration());
            Assert.AreEqual(8f, sim._Time(), "ready at the live edge");
            sim._Advance(1.5f);
            Assert.AreEqual(11.5f, sim._Duration(), 1e-4f);
            Assert.IsEmpty(events, "the window grows as fast as the position");
        }

        [Test]
        public void AStallHoldsThePosition()
        {
            sim.stallAt = 2f;
            sim.stallSeconds = 3f;
            LoadAndPlay(1);
            sim._Advance(2.5f);
            Assert.AreEqual(2f, sim._Time());
            sim._Advance(2f);
            Assert.AreEqual(2f, sim._Time());
            sim._Advance(1f);
            sim._Advance(1f);
            Assert.AreEqual(3f, sim._Time(), 1e-4f, "the stall is over and happens once");
        }

        [Test]
        public void AnEndlessStallLastsUntilTheSeek()
        {
            sim.stallAt = 2f;
            LoadAndPlay(1);
            sim._Advance(3f);
            sim._Advance(100f);
            Assert.AreEqual(2f, sim._Time());
            sim._Seek(5f);
            sim._Advance(1f);
            Assert.AreEqual(6f, sim._Time(), 1e-4f);
        }

        [Test]
        public void ASeekLandsOffByTheError()
        {
            sim.seekError = -0.3f;
            LoadAndPlay(1);
            sim._Seek(4f);
            Assert.AreEqual(3.7f, sim._Time(), 1e-4f);
            sim._Seek(0.1f);
            Assert.AreEqual(0f, sim._Time());
            sim._Seek(50f);
            Assert.AreEqual(10f, sim._Time());
            Assert.AreEqual(3, sim.seekCount);
        }

        [Test]
        public void TheFrameTextureAppearsAfterItsDelay()
        {
            sim.texture = Keep(new Texture2D(64, 36));
            sim.textureDelay = 1f;
            LoadAndPlay(1);
            Assert.IsNull(sim._Texture());
            sim._Advance(1f);
            Assert.AreSame(sim.texture, sim._Texture());
            Elapse(sim, 0.25f);
            sim._PollTexture();
            CollectionAssert.AreEqual(new[] { "texture 1" }, events);
            sim._Stop();
            Assert.IsNull(sim._Texture());
            CollectionAssert.AreEqual(new[] { "texture 1", "texture 0" }, events);
        }

        [Test]
        public void AudioOnlyHasNoFrame()
        {
            sim.texture = Keep(new Texture2D(64, 36));
            sim.audioOnly = true;
            LoadAndPlay(1);
            sim._Advance(5f);
            Elapse(sim, 0.25f);
            sim._PollTexture();
            Assert.IsNull(sim._Texture());
            Assert.AreEqual(0, sim._Width());
            Assert.AreEqual(0, sim._Height());
            Assert.IsEmpty(events);
            Assert.AreEqual(5f, sim._Time(), 1e-4f);
        }

        [Test]
        public void AStoppedLoadIsSilent()
        {
            Load(1);
            sim._Advance(0.2f);
            sim._Stop();
            sim._Advance(10f);
            Assert.IsEmpty(events);
            Assert.IsFalse(sim._IsReady());

            LoadAndPlay(2);
            sim._Stop();
            sim._Advance(60f);
            Assert.IsEmpty(events);
            Assert.IsFalse(sim._IsPlaying());
        }

        [Test]
        public void ANewLoadStartsOver()
        {
            sim._SetLoop(true);
            LoadAndPlay(1);
            sim._Seek(9f);
            Load(2);
            sim._Advance(0.5f);
            Assert.AreEqual(0f, sim._Time());
            Assert.IsFalse(sim._IsPlaying());
            CollectionAssert.AreEqual(new[] { "ready 2" }, events);
            Assert.AreEqual(2, sim.loadCount);
        }
    }
}
