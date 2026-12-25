// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace Asoyon.Demo
{
    // The light switch, local to each player: black light, lit, dark for a film. The room starts under black light,
    // which is what the shaders show while _Udon_AsoDemoLit and _Udon_AsoDemoPlain are both 0.
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class AsoDemoLights : UdonSharpBehaviour
    {
        private const float Seconds = 1.8f;
        private const int BlackLight = 0;
        private const int Lit = 1;
        private const int Dark = 2;

        private int state;
        private bool fading;
        private float lamps;
        private float plain;
        private int litProperty;
        private int plainProperty;

        private void Start()
        {
            litProperty = VRCShader.PropertyToID("_Udon_AsoDemoLit");
            plainProperty = VRCShader.PropertyToID("_Udon_AsoDemoPlain");
            VRCShader.SetGlobalFloat(litProperty, 0f);
            VRCShader.SetGlobalFloat(plainProperty, 0f);
        }

        public override void Interact()
        {
            state = (state + 1) % 3;
            InteractionText = state == BlackLight ? "Lights on" : state == Lit ? "Lights off" : "Black light";
            if (fading) return;
            fading = true;
            _Fade();
        }

        public void _Fade()
        {
            float lit = state == Lit ? 1f : 0f, without = state == BlackLight ? 0f : 1f;
            lamps = Mathf.MoveTowards(lamps, lit, Time.deltaTime / Seconds);
            plain = Mathf.MoveTowards(plain, without, Time.deltaTime / Seconds);
            VRCShader.SetGlobalFloat(litProperty, Mathf.SmoothStep(0f, 1f, lamps));
            VRCShader.SetGlobalFloat(plainProperty, Mathf.SmoothStep(0f, 1f, plain));
            fading = lamps != lit || plain != without;
            if (fading) SendCustomEventDelayedFrames(nameof(_Fade), 1);
        }
    }
}
