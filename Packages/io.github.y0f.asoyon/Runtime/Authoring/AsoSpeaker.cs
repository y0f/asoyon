// asoyon by y0f (jonathan)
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

    // The numbers of VRCAVProVideoSpeaker.ChannelMode.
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
        // Empty: the player this object lies under.
        public AsoConfig config;
        public AsoSpeakerBackends backends = AsoSpeakerBackends.Both;
        public AsoSpeakerChannel channel = AsoSpeakerChannel.StereoMix;
        public AsoAudioLinkRole audioLinkRole = AsoAudioLinkRole.None;
    }
}
