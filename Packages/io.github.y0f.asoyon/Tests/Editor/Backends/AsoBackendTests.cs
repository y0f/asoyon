using System.Collections.Generic;
using Asoyon.Core;
using NUnit.Framework;
using UnityEngine;
using VRC.SDK3.Components.Video;

namespace Asoyon.Tests
{
    public class AsoBackendTests : AsoBackendRig
    {
        private const string File = "https://example.com/a.mp4";

        private AsoFakeVideoPlayer video;
        private MeshRenderer capture;
        private List<string> events;

        private AsoBackend Make(int kind)
        {
            GameObject go = NewObject("Backend");
            video = go.AddComponent<AsoFakeVideoPlayer>();
            capture = go.AddComponent<MeshRenderer>();
            if (kind == AsoK.BACKEND_UNITY)
            {
                AsoProbeUnity unity = go.AddComponent<AsoProbeUnity>();
                unity.videoPlayer = video;
                unity.captureRenderer = capture;
                unity.textureProperty = "_MainTex";
                unity.kind = kind;
                events = unity.events;
                return unity;
            }
            AsoProbeAVPro avpro = go.AddComponent<AsoProbeAVPro>();
            avpro.videoPlayer = video;
            avpro.captureRenderer = capture;
            avpro.textureProperty = "_MainTex";
            avpro.kind = kind;
            capture.sharedMaterial = Keep(new Material(Shader.Find("asoyon/Capture")));
            events = avpro.events;
            return avpro;
        }

        private Texture Frame(int width, int height)
        {
            return Keep(new Texture2D(width, height));
        }

        private void Show(AsoBackend backend, Texture texture)
        {
            if (backend.kind == AsoK.BACKEND_AVPRO)
            {
                capture.sharedMaterial.SetTexture("_MainTex", texture);
                return;
            }
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            if (texture != null) block.SetTexture("_MainTex", texture);
            capture.SetPropertyBlock(block);
        }

        private static readonly int[] Kinds = { AsoK.BACKEND_UNITY, AsoK.BACKEND_AVPRO };

        [Test]
        public void ALoadOnAnInactiveBackendDoesNothing([ValueSource(nameof(Kinds))] int kind)
        {
            AsoBackend backend = Make(kind);
            backend._Load(Url(File), 3);
            Assert.IsEmpty(video.calls);
            backend.OnVideoReady();
            CollectionAssert.AreEqual(new[] { "ready 0" }, events);
        }

        [Test]
        public void ALoadOpensTheUrlAndArmsTheSerial([ValueSource(nameof(Kinds))] int kind)
        {
            AsoBackend backend = Make(kind);
            backend._SetActive(true);
            backend._Load(Url(File), 7);
            CollectionAssert.AreEqual(new[] { "load " + File }, video.calls);
            Assert.IsFalse(backend._IsReady());

            video.isReady = true;
            backend.OnVideoReady();
            backend.OnVideoStart();
            backend.OnVideoLoop();
            backend.OnVideoEnd();
            CollectionAssert.AreEqual(new[] { "ready 7", "start 7", "loop 7", "end 7" }, events);
            Assert.IsTrue(backend._IsReady());
        }

        [Test]
        public void ReadyNeedsTheCallbackAndTheComponent([ValueSource(nameof(Kinds))] int kind)
        {
            AsoBackend backend = Make(kind);
            backend._SetActive(true);
            backend._Load(Url(File), 1);
            video.isReady = true;
            Assert.IsFalse(backend._IsReady(), "the component is ready before the callback of this load");
            backend.OnVideoReady();
            Assert.IsTrue(backend._IsReady());
            video.isReady = false;
            Assert.IsFalse(backend._IsReady());
        }

        private static readonly object[] Errors =
        {
            new object[] { VideoError.Unknown, 0 },
            new object[] { VideoError.InvalidURL, 1 },
            new object[] { VideoError.AccessDenied, 2 },
            new object[] { VideoError.PlayerError, 3 },
            new object[] { VideoError.RateLimited, 4 },
        };

        [TestCaseSource(nameof(Errors))]
        public void AnErrorCarriesTheSerialAndTheCode(VideoError error, int code)
        {
            foreach (int kind in Kinds)
            {
                AsoBackend backend = Make(kind);
                backend._SetActive(true);
                backend._Load(Url(File), 9);
                video.isReady = true;
                backend.OnVideoReady();
                backend.OnVideoError(error);
                Assert.AreEqual("error 9 " + code, events[events.Count - 1]);
                Assert.IsFalse(backend._IsReady());
                DestroyMade();
            }
        }

