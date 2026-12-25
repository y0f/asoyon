// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;

namespace Asoyon
{
    public abstract class AsoListener : UdonSharpBehaviour
    {
        public virtual void OnAsoMediaChanged(AsoPlayer p) { }
        public virtual void OnAsoLoading(AsoPlayer p) { }
        public virtual void OnAsoReady(AsoPlayer p) { }
        public virtual void OnAsoPlay(AsoPlayer p) { }
        public virtual void OnAsoPause(AsoPlayer p) { }
        public virtual void OnAsoSeek(AsoPlayer p, float seconds) { }
        public virtual void OnAsoEnd(AsoPlayer p) { }
        public virtual void OnAsoStop(AsoPlayer p) { }
        public virtual void OnAsoError(AsoPlayer p, int failClass) { }
        public virtual void OnAsoRetry(AsoPlayer p, int failClass, float delay) { }
        public virtual void OnAsoLiveChanged(AsoPlayer p, bool live) { }
        public virtual void OnAsoDurationChanged(AsoPlayer p, float seconds) { }
        public virtual void OnAsoSpeedChanged(AsoPlayer p, float speed) { }
        public virtual void OnAsoRepeatChanged(AsoPlayer p, int mode, bool shuffle) { }
        public virtual void OnAsoABChanged(AsoPlayer p, float start, float end) { }
        public virtual void OnAsoVideoModeChanged(AsoPlayer p, int stereo, int projection) { }
        public virtual void OnAsoLockChanged(AsoPlayer p, bool locked) { }
        public virtual void OnAsoAuthorityChanged(AsoPlayer p, VRCPlayerApi authority) { }
        public virtual void OnAsoQueueChanged(AsoPlayer p) { }
        public virtual void OnAsoTitleChanged(AsoPlayer p, string title) { }
        public virtual void OnAsoTextureChanged(AsoPlayer p, Texture texture) { }
        public virtual void OnAsoVolumeChanged(AsoPlayer p, float volume, bool muted) { }
        public virtual void OnAsoSubtitle(AsoPlayer p, string text) { }
        public virtual void OnAsoLoop(AsoPlayer p) { }
        public virtual void OnAsoBackendSwitchFailed(AsoPlayer p, int backend) { }
        public virtual void OnAsoSubtitleTracksChanged(AsoPlayer p) { }
        public virtual void OnAsoRequestResult(AsoPlayer p, int reqId, int result) { }
        public virtual void OnAsoLocalStateChanged(AsoPlayer p, int localState) { }
    }
}
