// asoyon by y0f (jonathan)
using UdonSharp;
using UnityEngine;
using VRC.SDK3.Rendering;
using VRC.SDKBase;

namespace Asoyon
{
    // What moves with the head: the desktop fullscreen picture, and the subtitles of a VR viewer who wants them in view.
    // The behaviour is disabled unless one of the two shows, so the event per frame costs nothing otherwise.
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class AsoOverlay : UdonSharpBehaviour
    {
        public const float CHECK_SECONDS = 1f;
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

        private bool fullscreen;
        private bool inView;
        private MaterialPropertyBlock block;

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
            if (on && (!Utilities.IsValid(player.Output) || !Utilities.IsValid(player.Output.OutputTexture) || Utilities.IsValid(local) && local.IsUserInVR())) return;
            fullscreen = on;
            if (on)
            {
                if (block == null) block = new MaterialPropertyBlock();
                block.SetTexture("_MainTex", player.Output.OutputTexture);
                picture.SetPropertyBlock(block);
            }
            _Show();
            if (Utilities.IsValid(ui)) ui._OnFullscreenChanged();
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

        // The subtitles stay behind when the viewer walks away from the screens.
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
        }

        public override void PostLateUpdate()
        {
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
            // The text belongs to the picture, which is lower than the window when the window is narrower.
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
            Texture shown = Utilities.IsValid(player.Output) ? player.Output.OutputTexture : null;
            return Utilities.IsValid(shown) && shown.height > 0 ? (float)shown.width / shown.height : 16f / 9f;
        }
    }
}
