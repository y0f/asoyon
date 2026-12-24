// asoyon by y0f (jonathan)
using UdonSharp;
using UnityEngine;

namespace Asoyon.Demo
{
    // The sign at the door. A world cannot open a browser, so it shows the address to copy and a code to scan.
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class AsoDemoLink : UdonSharpBehaviour
    {
        public GameObject panel;
        public Collider sign;

        public override void Interact()
        {
            _Show(true);
        }

        public void _Close()
        {
            _Show(false);
        }

        private void _Show(bool open)
        {
            panel.SetActive(open);
            // The panel hangs before the sign and takes the laser.
            sign.enabled = !open;
        }
    }
}
