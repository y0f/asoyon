// asoyon by y0f (jonathan)
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;

namespace Asoyon
{
    public abstract class AsoHook : UdonSharpBehaviour
    {
        [HideInInspector] public bool cancel;

        public virtual void _AsoBefore(AsoPlayer player, int action, VRCPlayerApi caller, VRCUrl main, VRCUrl alt, float value, int id) { }
    }
}
