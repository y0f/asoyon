#if !COMPILER_UDONSHARP
using UnityEngine;

namespace Asoyon.Tests
{
    // The fields of pi.LTCGI.LTCGI_Controller 1.7 that the setup uses.
    public class AsoLtcgiControllerStandIn : MonoBehaviour
    {
        public Texture VideoTexture;
        public GameObject ConfiguredAdapter;
        public bool FastSampling;

        [System.NonSerialized] public int updates;

        public void UpdateMaterials()
        {
            updates++;
        }
    }
}
#endif
