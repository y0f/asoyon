// asoyon by y0f (jonathan)
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace Asoyon.Demo
{
    // The lamp on the table is the light switch, for each player alone. Everything that fades reads one shader value.
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class AsoDemoLights : UdonSharpBehaviour
    {
        private const float Seconds = 1.8f;

        private bool dark;
        private bool fading;
        private float shade;
        private int property;

        private void Start()
        {
            property = VRCShader.PropertyToID("_Udon_AsoDemoDark");
            VRCShader.SetGlobalFloat(property, 0f);
        }

        public override void Interact()
        {
            dark = !dark;
            InteractionText = dark ? "Lights on" : "Lights off";
            if (fading) return;
            fading = true;
            _Fade();
        }

        // Runs from frame to frame only while the light changes.
        public void _Fade()
        {
            float goal = dark ? 1f : 0f;
            shade = Mathf.MoveTowards(shade, goal, Time.deltaTime / Seconds);
            VRCShader.SetGlobalFloat(property, Mathf.SmoothStep(0f, 1f, shade));
            fading = shade != goal;
            if (fading) SendCustomEventDelayedFrames(nameof(_Fade), 1);
        }
    }
}
