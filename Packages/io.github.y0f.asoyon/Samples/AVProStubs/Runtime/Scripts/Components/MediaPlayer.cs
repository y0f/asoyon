using UnityEngine;

namespace RenderHeads.Media.AVProVideo
{
    // Stands in for AVPro's MediaPlayer, which exists only in the VRChat client. Animation clips refer to it by script GUID,
    // assembly and field name, so all three must match.
    [AddComponentMenu("")]
    internal class MediaPlayer : MonoBehaviour
    {
#pragma warning disable 0414
        [SerializeField] private float _playbackRate = 1f;
#pragma warning restore 0414
    }
}
