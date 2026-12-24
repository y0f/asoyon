#if !COMPILER_UDONSHARP
using UnityEngine;

namespace Asoyon.Tests
{
    // VRCLightVolumes.PointLightVolume 2.
    public class AsoPointLightVolumeStandIn2 : MonoBehaviour
    {
        public enum LightType
        {
            PointLight,
            SpotLight,
            AreaLight,
        }

        public enum LightShape
        {
            Parametric,
            LUT,
            Custom,
        }

        public bool Dynamic;
        public LightType Type;
        public Color Color = Color.white;
        public float Intensity = 100f;
        public LightShape Shape;
        public Object Cookie;

        [System.NonSerialized] public int synced;

        public void SyncUdonScript()
        {
            synced++;
        }
    }
}
#endif
