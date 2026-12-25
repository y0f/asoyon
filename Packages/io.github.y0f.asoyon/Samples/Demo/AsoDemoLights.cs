// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace Asoyon.Demo
{
    // The light switch, local to each player. The shaders read _Udon_AsoDemoDark.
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
