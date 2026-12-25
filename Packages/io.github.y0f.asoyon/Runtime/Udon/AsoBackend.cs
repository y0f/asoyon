// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using Asoyon.Core;
using UdonSharp;
using UnityEngine;
using VRC.SDK3.Components.Video;
using VRC.SDKBase;

namespace Asoyon
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public abstract class AsoBackend : UdonSharpBehaviour
    {
        public AsoPlayer player;
        public int kind;

        private const float POLL_SECONDS = 0.25f;
        private const float POLL_LOST = 1f;

        protected bool active;
        protected int serial;
        protected bool ready;

        private bool pollQueued;
        private float pollDue;
        private bool hasFrame;
        private Texture frame;
        private int frameWidth;
        private int frameHeight;

        public virtual bool _CanPlay(string urlText, int entryFlags) { return false; }

        public virtual void _SetActive(bool value)
        {
            if (value)
            {
                active = true;
                return;
            }
            if (active) _Stop();
            active = false;
        }

        public virtual void _SetVariant(int maxResolution, bool lowLatency) { }
        public virtual int _DefaultResolution() { return 0; }
        public virtual bool _DefaultLowLatency() { return false; }
        public virtual void _SetSpeed(float speed) { }
        public virtual bool _SpeedNeedsReload() { return false; }

        public virtual void _Load(VRCUrl url, int loadSerial)
        {
            if (!active) return;
            if (serial != 0) _Stop();
            serial = loadSerial;
            Open(url);
            QueuePoll();
        }

        public virtual void _Play() { }
        public virtual void _Pause() { }

        public virtual void _Stop()
        {
            serial = 0;
            ready = false;
            Close();
            DropFrame();
        }

        public virtual void _Seek(float seconds) { }
        public virtual void _SetLoop(bool loop) { }

        public virtual bool _IsReady() { return false; }
        public virtual bool _IsPlaying() { return false; }
        public virtual float _Time() { return 0f; }
        public virtual float _Duration() { return 0f; }
        public virtual int _Width() { return 0; }
        public virtual int _Height() { return 0; }
        public virtual Texture _Texture() { return null; }
        public virtual bool _FlipY() { return false; }
        public virtual bool _NeedsGamma() { return false; }

        protected virtual void Open(VRCUrl url) { }
        protected virtual void Close() { }

        public void _PollTexture()
        {
            // A second chain, left from a restart, fires before the due time and ends here.
            if (Time.time < pollDue - POLL_SECONDS * 0.5f) return;
            pollQueued = false;
            if (!active || serial == 0) return;
            QueuePoll();
            CheckFrame();
        }

        // Udon drops delayed events while the object is disabled, so the poll restarts here.
        private void OnEnable()
        {
            ResumePoll();
        }

        private void ResumePoll()
        {
            if (active && serial != 0) QueuePoll();
        }

        private void QueuePoll()
        {
            float now = Time.time;
            // A dropped delayed event must not block polling.
            if (pollQueued && now < pollDue + POLL_LOST) return;
            pollQueued = true;
            pollDue = now + POLL_SECONDS;
            SendCustomEventDelayedSeconds(nameof(_PollTexture), POLL_SECONDS);
        }

        private void CheckFrame()
        {
            Texture current = _Texture();
            bool has = current != null;
            int width = has ? current.width : 0;
            int height = has ? current.height : 0;
            if (has == hasFrame && (!has || (current == frame && width == frameWidth && height == frameHeight))) return;
            hasFrame = has;
            frame = current;
            frameWidth = width;
            frameHeight = height;
            Raise(AsoK.EV_BACKEND_TEXTURE, has ? 1 : 0);
        }

        private void DropFrame()
        {
            frame = null;
            frameWidth = 0;
            frameHeight = 0;
            if (!hasFrame) return;
            hasFrame = false;
            Raise(AsoK.EV_BACKEND_TEXTURE, 0);
        }

        public override void OnVideoReady()
        {
            ready = serial != 0;
            ResumePoll();
            CheckFrame();
            Raise(AsoK.EV_BACKEND_READY, 0);
        }

        public override void OnVideoStart()
        {
            ResumePoll();
            CheckFrame();
            Raise(AsoK.EV_BACKEND_START, 0);
        }

        public override void OnVideoEnd()
        {
            Raise(AsoK.EV_BACKEND_END, 0);
        }

        public override void OnVideoLoop()
        {
            Raise(AsoK.EV_BACKEND_LOOP, 0);
        }

        public override void OnVideoError(VideoError videoError)
        {
            ready = false;
            int code = 0;
            if (videoError == VideoError.InvalidURL) code = 1;
            else if (videoError == VideoError.AccessDenied) code = 2;
            else if (videoError == VideoError.PlayerError) code = 3;
            else if (videoError == VideoError.RateLimited) code = 4;
            Raise(AsoK.EV_BACKEND_ERROR, code);
        }

        // The player may call back into this backend while it handles an event, and Udon does not keep locals across
        // such a call. So nothing follows the call to the player here, and a method that raises reads only fields
        // afterwards. _Load is the exception: the player calls it only from its pump, which queues events.
        protected virtual void Raise(int ev, int arg)
        {
            if (!Utilities.IsValid(player)) return;
            if (ev == AsoK.EV_BACKEND_TEXTURE) player._OnBackendTexture(this, arg != 0);
            else if (ev == AsoK.EV_BACKEND_READY) player._OnBackendReady(this, serial);
            else if (ev == AsoK.EV_BACKEND_START) player._OnBackendStart(this, serial);
            else if (ev == AsoK.EV_BACKEND_END) player._OnBackendEnd(this, serial);
            else if (ev == AsoK.EV_BACKEND_LOOP) player._OnBackendLoop(this, serial);
            else if (ev == AsoK.EV_BACKEND_ERROR) player._OnBackendError(this, serial, arg);
        }
    }
}
