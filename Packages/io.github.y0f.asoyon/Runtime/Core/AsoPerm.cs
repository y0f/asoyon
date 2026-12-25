// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
namespace Asoyon.Core
{
    public static class AsoPerm
    {
        public static int Tier(object[] bag, int playerId, int callerFlags)
        {
            int[] ci = (int[])bag[AsoK.BAG_CFG_I];
            if ((callerFlags & AsoK.RF_ALLOWLISTED) != 0) return AsoK.TIER_ALLOWLIST;
            if ((callerFlags & AsoK.RF_INSTANCE_OWNER) != 0 && ci[AsoK.CI_INSTANCE_OWNER_COUNTS] != 0) return AsoK.TIER_INSTANCE_OWNER;
            if ((callerFlags & AsoK.RF_MASTER) != 0 && ci[AsoK.CI_MASTER_COUNTS] != 0) return AsoK.TIER_MASTER;
            int[] grants = (int[])bag[AsoK.BAG_GRANTS];
            if (grants == null) return AsoK.TIER_EVERYONE;
            for (int i = 0; i < grants.Length; i++)
            {
                if (grants[i] == playerId) return AsoK.TIER_GRANTED;
            }
            return AsoK.TIER_EVERYONE;
        }

        public static int ActionOf(int kind, bool ownEntry)
        {
            switch (kind)
            {
                case AsoK.REQ_PLAY_URL: return AsoK.ACT_PLAY_URL;
                case AsoK.REQ_ENQUEUE: return AsoK.ACT_ENQUEUE;
                case AsoK.REQ_QUEUE_REMOVE: return ownEntry ? AsoK.ACT_QUEUE_REMOVE_OWN : AsoK.ACT_QUEUE_REMOVE;
                case AsoK.REQ_QUEUE_MOVE: return AsoK.ACT_QUEUE_MOVE;
                case AsoK.REQ_QUEUE_CLEAR: return AsoK.ACT_QUEUE_CLEAR;
                case AsoK.REQ_PLAY_ENTRY: return AsoK.ACT_PLAY_ENTRY;
                case AsoK.REQ_PLAY_TRACK: return AsoK.ACT_PLAY_TRACK;
                case AsoK.REQ_SET_PAUSED: return AsoK.ACT_PAUSE;
                case AsoK.REQ_SEEK: return AsoK.ACT_SEEK;
                case AsoK.REQ_SET_SPEED: return AsoK.ACT_SPEED;
                case AsoK.REQ_SET_REPEAT: return AsoK.ACT_REPEAT;
                case AsoK.REQ_SET_SHUFFLE: return AsoK.ACT_SHUFFLE;
                case AsoK.REQ_SET_AB: return AsoK.ACT_AB;
                case AsoK.REQ_ADVANCE: return AsoK.ACT_ADVANCE;
                case AsoK.REQ_STOP: return AsoK.ACT_STOP;
                case AsoK.REQ_SET_LOCKED: return AsoK.ACT_LOCK;
                case AsoK.REQ_GRANT: return AsoK.ACT_GRANT;
                case AsoK.REQ_SET_VIDEO_MODE: return AsoK.ACT_VIDEO_MODE;
                case AsoK.REQ_SET_BACKEND_HINT: return AsoK.ACT_BACKEND_HINT;
                case AsoK.REQ_ADD_SUBTITLE: return AsoK.ACT_SUBTITLE;
                case AsoK.REQ_REMOVE_SUBTITLE: return AsoK.ACT_SUBTITLE;
                case AsoK.REQ_SET_TITLE: return AsoK.ACT_TITLE;
                case AsoK.REQ_RELOAD_ALL: return AsoK.ACT_RELOAD_ALL;
                default: return -1;
            }
        }

        public static int Check(object[] bag, int action, int tier, bool isAdder)
        {
            if (action < 0 || action >= AsoK.ACT_COUNT) return AsoK.RES_PERMISSION;
            int[] bi = (int[])bag[AsoK.BAG_I];
            bool locked = (bi[AsoK.I_FLAGS] & AsoK.F_LOCKED) != 0;
            bool exempt = isAdder && (action == AsoK.ACT_SUBTITLE || action == AsoK.ACT_TITLE);
            if (exempt || tier >= MinTier(bag, action, locked)) return AsoK.RES_OK;
            if (locked && tier >= MinTier(bag, action, false)) return AsoK.RES_LOCKED;
            return AsoK.RES_PERMISSION;
        }

        // Media that failed for everyone plays for nobody, so a restart needs no more than playing the link again.
        public static int CheckReloadAll(object[] bag, int tier)
        {
            int result = Check(bag, AsoK.ACT_RELOAD_ALL, tier, false);
            if (result == AsoK.RES_OK || ((int[])bag[AsoK.BAG_I])[AsoK.I_PHASE] != AsoK.PHASE_FAILED) return result;
            return Check(bag, AsoK.ACT_PLAY_URL, tier, false);
        }

        private static int MinTier(object[] bag, int action, bool locked)
        {
            int[] tiers = (int[])bag[AsoK.BAG_CFG_TIERS];
            if (tiers != null && tiers.Length >= 2 * AsoK.ACT_COUNT) return tiers[(locked ? AsoK.ACT_COUNT : 0) + action];
            return DefaultTier((int[])bag[AsoK.BAG_CFG_I], action, locked);
        }

        // For a player whose tier tables were not baked.
        private static int DefaultTier(int[] ci, int action, bool locked)
        {
            int lockTier = ci[AsoK.CI_LOCK_TIER];
            switch (action)
            {
                case AsoK.ACT_QUEUE_REMOVE_OWN: return AsoK.TIER_EVERYONE;
                case AsoK.ACT_QUEUE_REMOVE:
                case AsoK.ACT_QUEUE_MOVE:
                case AsoK.ACT_QUEUE_CLEAR: return ControlTier(ci);
                case AsoK.ACT_SUBTITLE:
                case AsoK.ACT_TITLE:
                case AsoK.ACT_LOCK:
                case AsoK.ACT_RELOAD_ALL: return lockTier;
                case AsoK.ACT_GRANT: return ci[AsoK.CI_GRANT_TIER];
                case AsoK.ACT_ROLL_CALL: return ci[AsoK.CI_ROLL_CALL_TIER];
                case AsoK.ACT_ENQUEUE:
                    if (!locked || ci[AsoK.CI_LOCKED_ALLOWS_ENQUEUE] != 0) return AsoK.TIER_EVERYONE;
                    return ControlTier(ci);
                default: return locked ? ControlTier(ci) : AsoK.TIER_EVERYONE;
            }
        }

        // A grant opens the lock only when whoever gives it could open the lock too.
        private static int ControlTier(int[] ci)
        {
            int lockTier = ci[AsoK.CI_LOCK_TIER];
            return lockTier > AsoK.TIER_GRANTED && ci[AsoK.CI_GRANT_TIER] >= lockTier ? AsoK.TIER_GRANTED : lockTier;
        }
    }
}
