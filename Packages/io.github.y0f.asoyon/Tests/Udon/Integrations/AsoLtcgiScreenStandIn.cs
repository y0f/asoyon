#if !COMPILER_UDONSHARP
using UnityEngine;

namespace Asoyon.Tests
{
    // The fields of pi.LTCGI.LTCGI_Screen 1.7 that the setup uses.
    public class AsoLtcgiScreenStandIn : MonoBehaviour
    {
        public enum Mode
        {
            Static,
            Texture,
            SingleUV,
            AudioLink,
        }

        public Mode ColorMode;
        public int TextureIndex = 3;
        public bool Dynamic;
        public bool Cylinder;
    }
}
#endif
