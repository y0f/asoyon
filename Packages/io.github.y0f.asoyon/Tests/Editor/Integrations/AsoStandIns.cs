using System;
using System.Collections.Generic;
using Asoyon.Editor;

namespace Asoyon.Tests
{
    // Replaces all four packages with stand-ins, also in a project that has the real ones.
    public sealed class AsoStandIns : IDisposable
    {
        private readonly Func<string, Type> before = AsoForeign.Find;

        public AsoStandIns(bool lightVolumesTwo = false)
        {
            Dictionary<string, Type> types = new Dictionary<string, Type>
            {
                [AsoIntegrationSetup.AudioLink.Type] = typeof(AsoAudioLinkStandIn),
                [AsoIntegrationSetup.Ltcgi.Type] = typeof(AsoLtcgiControllerStandIn),
                [AsoLtcgiSetup.Screen] = typeof(AsoLtcgiScreenStandIn),
                [AsoIntegrationSetup.LightVolumes.Type] = typeof(AsoLightVolumeManagerStandIn),
                [AsoIntegrationSetup.Vrsl.Type] = typeof(AsoVrslPanelStandIn),
            };
            if (lightVolumesTwo)
            {
                types["VRCLightVolumes.PointLightVolume"] = typeof(AsoPointLightVolumeStandIn2);
                types["VRCLightVolumes.LightVolumeSetup"] = typeof(AsoLightVolumeSetupStandIn);
            }
            else types["VRCLightVolumes.PointLightVolumeInstance"] = typeof(AsoPointLightVolumeStandIn3);
            AsoForeign.Find = name => types.TryGetValue(name, out Type type) ? type : null;
        }

        public void Dispose()
        {
            AsoForeign.Find = before;
        }
    }
}
