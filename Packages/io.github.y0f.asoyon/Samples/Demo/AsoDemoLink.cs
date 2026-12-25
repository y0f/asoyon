// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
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
