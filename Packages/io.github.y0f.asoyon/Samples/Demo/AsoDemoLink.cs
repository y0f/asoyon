// asoyon by y0f (jonathan)
using UdonSharp;
using UnityEngine;

namespace Asoyon.Demo
{
    // A world cannot open a browser, so the sign shows an address to copy and a code to scan.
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
            // The open panel hangs in front of the sign and must get the laser.
            sign.enabled = !open;
        }
    }
}
