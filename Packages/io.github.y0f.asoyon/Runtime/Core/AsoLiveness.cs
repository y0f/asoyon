// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
namespace Asoyon.Core
{
    public static class AsoLiveness
    {
        private const int STAGGERED_RANKS = 3;
        private const double HOLLOW_MARGIN = 2.0;

        public static void Tick(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            double[] cd = (double[])bag[AsoK.BAG_CFG_D];
#if !COMPILER_UDONSHARP
            if (AsoMut.Off(bag, AsoMut.LIVENESS_TAKEOVER)) return;
#endif
            if (bi[AsoK.I_ROLE] != AsoK.R_VIEWER || !AsoRole.HasState(bag))
            {
                // Both times belong to an owner this client was watching; kept, they would let it skip the hold or its rank's turn later.
                bd[AsoK.D_TAKEOVER_AT] = AsoK.NO_TIME;
                bd[AsoK.D_OWNER_MISSING_SINCE] = AsoK.NO_TIME;
                return;
            }
            if (AsoRole.WokeLately(bag))
            {
                bd[AsoK.D_TAKEOVER_AT] = AsoK.NO_TIME;
                bd[AsoK.D_OWNER_MISSING_SINCE] = AsoK.NO_TIME;
                return;
            }
            if (!OwnerDead(bag))
            {
                bd[AsoK.D_TAKEOVER_AT] = AsoK.NO_TIME;
                return;
            }
            int rank = Rank(bag);
            if (rank < 0) return;

            double now = bd[AsoK.D_NOW_LOCAL];
            double rearm = STAGGERED_RANKS * cd[AsoK.CD_RANK_STAGGER];
            if (bd[AsoK.D_TAKEOVER_AT] == AsoK.NO_TIME)
            {
                bd[AsoK.D_TAKEOVER_AT] = now + (rank < STAGGERED_RANKS
                    ? rank * cd[AsoK.CD_RANK_STAGGER]
                    : rearm + AsoNum.Random01(bi) * cd[AsoK.CD_RANK_SPREAD]);
            }
            if (now < bd[AsoK.D_TAKEOVER_AT]) return;
            AsoKernel.Emit(bag, AsoK.CMD_TAKE_OWNERSHIP, 0, 0, 0, 0.0, null);
            bd[AsoK.D_TOOK_AT] = now;
            bd[AsoK.D_TAKEOVER_AT] = now + rearm;
        }

        public static bool OwnerDead(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            double[] cd = (double[])bag[AsoK.BAG_CFG_D];
            double now = bd[AsoK.D_NOW_LOCAL];

            int owner = AsoRole.RosterIndex(bag, bi[AsoK.I_OWNER_ID]);
            if (owner < 0
#if !COMPILER_UDONSHARP
                && !AsoMut.Off(bag, AsoMut.OWNER_ID_GUARD)
#endif
                )
            {
                if (bd[AsoK.D_OWNER_MISSING_SINCE] == AsoK.NO_TIME) bd[AsoK.D_OWNER_MISSING_SINCE] = now;
                if (now - bd[AsoK.D_OWNER_MISSING_SINCE] >= cd[AsoK.CD_OWNER_MISSING_HOLD]) return true;
            }
            else
            {
                bd[AsoK.D_OWNER_MISSING_SINCE] = AsoK.NO_TIME;
                int[] ri = (int[])bag[AsoK.BAG_ROSTER_I];
                double[] rd = (double[])bag[AsoK.BAG_ROSTER_D];
                double since = rd[owner * AsoK.RD_STRIDE + AsoK.RD_SUSPENDED_SINCE];
                if ((ri[owner * AsoK.RS_STRIDE + AsoK.RS_FLAGS] & AsoK.RF_SUSPENDED) != 0
                    && since != AsoK.NO_TIME && now - since > cd[AsoK.CD_SUSPEND_DEBOUNCE])
                {
                    return true;
                }
            }
            double hollowAt = bd[AsoK.D_HOLLOW_AT];
            if (hollowAt != AsoK.NO_TIME && now - hollowAt < cd[AsoK.CD_BEAT_INTERVAL] + HOLLOW_MARGIN) return true;
            double signal = bd[AsoK.D_LAST_OWNER_SIGNAL];
            return signal != AsoK.NO_TIME && now - signal > cd[AsoK.CD_OWNER_SILENT];
        }

        public static int Rank(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            double[] cd = (double[])bag[AsoK.BAG_CFG_D];
            int[] ri = (int[])bag[AsoK.BAG_ROSTER_I];
            double[] rd = (double[])bag[AsoK.BAG_ROSTER_D];
            int local = bi[AsoK.I_LOCAL_ID];
            int owner = bi[AsoK.I_OWNER_ID];
            double bornBefore = bd[AsoK.D_NOW_LOCAL] - cd[AsoK.CD_ELIGIBLE_AGE];
            int count = bi[AsoK.I_ROSTER_COUNT];
            int rank = 0;
            bool eligible = false;
            for (int i = 0; i < count; i++)
            {
                int id = ri[i * AsoK.RS_STRIDE + AsoK.RS_ID];
                if (id == owner || id > local) continue;
                if ((ri[i * AsoK.RS_STRIDE + AsoK.RS_FLAGS] & AsoK.RF_SUSPENDED) != 0) continue;
                if (rd[i * AsoK.RD_STRIDE + AsoK.RD_FIRST_SEEN] > bornBefore) continue;
                if (id == local) eligible = true;
                else rank++;
            }
            return eligible ? rank : -1;
        }

        public static bool AllowTransfer(int requesterId, int requestedOwnerId, int mode, bool ownerMissingOrSuspended)
        {
            if (requesterId != requestedOwnerId) return false;
            return mode != AsoK.TRANSFER_STRICT || ownerMissingOrSuspended;
        }
    }
}
