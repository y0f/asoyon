using Asoyon.Core;
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace Asoyon.Tests
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class AsoBackendSim : AsoBackend
    {
        public const int OUTCOME_READY = -1;
        public const int OUTCOME_SILENT = -2;

        private const float TICK_SECONDS = 0.05f;

        public float loadDelay = 0.5f;
        // One entry per load, in order: OUTCOME_READY, OUTCOME_SILENT (no callback at all) or a VideoError 0..4.
        // Loads past the end become ready.
        public int[] outcomes;
        // May be infinite, NaN or 0, as the video components report for a stream.
        public float duration = 60f;
        // Seconds after ready during which the duration still reads 0.
        public float durationDelay;
        // Seconds of duration gained per second of playback, as in a live stream with a DVR window.
        public float durationGrowth;
        public float readyPosition;
        public float seekError;
        // Media position at which the position stops advancing, or negative for none.
        public float stallAt = -1f;
        // 0 stalls until the next seek or load.
        public float stallSeconds;
        public bool audioOnly;
        public Texture texture;
        // Seconds of playback before the frame texture appears.
        public float textureDelay;
        public int width = 1920;
        public int height = 1080;
        // As AVPro: the speed set before a load applies until the next load.
        public bool speedNeedsReload;
        // When false, the loop flag is ignored and every pass ends.
        public bool nativeLoop = true;

        public int loadCount;
        public int seekCount;

        private float speed = 1f;
        private float rate = 1f;
        private bool loop;
        private bool loading;
        private float loadLeft;
        private float length;
        private float position;
        private float sinceReady;
        private float played;
        private bool playing;
        private bool started;
        private bool stalled;
        private bool stallUsed;
        private float stallLeft;
        private bool tickQueued;
        private float lastTick;

        public override bool _CanPlay(string urlText, int entryFlags) { return true; }

        public override void _SetSpeed(float value)
        {
            speed = value;
            if (!speedNeedsReload) rate = value;
        }

        public override bool _SpeedNeedsReload() { return speedNeedsReload; }

        public override void _Play()
        {
            if (!ready) return;
            playing = true;
            if (started) return;
            started = true;
            OnVideoStart();
        }

        public override void _Pause() { playing = false; }

        public override void _Seek(float seconds)
        {
            if (!ready) return;
            seekCount++;
            stalled = false;
            position = Mathf.Max(0f, seconds + seekError);
            if (Finite(length) && position > length) position = length;
        }

        public override void _SetLoop(bool value) { loop = value; }

        public override bool _IsReady() { return ready; }
        public override bool _IsPlaying() { return playing; }
        public override float _Time() { return position; }
        public override float _Duration() { return ready && sinceReady >= durationDelay ? length : 0f; }
        public override int _Width() { return ready && !audioOnly ? width : 0; }
        public override int _Height() { return ready && !audioOnly ? height : 0; }

        public override Texture _Texture()
        {
            if (!active || !ready || audioOnly || played < textureDelay) return null;
            return texture;
        }

        protected override void Open(VRCUrl url)
        {
            loadCount++;
            rate = speed;
            length = duration;
            position = 0f;
            sinceReady = 0f;
            played = 0f;
            playing = false;
            started = false;
            stalled = false;
            stallUsed = false;
            loading = true;
            loadLeft = loadDelay;
            lastTick = Time.time;
            QueueTick();
        }

        protected override void Close()
        {
            loading = false;
            playing = false;
        }

        public void _SimTick()
        {
            tickQueued = false;
            if (serial == 0) return;
            float now = Time.time;
            float delta = now - lastTick;
            lastTick = now;
            QueueTick();
            _Advance(delta);
        }

        private void QueueTick()
        {
            if (tickQueued) return;
            tickQueued = true;
            SendCustomEventDelayedSeconds(nameof(_SimTick), TICK_SECONDS);
        }

        // Advances the simulated clock. A test without delayed events calls it directly.
        public void _Advance(float seconds)
        {
            if (serial == 0 || seconds <= 0f) return;
            if (loading)
            {
                loadLeft -= seconds;
                if (loadLeft > 0f) return;
                loading = false;
                Finish();
                return;
            }
            if (!ready) return;
            sinceReady += seconds;
            if (!playing) return;
            played += seconds;
            length += seconds * durationGrowth;
            if (stalled)
            {
                if (stallSeconds <= 0f) return;
                stallLeft -= seconds;
                if (stallLeft > 0f) return;
                stalled = false;
                return;
            }
            float next = position + seconds * rate;
            if (stallAt >= 0f && !stallUsed && position <= stallAt && next >= stallAt)
            {
                position = stallAt;
                stalled = true;
                stallUsed = true;
                stallLeft = stallSeconds;
                return;
            }
            position = next;
            if (!Finite(length) || length <= 0f || position < length) return;
            if (loop && nativeLoop)
            {
                position -= length;
                OnVideoLoop();
                return;
            }
            position = length;
            playing = false;
            OnVideoEnd();
        }

        private void Finish()
        {
            int outcome = outcomes != null && loadCount <= outcomes.Length ? outcomes[loadCount - 1] : OUTCOME_READY;
            if (outcome == OUTCOME_SILENT) return;
            if (outcome == OUTCOME_READY)
            {
                position = readyPosition;
                OnVideoReady();
                return;
            }
            Raise(AsoK.EV_BACKEND_ERROR, outcome < 0 || outcome > 4 ? 0 : outcome);
        }

        private bool Finite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