        [Test]
        public void StopDisarms([ValueSource(nameof(Kinds))] int kind)
        {
            AsoBackend backend = Make(kind);
            backend._SetActive(true);
            backend._Load(Url(File), 4);
            video.isReady = true;
            video.playing = true;
            backend.OnVideoReady();
            Assert.IsTrue(backend._IsPlaying());

            backend._Stop();
            Assert.AreEqual("stop", video.calls[video.calls.Count - 1]);
            Assert.IsFalse(backend._IsReady());
            Assert.IsFalse(backend._IsPlaying(), "a stopped backend does not play, whatever the component still says");

            events.Clear();
            backend.OnVideoReady();
            backend.OnVideoEnd();
            backend.OnVideoError(VideoError.PlayerError);
            CollectionAssert.AreEqual(new[] { "ready 0", "end 0", "error 0 3" }, events);
            Assert.IsFalse(backend._IsReady(), "a callback of the stopped load does not make the backend ready");
        }

        [Test]
        public void ACallbackFiredInsideStopCarriesSerialZero([ValueSource(nameof(Kinds))] int kind)
        {
            AsoBackend backend = Make(kind);
            backend._SetActive(true);
            backend._Load(Url(File), 4);
            video.onStop = backend.OnVideoEnd;
            backend._Stop();
            CollectionAssert.AreEqual(new[] { "end 0" }, events);
        }

        [Test]
        public void ASecondLoadStopsTheFirst([ValueSource(nameof(Kinds))] int kind)
        {
            AsoBackend backend = Make(kind);
            backend._SetActive(true);
            backend._Load(Url(File), 1);
            backend._Load(Url("https://example.com/b.mp4"), 2);
            CollectionAssert.AreEqual(new[] { "load " + File, "stop", "load https://example.com/b.mp4" }, video.calls);
            backend.OnVideoReady();
            CollectionAssert.AreEqual(new[] { "ready 2" }, events);
        }

        [Test]
        public void DeactivatingStopsAndDropsTheTexture([ValueSource(nameof(Kinds))] int kind)
        {
            AsoBackend backend = Make(kind);
            backend._SetActive(true);
            backend._Load(Url(File), 5);
            Show(backend, Frame(64, 36));
            backend.OnVideoStart();
            Assert.IsNotNull(backend._Texture());

            events.Clear();
            backend._SetActive(false);
            Assert.AreEqual("stop", video.calls[video.calls.Count - 1]);
            Assert.IsNull(backend._Texture());
            CollectionAssert.AreEqual(new[] { "texture 0" }, events);

            video.calls.Clear();
            backend._SetActive(false);
            Assert.IsEmpty(video.calls, "an inactive backend is not stopped twice");
        }

        [Test]
        public void TransportCallsReachTheComponent([ValueSource(nameof(Kinds))] int kind)
        {
            AsoBackend backend = Make(kind);
            backend._SetActive(true);
            backend._Load(Url(File), 1);
            video.calls.Clear();
            backend._Play();
            backend._Pause();
            backend._Seek(12.5f);
            backend._SetLoop(true);
            CollectionAssert.AreEqual(new[] { "play", "pause", "seek 12.5", kind == AsoK.BACKEND_AVPRO ? "loop False" : "loop True" }, video.calls, "AVPro never loops by itself");

            video.time = 3.25f;
            video.width = 1280;
            video.height = 720;
            Assert.AreEqual(3.25f, backend._Time());
            Assert.AreEqual(1280, backend._Width());
            Assert.AreEqual(720, backend._Height());
        }

        private static readonly float[] Durations = { 0f, 61.5f, float.PositiveInfinity, float.NaN, -1f };

        [Test]
        public void TheDurationIsTheRawValue([ValueSource(nameof(Kinds))] int kind, [ValueSource(nameof(Durations))] float duration)
        {
            AsoBackend backend = Make(kind);
            video.duration = duration;
            Assert.AreEqual(duration, backend._Duration());
        }

        [Test]
        public void TheTextureIsReadOnlyWhileArmed([ValueSource(nameof(Kinds))] int kind)
        {
            AsoBackend backend = Make(kind);
            Texture frame = Frame(64, 36);
            Show(backend, frame);
            Assert.IsNull(backend._Texture(), "inactive");
            backend._SetActive(true);
            Assert.IsNull(backend._Texture(), "nothing loaded");
            backend._Load(Url(File), 1);
            Assert.AreSame(frame, backend._Texture());
            Assert.AreEqual(64, backend._Width(), "the size of the frame stands in when the component reports none");
            Assert.AreEqual(36, backend._Height());
            backend._Stop();
            Assert.IsNull(backend._Texture(), "stopped");
        }

