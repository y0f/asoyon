// asoyon by y0f (jonathan)
using pi.LTCGI;
using UnityEngine;

namespace Asoyon.Editor
{
    // Adds an Auto-Configure button per player to LTCGI's inspector. LTCGI finds the class by its interface in every assembly
    // whose name contains Assembly-CSharp-Editor, and calls it for each repaint.
    public class AsoLtcgiAutoSetup : ILTCGI_AutoSetup
    {
        public GameObject AutoSetupEditor(LTCGI_Controller controller)
        {
            foreach (AsoConfig config in AsoSceneProcessor.InScene<AsoConfig>(controller.gameObject.scene))
            {
                if (GUILayout.Button("Auto-Configure " + AsoPlayerParts.PathOf(config))) return AsoIntegrationSetup.Ltcgi.Setup(config, controller);
            }
            return null;
        }
    }
}
