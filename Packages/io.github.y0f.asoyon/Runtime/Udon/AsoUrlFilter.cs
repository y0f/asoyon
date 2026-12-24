// asoyon by y0f (jonathan)
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;

namespace Asoyon
{
    public abstract class AsoUrlFilter : UdonSharpBehaviour
    {
        public virtual bool _AsoAllowUrl(AsoPlayer player, VRCPlayerApi caller, VRCUrl main, VRCUrl alt) { return true; }
    }
}
