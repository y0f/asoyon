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
    public class AsoBackendUnity : AsoBackend
    {
        public BaseVRCVideoPlayer videoPlayer;
        public Renderer captureRenderer;
        public Animator animator;
        public string textureProperty;
        public int defaultMaxResolution;
        public bool defaultLowLatency;

        private const int MIN_FRAME = 16;

        private float speed = 1f;
        private MaterialPropertyBlock block;
        private int textureId;

        public override bool _CanPlay(string urlText, int entryFlags)
        {
            return (entryFlags & AsoK.EF_LIVE) == 0 && !AsoUrl.IsLiveScheme(urlText)
                && !AsoUrl.PathEndsWith(urlText, ".m3u8") && !AsoUrl.PathEndsWith(urlText, ".mpd");
        }

        public override void _SetSpeed(float value)
        {
            speed = value;
            ApplyAnimator();
        }

        public override void _Play() { videoPlayer.Play(); }
        public override void _Pause() { videoPlayer.Pause(); }
        public override void _Seek(float seconds) { videoPlayer.SetTime(seconds); }
        public override void _SetLoop(bool loop) { videoPlayer.Loop = loop; }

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
            if (block == null)
            {
                block = new MaterialPropertyBlock();
                textureId = VRCShader.PropertyToID(textureProperty);
            }
            captureRenderer.GetPropertyBlock(block);
            Texture texture = block.GetTexture(textureId);
            if (texture == null || texture.width < MIN_FRAME || texture.height < MIN_FRAME) return null;
            return texture;
        }

        // The SDK's Unity player destroys its VideoPlayer on an error and makes a new one for the next load, either
        // at once or when the URL is resolved. So the speed clip is bound again after the load and at ready.
        public override void OnVideoReady()
        {
            Rebind();
            base.OnVideoReady();
        }

        protected override void Open(VRCUrl url)
        {
            videoPlayer.LoadURL(url);
            Rebind();
        }

        protected override void Close()
        {
            videoPlayer.Stop();
        }

        private void Rebind()
        {
            if (animator == null) return;
            animator.Rebind();
            ApplyAnimator();
        }

        private void ApplyAnimator()
        {
            if (animator == null) return;
            animator.SetFloat("Speed", speed);
            animator.Update(0f);
        }
    }
}
