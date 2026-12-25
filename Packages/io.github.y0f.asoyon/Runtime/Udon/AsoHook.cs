// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;

namespace Asoyon
{
    public abstract class AsoHook : UdonSharpBehaviour
    {
        [HideInInspector] public bool cancel;

        public virtual void _AsoBefore(AsoPlayer player, int action, VRCPlayerApi caller, VRCUrl main, VRCUrl alt, float value, int id) { }
    }
}
