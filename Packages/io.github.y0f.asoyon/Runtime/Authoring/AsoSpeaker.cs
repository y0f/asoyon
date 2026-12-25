// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using Asoyon.Core;
using UnityEngine;
using VRC.SDKBase;

namespace Asoyon
{
    [Flags]
    public enum AsoSpeakerBackends
    {
        Unity = 1 << AsoK.BACKEND_UNITY,
        [InspectorName("AVPro")] AVPro = 1 << AsoK.BACKEND_AVPRO,
        Both = Unity | AVPro,
    }

    // The values match VRCAVProVideoSpeaker.ChannelMode.
    public enum AsoSpeakerChannel
    {
        StereoMix,
        Left,
        Right,
        Three,
        Four,
        Five,
        Six,
        Seven,
        Eight,
    }

    public enum AsoAudioLinkRole
    {
        None = AsoK.SPK_ROLE_NONE,
        Main = AsoK.SPK_ROLE_MAIN,
        Right = AsoK.SPK_ROLE_RIGHT,
        Tap = AsoK.SPK_ROLE_TAP,
    }

    public class AsoSpeaker : MonoBehaviour, IEditorOnly
    {
        // Empty means the player above this object.
        public AsoConfig config;
        public AsoSpeakerBackends backends = AsoSpeakerBackends.Both;
        public AsoSpeakerChannel channel = AsoSpeakerChannel.StereoMix;
        public AsoAudioLinkRole audioLinkRole = AsoAudioLinkRole.None;
        // Multiplies the volume of the viewer, which replaces the volume of the Audio Source.
        [Range(0f, 1f)] public float level = 1f;
    }
}
