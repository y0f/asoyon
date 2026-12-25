// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace Asoyon
{
    // The player loads video only for viewers inside this trigger, or inside another area of the same player.
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class AsoArea : UdonSharpBehaviour
    {
        private const float SETTLE_SECONDS = 1f;
        // VRChat fires the trigger with a capsule around the viewer: this is its centre above the feet, and its radius.
        private const float CAPSULE_CENTRE = 0.8f;
        private const float CAPSULE_RADIUS = 0.2f;

        public AsoPlayer player;

        private bool inside;

        // A trigger does not tell reliably about a viewer who spawned in it, and the first position can be from before the spawn.
        private void OnEnable()
        {
            _Check();
            _CheckSoon();
        }

        private void OnDisable()
        {
            _Set(false);
        }

        public override void OnPlayerTriggerEnter(VRCPlayerApi visitor)
        {
            if (Utilities.IsValid(visitor) && visitor.isLocal) _Set(true);
        }

        public override void OnPlayerTriggerExit(VRCPlayerApi visitor)
        {
            if (Utilities.IsValid(visitor) && visitor.isLocal) _Set(false);
        }

        public override void OnPlayerRespawn(VRCPlayerApi visitor)
        {
            if (Utilities.IsValid(visitor) && visitor.isLocal) _CheckSoon();
        }

        public void _CheckSoon()
        {
            SendCustomEventDelayedSeconds(nameof(_Check), SETTLE_SECONDS);
        }

        public void _Check()
        {
            // The delayed event also arrives after the area was switched off.
            if (!enabled || !gameObject.activeInHierarchy) return;
            VRCPlayerApi local = Networking.LocalPlayer;
            if (!Utilities.IsValid(local)) return;
            Vector3 at = local.GetPosition() + Vector3.up * CAPSULE_CENTRE;
            bool works = false;
            bool within = false;
            foreach (Collider part in GetComponents<Collider>())
            {
                if (!part.isTrigger) continue;
                works = true;
                if (part.enabled && (part.ClosestPoint(at) - at).sqrMagnitude <= CAPSULE_RADIUS * CAPSULE_RADIUS) within = true;
            }
            // An area without a trigger notices nobody. It then keeps nobody out, so the player loads as it does without areas.
            _Set(within || !works);
        }

        public void _Set(bool value)
        {
            if (!Utilities.IsValid(player)) return;
            if (value != inside)
            {
                inside = value;
                player.areasInside += value ? 1 : -1;
            }
            player.SetLocalLoading(player.areasInside > 0);
        }
    }
}
