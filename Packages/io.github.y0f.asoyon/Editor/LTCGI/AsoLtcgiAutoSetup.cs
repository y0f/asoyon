// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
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