        [Test]
        public void APlaceholderIsNoFrame([ValueSource(nameof(Kinds))] int kind)
        {
            AsoBackend backend = Make(kind);
            backend._SetActive(true);
            backend._Load(Url(File), 1);
            Show(backend, Frame(8, 8));
            Assert.IsNull(backend._Texture());
            Assert.AreEqual(0, backend._Width());
            Show(backend, null);
            Assert.IsNull(backend._Texture());
        }

        [Test]
        public void TheAVProFrameIsNotReadFromAPropertyBlock()
        {
            AsoBackend backend = Make(AsoK.BACKEND_AVPRO);
            backend._SetActive(true);
            backend._Load(Url(File), 1);
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            block.SetTexture("_MainTex", Frame(64, 36));
            capture.SetPropertyBlock(block);
            Assert.IsNull(backend._Texture());
            capture.sharedMaterial = null;
            Assert.IsNull(backend._Texture(), "no capture material");
        }

        [Test]
        public void ThePollReportsEveryChangeOfTheFrame([ValueSource(nameof(Kinds))] int kind)
        {
            AsoBackend backend = Make(kind);
            backend._SetActive(true);
            backend._Load(Url(File), 1);

            Elapse(backend, 0.25f);
            backend._PollTexture();
            Assert.IsEmpty(events, "no frame yet");

            Texture first = Frame(64, 36);
            Show(backend, first);
            Elapse(backend, 0.25f);
            backend._PollTexture();
            Elapse(backend, 0.25f);
            backend._PollTexture();
            CollectionAssert.AreEqual(new[] { "texture 1" }, events, "one event for one frame texture");

            Show(backend, Frame(64, 36));
            Elapse(backend, 0.25f);
            backend._PollTexture();
            CollectionAssert.AreEqual(new[] { "texture 1", "texture 1" }, events, "a new texture object of the same size");

            RenderTexture target = Keep(new RenderTexture(64, 36, 0));
            target.Create();
            Show(backend, target);
            Elapse(backend, 0.25f);
            backend._PollTexture();
            target.Release();
            target.width = 128;
            target.height = 72;
            target.Create();
            Show(backend, target);
            Elapse(backend, 0.25f);
            backend._PollTexture();
            Assert.AreEqual(4, events.Count, "the same object at a new size");

            Show(backend, null);
            Elapse(backend, 0.25f);
            backend._PollTexture();
            Assert.AreEqual("texture 0", events[events.Count - 1]);
            Assert.AreEqual(5, events.Count);
        }

        [Test]
        public void ADestroyedFrameCountsAsGone([ValueSource(nameof(Kinds))] int kind)
        {
            AsoBackend backend = Make(kind);
            backend._SetActive(true);
            backend._Load(Url(File), 1);
            Texture frame = Frame(64, 36);
            Show(backend, frame);
            backend.OnVideoStart();
            Object.DestroyImmediate(frame);
            Elapse(backend, 0.25f);
            backend._PollTexture();
            CollectionAssert.AreEqual(new[] { "texture 1", "start 1", "texture 0" }, events);
        }

        [Test]
        public void APollThatComesEarlyEndsItsChain([ValueSource(nameof(Kinds))] int kind)
        {
            AsoBackend backend = Make(kind);
            backend._SetActive(true);
            backend._Load(Url(File), 1);
            Show(backend, Frame(64, 36));
            backend._PollTexture();
            Assert.IsEmpty(events, "the poll of a second chain, well before the due time");
            Elapse(backend, 0.25f);
            backend._PollTexture();
            CollectionAssert.AreEqual(new[] { "texture 1" }, events);
        }

        [Test]
        public void ThePollStopsWithTheLoad([ValueSource(nameof(Kinds))] int kind)
        {
            AsoBackend backend = Make(kind);
            backend._SetActive(true);
            backend._Load(Url(File), 1);
            Show(backend, Frame(64, 36));
            backend.OnVideoReady();
            backend._Stop();
            CollectionAssert.AreEqual(new[] { "texture 1", "ready 1", "texture 0" }, events);
            events.Clear();
            Elapse(backend, 1f);
            backend._PollTexture();
            Assert.IsEmpty(events);
        }

        private static readonly object[] UnityUrls =
        {
            new object[] { "https://example.com/a.mp4", 0, true },
            new object[] { "http://example.com/watch?v=1", 0, true },
            new object[] { "https://example.com/a.mp4", AsoK.EF_LIVE, false },
            new object[] { "https://example.com/a.mp4", AsoK.EF_PLAYLIST, true },
            new object[] { "rtsp://example.com/live", 0, false },
            new object[] { "RTMP://example.com/live", 0, false },
            new object[] { "rtspt://example.com/live", 0, false },
            new object[] { "https://example.com/live/index.m3u8", 0, false },
            new object[] { "https://example.com/live/INDEX.M3U8?token=1", 0, false },
            new object[] { "https://example.com/manifest.mpd#t=3", 0, false },
            new object[] { "https://example.com/watch?file=a.m3u8", 0, true },
        };

