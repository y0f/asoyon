using UdonSharp;
using UnityEngine;

namespace Asoyon.Tests
{
    // The fields of AudioLink.AudioLink 3 that the setup uses. AsoAudio only takes an UdonSharp behaviour.
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class AsoAudioLinkStandIn : UdonSharpBehaviour
    {
        public AudioSource audioSource;
        public AudioSource optionalRightAudioSource;
        public bool autoSetMediaState = true;
    }
}
