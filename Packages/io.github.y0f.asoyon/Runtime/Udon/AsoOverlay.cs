// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using TMPro;
using UdonSharp;
using UnityEngine;
using VRC.SDK3.Rendering;
using VRC.SDKBase;

namespace Asoyon
{
    // Shows what follows the head: the desktop fullscreen picture with its messages, and subtitles attached to the view in VR.
    // The behaviour is disabled unless one of them shows, to avoid an event per frame.
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class AsoOverlay : UdonSharpBehaviour
    {
        public const float CHECK_SECONDS = 1f;
        public const float MESSAGE_SECONDS = 3f;
        public const float VIEW_DISTANCE = 2f;
        // Height of the picture that the subtitles in view are laid out for, in metres at VIEW_DISTANCE.
        public const float VIEW_HEIGHT = 1.35f;

        public AsoPlayer player;
        public float radius;
        public Transform[] screens;
        public AsoUI ui;
        public Renderer picture;
        // Holds a Subtitle Overlay part laid out for a picture one unit high and 16:9.
        public Transform subtitles;
        // One line at the top of the fullscreen picture.
        public TextMeshProUGUI line;
        // The keys that leave fullscreen, as the viewer reads them.
        public string exitKeys = "Esc";

        private bool fullscreen;
        private bool inView;
        private MaterialPropertyBlock block;
        private string status = "";
        private string message = "";
        private float messageUntil;

        public bool Fullscreen => fullscreen;

        private void Start()
        {
            _Show();
            _Check();
        }

        public void _SetFullscreen(bool on)
        {
            if (on == fullscreen) return;
            VRCPlayerApi local = Networking.LocalPlayer;
            if (on && (!Utilities.IsValid(player.Output) || !Utilities.IsValid(player.Output.outputTexture) || Utilities.IsValid(local) && local.IsUserInVR())) return;
            fullscreen = on;
            if (Utilities.IsValid(player.Output)) player.Output._ViewOutput(on);
            message = "";
            if (on)
            {
                if (block == null) block = new MaterialPropertyBlock();
                block.SetTexture("_MainTex", player.Output.outputTexture);
                picture.SetPropertyBlock(block);
            }
            _Show();
            if (Utilities.IsValid(ui)) ui._OnFullscreenChanged();
        }

        // Stays until the status changes, for a picture that does not play.
        public void _SetStatus(string text)
        {
            if (text == status) return;
            status = text;
            _ShowLine();
        }

        // Covers the status for a moment.
        public void _Say(string text)
        {
            message = text;
            messageUntil = Time.realtimeSinceStartup + MESSAGE_SECONDS;
            _ShowLine();
        }

        public void _MessageOver()
        {
            if (message == "" || Time.realtimeSinceStartup < messageUntil) return;
            message = "";
            _ShowLine();
        }

        private void _ShowLine()
        {
            if (!Utilities.IsValid(line)) return;
            string text = message != "" ? message : status;
            line.gameObject.SetActive(fullscreen && text != "");
            line.text = text;
        }

        public void _Check()
        {
            bool wanted = _WantsView();
            if (wanted != inView)
            {
                inView = wanted;
                _Show();
            }
            SendCustomEventDelayedSeconds(nameof(_Check), CHECK_SECONDS);
        }

        // Also false when the viewer is away from the screens.
        private bool _WantsView()
        {
            VRCPlayerApi local = Networking.LocalPlayer;
            if (!Utilities.IsValid(local) || !local.IsUserInVR()) return false;
            AsoSubtitles subs = player.Subtitles;
            if (!Utilities.IsValid(subs) || !subs.Enabled || !subs.AttachToView) return false;
            Vector3 at = local.GetPosition();
            for (int i = 0; screens != null && i < screens.Length; i++)
            {
                if (Utilities.IsValid(screens[i]) && Vector3.Distance(at, screens[i].position) <= radius) return true;
            }
            return false;
        }

        private void _Show()
        {
            picture.gameObject.SetActive(fullscreen);
            if (Utilities.IsValid(subtitles)) subtitles.gameObject.SetActive(fullscreen || inView);
            enabled = fullscreen || inView;
            _ShowLine();
        }

        public override void PostLateUpdate()
        {
            _MessageOver();
            VRCCameraSettings view = VRCCameraSettings.ScreenCamera;
            if (!Utilities.IsValid(view)) return;
            if (fullscreen) _Place(view.Position, view.Rotation, view.NearClipPlane * 1.5f, view.FieldOfView, view.Aspect);
            else _PlaceView(view.Position, view.Rotation);
        }

        public void _Place(Vector3 position, Quaternion rotation, float distance, float fieldOfView, float aspect)
        {
            float height = 2f * distance * Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);
            Vector3 at = position + rotation * Vector3.forward * distance;
            Transform quad = picture.transform;
            quad.SetPositionAndRotation(at, rotation);
            _Scale(quad, height * aspect, height);
            if (!Utilities.IsValid(subtitles)) return;
            // The text is sized to the picture, which is lower than the window when the window is narrower.
            float shape = _PictureAspect();
            float tall = aspect < shape ? height * aspect / shape : height;
            subtitles.SetPositionAndRotation(at, rotation);
            _Scale(subtitles, tall, tall);
        }

        public void _PlaceView(Vector3 position, Quaternion rotation)
        {
            if (!Utilities.IsValid(subtitles)) return;
            subtitles.SetPositionAndRotation(position + rotation * Vector3.forward * VIEW_DISTANCE, rotation);
            _Scale(subtitles, VIEW_HEIGHT, VIEW_HEIGHT);
        }

        // In metres, also when the controls or the player around them are scaled.
        private void _Scale(Transform item, float width, float height)
        {
            Vector3 around = transform.lossyScale;
            item.localScale = new Vector3(width / around.x, height / around.y, height / around.z);
        }

        private float _PictureAspect()
        {
            Texture shown = Utilities.IsValid(player.Output) ? player.Output.outputTexture : null;
            return Utilities.IsValid(shown) && shown.height > 0 ? (float)shown.width / shown.height : 16f / 9f;
        }
    }
}
