#if !COMPILER_UDONSHARP
using UnityEngine;

namespace Asoyon.Tests
{
    // VRCLightVolumes.PointLightVolumeInstance 3.
    public class AsoPointLightVolumeStandIn3 : MonoBehaviour
    {
        public bool IsDynamic;
        public int LightType;
        public Color Color = Color.white;
        public float Intensity = 100f;
        public int Projection;
        public Object Cookie;
        // The real component derives this from the two fields above.
        public Texture CustomTexture;
        public int ProjectionMode;
        public bool AutoUpdateCustomTexture;
    }
}
#endif
