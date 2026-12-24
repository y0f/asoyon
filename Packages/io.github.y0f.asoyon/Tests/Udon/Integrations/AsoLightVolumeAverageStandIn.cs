#if !COMPILER_UDONSHARP
using UnityEngine;

namespace Asoyon.Tests
{
    // VRCLightVolumes.LightVolumeTVGI.
    public class AsoLightVolumeAverageStandIn : MonoBehaviour
    {
        public Texture TargetRenderTexture;
        public AsoLightVolumeStandIn[] TargetLightVolumes = new AsoLightVolumeStandIn[0];
        public Component[] TargetPointLightVolumes = new Component[0];
    }
}
#endif