        [TestCaseSource(nameof(UnityUrls))]
        public void TheUnityPlayerHasNoStreams(string url, int entryFlags, bool expected)
        {
            Assert.AreEqual(expected, Make(AsoK.BACKEND_UNITY)._CanPlay(url, entryFlags));
        }

        [Test]
        public void AVProDoesNotPlayInTheEditor()
        {
            Assert.IsFalse(Make(AsoK.BACKEND_AVPRO)._CanPlay(File, 0));
        }

        [Test]
        public void TheConstantsOfEachBackend()
        {
            AsoBackend unity = Make(AsoK.BACKEND_UNITY);
            Assert.IsFalse(unity._SpeedNeedsReload());
            Assert.IsFalse(unity._FlipY());
            Assert.IsFalse(unity._NeedsGamma());

            AsoBackend avpro = Make(AsoK.BACKEND_AVPRO);
            Assert.IsTrue(avpro._SpeedNeedsReload());
            Assert.IsTrue(avpro._FlipY());
            Assert.IsTrue(avpro._NeedsGamma());
        }

        private static readonly object[] Ends =
        {
            new object[] { "https://example.com/a.mp4", true },
            new object[] { "https://example.com/live.m3u8", true },
            new object[] { "rtsp://example.com/live", false },
            new object[] { "rtspt://example.com/live", false },
            new object[] { "rtmp://example.com/live", false },
        };

        [TestCaseSource(nameof(Ends))]
        public void AVProDropsTheFalseEndOfAStreamScheme(string url, bool forwarded)
        {
            AsoBackend backend = Make(AsoK.BACKEND_AVPRO);
            backend._SetActive(true);
            backend._Load(Url(url), 6);
            backend.OnVideoEnd();
            CollectionAssert.AreEqual(forwarded ? new[] { "end 6" } : new string[0], events, "before the start");

            backend.OnVideoStart();
            events.Clear();
            ElapseStart(backend, 9.9f);
            backend.OnVideoEnd();
            CollectionAssert.AreEqual(forwarded ? new[] { "end 6" } : new string[0], events, "right after the start");

            events.Clear();
            ElapseStart(backend, 0.2f);
            backend.OnVideoStart();
            events.Clear();
            backend.OnVideoEnd();
            CollectionAssert.AreEqual(new[] { "end 6" }, events, "a stream that ends later is gone, also after a second start");

            events.Clear();
            backend._Load(Url(url), 8);
            backend.OnVideoEnd();
            CollectionAssert.AreEqual(forwarded ? new[] { "end 8" } : new string[0], events, "a new load has not started");

            events.Clear();
            backend._Load(Url(File), 7);
            backend.OnVideoEnd();
            CollectionAssert.AreEqual(new[] { "end 7" }, events, "the next load decides again");
        }

        [Test]
        public void ALostPollIsQueuedAgain([ValueSource(nameof(Kinds))] int kind)
        {
            AsoBackend backend = Make(kind);
            backend._SetActive(true);
            backend._Load(Url(File), 1);

            Elapse(backend, 0.5f);
            backend.OnVideoStart();
            Assert.Less(PollDue(backend), Time.time, "a poll that is only late is waited for");

            Elapse(backend, 5f);
            backend.OnVideoStart();
            Assert.Greater(PollDue(backend), Time.time, "start");
            Elapse(backend, 5f);
            backend.OnVideoReady();
            Assert.Greater(PollDue(backend), Time.time, "ready");
            Elapse(backend, 5f);
            Enable(backend);
            Assert.Greater(PollDue(backend), Time.time, "enable");

            Texture frame = Frame(64, 36);
            Show(backend, frame);
            events.Clear();
            Elapse(backend, 0.25f);
            backend._PollTexture();
            CollectionAssert.AreEqual(new[] { "texture 1" }, events, "the new chain reports");

            backend._Stop();
            Elapse(backend, 5f);
            Enable(backend);
            backend.OnVideoStart();
            Assert.Less(PollDue(backend), Time.time, "nothing to poll without a load");
        }

        [Test]
        public void TheUnityPlayerForwardsEveryEnd()
        {
            AsoBackend backend = Make(AsoK.BACKEND_UNITY);
            backend._SetActive(true);
            backend._Load(Url("rtsp://example.com/live"), 6);
            backend.OnVideoEnd();
            CollectionAssert.AreEqual(new[] { "end 6" }, events);
        }
    }
}
