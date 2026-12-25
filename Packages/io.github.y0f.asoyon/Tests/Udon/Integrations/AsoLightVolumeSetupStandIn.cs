#if !COMPILER_UDONSHARP
using UnityEngine;

namespace Asoyon.Tests
{
    // VRCLightVolumes.LightVolumeSetup 2, which has the switches that version 3 has on the manager.
    public class AsoLightVolumeSetupStandIn : MonoBehaviour
    {
        public bool AutoUpdateVolumes;
        public bool AutoUpdateTextures;

        [System.NonSerialized] public int synced;

        public void SyncUdonScript()
        {
            synced++;
        }
    }
}
#endif
