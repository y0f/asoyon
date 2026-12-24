using UnityEngine;

namespace RenderHeads.Media.AVProVideo
{
    // Stands in for AVPro's MediaPlayer, which exists only in the VRChat client. An animation clip refers to
    // the class by script GUID, assembly and field name, so all three match the real one.
    [AddComponentMenu("")]
    internal class MediaPlayer : MonoBehaviour
    {
#pragma warning disable 0414
        [SerializeField] private float _playbackRate = 1f;
#pragma warning restore 0414
    }
}
