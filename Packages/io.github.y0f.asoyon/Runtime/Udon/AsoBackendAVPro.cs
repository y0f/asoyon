// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using Asoyon.Core;
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.SDK3.Video.Components.Base;

namespace Asoyon
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class AsoBackendAVPro : AsoBackend
    {
        public BaseVRCVideoPlayer videoPlayer;
        public Renderer captureRenderer;
        public Animator animator;
        public string textureProperty;
        public int defaultMaxResolution;
        public bool defaultLowLatency;

        private const int MIN_FRAME = 16;
        private const float FALSE_END_SECONDS = 10f;

        private const bool NEEDS_GAMMA = true;
#if UNITY_ANDROID
        private const bool FLIP_Y = false;
#else
        // Not verified on iOS: Metal starts a texture at the top like Direct3D, OpenGL ES does not.
        private const bool FLIP_Y = true;
#endif

        private float speed = 1f;
        private int maxResolution;
        private bool lowLatency;
        private bool variantSet;
        private bool liveScheme;
        private bool started;
        private float startedAt;
        private int textureId;
        private bool textureIdSet;

        public override bool _CanPlay(string urlText, int entryFlags)
        {
#if UNITY_EDITOR
            return false;
#else
            return true;
#endif
        }

        public override void _SetVariant(int resolution, bool latency)
        {
            maxResolution = resolution;
            lowLatency = latency;
            variantSet = true;
        }

        public override int _DefaultResolution() { return defaultMaxResolution; }
        public override bool _DefaultLowLatency() { return defaultLowLatency; }

        public override void _SetSpeed(float value)
        {
            speed = value;
            ApplyAnimator();
        }

        public override bool _SpeedNeedsReload() { return true; }

        public override void _Play() { videoPlayer.Play(); }
        public override void _Pause() { videoPlayer.Pause(); }
        public override void _Seek(float seconds) { videoPlayer.SetTime(seconds); }
        // AVPro's own loop may restart without an event or freeze on the last frame, so the kernel seeks on OnVideoEnd instead.
        public override void _SetLoop(bool loop) { videoPlayer.Loop = false; }

        public override bool _IsReady() { return ready && videoPlayer.IsReady; }
        public override bool _IsPlaying() { return serial != 0 && videoPlayer.IsPlaying; }
        public override float _Time() { return videoPlayer.GetTime(); }
        public override float _Duration() { return videoPlayer.GetDuration(); }

        public override int _Width()
        {
            int width = videoPlayer.VideoWidth;
            if (width > 0) return width;
            Texture texture = _Texture();
            return texture != null ? texture.width : 0;
        }

        public override int _Height()
        {
            int height = videoPlayer.VideoHeight;
            if (height > 0) return height;
            Texture texture = _Texture();
            return texture != null ? texture.height : 0;
        }

        public override Texture _Texture()
        {
            if (!active || serial == 0) return null;
            Material capture = captureRenderer.sharedMaterial;
            if (capture == null) return null;
            if (!textureIdSet)
            {
                textureId = VRCShader.PropertyToID(textureProperty);
                textureIdSet = true;
            }
            Texture texture = capture.GetTexture(textureId);
            // AVPro shows a placeholder of a few pixels until the first frame is decoded.
            if (texture == null || texture.width < MIN_FRAME || texture.height < MIN_FRAME) return null;
            return texture;
        }

        public override bool _FlipY() { return FLIP_Y; }
        public override bool _NeedsGamma() { return NEEDS_GAMMA; }

        public override void OnVideoStart()
        {
            if (!started)
            {
                started = true;
                startedAt = Time.time;
            }
            base.OnVideoStart();
        }

        // AVPro raises the end event in the first seconds of an RTSP or RTMP stream, which reports no length.
        // Only that one is dropped: a later end is the stream going away, and the kernel reconnects on it.
        public override void OnVideoEnd()
        {
            if (liveScheme && (!started || Time.time - startedAt < FALSE_END_SECONDS)) return;
            Raise(AsoK.EV_BACKEND_END, 0);
        }

        protected override void Open(VRCUrl url)
        {
            liveScheme = url != null && AsoUrl.IsLiveScheme(url.Get());
            started = false;
            // AVPro reads the rate and the variant while the media opens. The clips are bound again
            // first, because the client may have made a new media player since the last load.
            if (animator != null) animator.Rebind();
            ApplyAnimator();
            videoPlayer.LoadURL(url);
        }

        protected override void Close()
        {
            videoPlayer.Stop();
        }

        private void ApplyAnimator()
        {
            if (animator == null) return;
            animator.SetFloat("Speed", speed);
            int resolution = variantSet && maxResolution > 0 ? maxResolution : defaultMaxResolution;
            if (resolution > 0) animator.SetFloat("MaxResolution", resolution);
            animator.SetFloat("LowLatency", (variantSet ? lowLatency : defaultLowLatency) ? 1f : 0f);
            animator.Update(0f);
        }
    }
}
