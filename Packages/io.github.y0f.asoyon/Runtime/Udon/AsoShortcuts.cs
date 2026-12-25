// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace Asoyon
{
    // Desktop keys. Update runs only near a screen or in fullscreen; a check once per second decides that.
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class AsoShortcuts : UdonSharpBehaviour
    {
        public const float CHECK_SECONDS = 1f;

        public AsoPlayer player;
        public float radius;
        public Transform[] screens;
        public KeyCode fullscreenKey = KeyCode.F8;
        public KeyCode resyncKey = KeyCode.F7;
        public KeyCode subtitlesKey = KeyCode.F6;
        public KeyCode volumeDownKey = KeyCode.LeftBracket;
        public KeyCode volumeUpKey = KeyCode.RightBracket;
        public KeyCode muteKey = KeyCode.Backslash;
        public AsoOverlay overlay;
        public AsoUI[] panels;

        private bool allowed = true;

        private void Start()
        {
            if (Utilities.IsValid(player) && Utilities.IsValid(player.scheduler)) player.scheduler._JoinKeys(this);
            _Check();
        }

        public void _SetEnabled(bool value)
        {
            allowed = value;
            enabled = _Wanted();
        }

        public void _Check()
        {
            enabled = _Wanted();
            SendCustomEventDelayedSeconds(nameof(_Check), CHECK_SECONDS);
        }

        public bool _Wanted()
        {
#if UNITY_ANDROID || UNITY_IOS
            return false;
#else
            VRCPlayerApi local = Networking.LocalPlayer;
            if (!Utilities.IsValid(local) || local.IsUserInVR()) return false;
            if (_InFullscreen()) return true;
            return allowed && !_Typing() && _Near(local.GetPosition());
#endif
        }

        private bool _InFullscreen()
        {
            AsoOverlay shown = _Overlay();
            return Utilities.IsValid(shown) && shown.Fullscreen;
        }

        // Every panel has its own overlay, and fullscreen may have been opened on another panel.
        private AsoOverlay _Overlay()
        {
            for (int i = 0; panels != null && i < panels.Length; i++)
            {
                AsoUI panel = panels[i];
                if (Utilities.IsValid(panel) && Utilities.IsValid(panel.overlay) && panel.overlay.Fullscreen) return panel.overlay;
            }
            return overlay;
        }

        private bool _Typing()
        {
            for (int i = 0; panels != null && i < panels.Length; i++)
            {
                if (Utilities.IsValid(panels[i]) && panels[i]._Typing()) return true;
            }
            return false;
        }

        public bool _Near(Vector3 position)
        {
            return _Distance(position) <= radius;
        }

        private float _Distance(Vector3 position)
        {
            float least = float.MaxValue;
            for (int i = 0; screens != null && i < screens.Length; i++)
            {
                if (Utilities.IsValid(screens[i])) least = Mathf.Min(least, Vector3.Distance(position, screens[i].position));
            }
            return least;
        }

        // The player with the lowest rank answers a key. Fullscreen and typing come before any distance.
        public float _Rank(Vector3 position)
        {
            if (!gameObject.activeInHierarchy) return float.MaxValue;
            if (_InFullscreen() || _Typing()) return -1f;
            return allowed && _HasKey() && _Near(position) ? _Distance(position) : float.MaxValue;
        }

        private bool _HasKey()
        {
            return fullscreenKey != KeyCode.None || resyncKey != KeyCode.None || subtitlesKey != KeyCode.None || volumeDownKey != KeyCode.None || volumeUpKey != KeyCode.None || muteKey != KeyCode.None;
        }

        // Another player may be nearer. A world without a load scheduler has nothing to compare with.
        private bool _MayAnswer()
        {
            VRCPlayerApi local = Networking.LocalPlayer;
            if (!Utilities.IsValid(player.scheduler) || !Utilities.IsValid(local)) return true;
            return player.scheduler._TakeKey(this, local.GetPosition());
        }

        private void Update()
        {
            // Escape always leaves fullscreen, even when the shortcuts are off.
            if (Input.GetKeyDown(KeyCode.Escape) && _InFullscreen())
            {
                _Overlay()._SetFullscreen(false);
                return;
            }
            if (_Down(fullscreenKey)) _Press(fullscreenKey);
            else if (_Down(resyncKey)) _Press(resyncKey);
            else if (_Down(subtitlesKey)) _Press(subtitlesKey);
            else if (_Down(volumeDownKey)) _Press(volumeDownKey);
            else if (_Down(volumeUpKey)) _Press(volumeUpKey);
            else if (_Down(muteKey)) _Press(muteKey);
        }

        private bool _Down(KeyCode key)
        {
            return key != KeyCode.None && Input.GetKeyDown(key);
        }

        public void _Press(KeyCode key)
        {
            if (key == KeyCode.None || _Typing() || !_MayAnswer()) return;
            if (key == fullscreenKey)
            {
                AsoOverlay shown = _Overlay();
                if (Utilities.IsValid(shown) && (allowed || shown.Fullscreen)) shown._SetFullscreen(!shown.Fullscreen);
                return;
            }
            if (!allowed) return;
            AsoAudio audioOut = player.Audio;
            if (key == resyncKey) player._Resync();
            else if (key == subtitlesKey) _Subtitles();
            else if (key == volumeDownKey && Utilities.IsValid(audioOut)) _StepVolume(audioOut, -0.05f);
            else if (key == volumeUpKey && Utilities.IsValid(audioOut)) _StepVolume(audioOut, 0.05f);
            else if (key == muteKey && Utilities.IsValid(audioOut)) audioOut._ToggleMute();
        }

        // Same as the panel button, which offers the tracks when none is in the viewer's language.
        private void _Subtitles()
        {
            AsoUI panel = _NearestPanel();
            AsoSubtitles subs = player.Subtitles;
            if (Utilities.IsValid(panel)) panel._UI_SubtitleKey();
            else if (Utilities.IsValid(subs)) subs._SetEnabled(!subs.Enabled);
        }

        private AsoUI _NearestPanel()
        {
            VRCPlayerApi local = Networking.LocalPlayer;
            Vector3 viewer = Utilities.IsValid(local) ? local.GetPosition() : transform.position;
            AsoUI nearest = null;
            float least = float.MaxValue;
            for (int i = 0; panels != null && i < panels.Length; i++)
            {
                AsoUI panel = panels[i];
                if (!Utilities.IsValid(panel) || panel.handheld || !panel.gameObject.activeInHierarchy) continue;
                float distance = Vector3.Distance(viewer, panel.transform.position);
                if (distance >= least) continue;
                least = distance;
                nearest = panel;
            }
            return nearest;
        }

        private void _StepVolume(AsoAudio audioOut, float by)
        {
            if (by > 0f && audioOut.Muted) audioOut._SetMuted(false);
            audioOut._SetVolume(Mathf.Clamp01(Mathf.Round((audioOut.Volume + by) * 20f) / 20f));
        }
    }
}
