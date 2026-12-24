// asoyon by y0f (jonathan)
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace Asoyon
{
    // Keys of the desktop viewer. Update runs only near a screen or in fullscreen; a check once per second decides that.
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

        // Every panel has an overlay of its own. The one that fills the view was perhaps opened on another panel.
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
            for (int i = 0; screens != null && i < screens.Length; i++)
            {
                if (Utilities.IsValid(screens[i]) && Vector3.Distance(position, screens[i].position) <= radius) return true;
            }
            return false;
        }

        private void Update()
        {
            // Fullscreen covers the whole view, so there is always a key that leaves it, also when the shortcuts are off.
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
            if (key == KeyCode.None || _Typing()) return;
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
            else if (key == muteKey && Utilities.IsValid(audioOut)) audioOut._SetMuted(!audioOut.Muted);
        }

        // The same as the button on a panel, which offers the tracks when none is in the language of the viewer.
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
