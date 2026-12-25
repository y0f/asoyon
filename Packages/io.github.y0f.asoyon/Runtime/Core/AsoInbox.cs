// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
namespace Asoyon.Core
{
    public static class AsoInbox
    {
        public static bool Post(object[] bag, int ev, int[] argI, double[] argD, object[] argO, bool front)
        {
            // Code 0 means "nothing waits" to every reader of the inbox.
            if (ev <= 0) return false;
            int[] bi = (int[])bag[AsoK.BAG_I];
            bool tick = ev == AsoK.EV_TIMER && argI != null && argI.Length > 0 && argI[0] == AsoK.T_TICK;
            if (tick && bi[AsoK.I_INBOX_TICK] != 0) return true;
            int count = bi[AsoK.I_INBOX_COUNT];
            int room = Reserved(ev) ? AsoK.INBOX_CAP : AsoK.INBOX_CAP - AsoK.INBOX_RESERVE;
#if !COMPILER_UDONSHARP
            if (AsoMut.Off(bag, AsoMut.INBOX_RESERVE)) room = AsoK.INBOX_CAP;
#endif
            if (count >= room)
            {
                if (bi[AsoK.I_INBOX_DROPPED] < int.MaxValue) bi[AsoK.I_INBOX_DROPPED]++;
                return false;
            }
            int head = bi[AsoK.I_INBOX_HEAD];
            int at = (head + count) % AsoK.INBOX_CAP;
            if (front)
            {
                at = (head + AsoK.INBOX_CAP - 1) % AsoK.INBOX_CAP;
                bi[AsoK.I_INBOX_HEAD] = at;
            }
            int[] ri = (int[])bag[AsoK.BAG_INBOX_I];
            double[] rd = (double[])bag[AsoK.BAG_INBOX_D];
            object[] ro = (object[])bag[AsoK.BAG_INBOX_O];
            int ni = argI == null ? 0 : argI.Length;
            int nd = argD == null ? 0 : argD.Length;
            int no = argO == null ? 0 : argO.Length;
            ri[at * AsoK.INBOX_STRIDE] = ev;
            for (int i = 0; i < AsoK.ARG_I; i++) ri[at * AsoK.INBOX_STRIDE + 1 + i] = i < ni ? argI[i] : 0;
            for (int i = 0; i < AsoK.ARG_D; i++) rd[at * AsoK.ARG_D + i] = i < nd ? argD[i] : 0.0;
            for (int i = 0; i < AsoK.ARG_O; i++) ro[at * AsoK.ARG_O + i] = i < no ? argO[i] : null;
            bi[AsoK.I_INBOX_COUNT] = count + 1;
            if (tick) bi[AsoK.I_INBOX_TICK] = 1;
            return true;
        }

        public static int Count(object[] bag)
        {
            return ((int[])bag[AsoK.BAG_I])[AsoK.I_INBOX_COUNT];
        }

        // A null array discards that part of the event.
        public static int Take(object[] bag, int[] argI, double[] argD, object[] argO)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            int count = bi[AsoK.I_INBOX_COUNT];
            if (count <= 0) return 0;
            int at = bi[AsoK.I_INBOX_HEAD];
            int[] ri = (int[])bag[AsoK.BAG_INBOX_I];
            double[] rd = (double[])bag[AsoK.BAG_INBOX_D];
            object[] ro = (object[])bag[AsoK.BAG_INBOX_O];
            int ev = ri[at * AsoK.INBOX_STRIDE];
            if (ev == AsoK.EV_TIMER && ri[at * AsoK.INBOX_STRIDE + 1] == AsoK.T_TICK) bi[AsoK.I_INBOX_TICK] = 0;
            if (argI != null)
            {
                for (int i = 0; i < AsoK.ARG_I && i < argI.Length; i++) argI[i] = ri[at * AsoK.INBOX_STRIDE + 1 + i];
            }
            if (argD != null)
            {
                for (int i = 0; i < AsoK.ARG_D && i < argD.Length; i++) argD[i] = rd[at * AsoK.ARG_D + i];
            }
            for (int i = 0; i < AsoK.ARG_O; i++)
            {
                if (argO != null && i < argO.Length) argO[i] = ro[at * AsoK.ARG_O + i];
                ro[at * AsoK.ARG_O + i] = null;
            }
            ri[at * AsoK.INBOX_STRIDE] = 0;
            bi[AsoK.I_INBOX_HEAD] = (at + 1) % AsoK.INBOX_CAP;
            bi[AsoK.I_INBOX_COUNT] = count - 1;
            return ev;
        }

        // 0 when nothing waits.
        public static int PeekEvent(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            if (bi[AsoK.I_INBOX_COUNT] <= 0) return 0;
            return ((int[])bag[AsoK.BAG_INBOX_I])[bi[AsoK.I_INBOX_HEAD] * AsoK.INBOX_STRIDE];
        }

        public static int PeekArg(object[] bag, int index)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            if (bi[AsoK.I_INBOX_COUNT] <= 0 || index < 0 || index >= AsoK.ARG_I) return 0;
            return ((int[])bag[AsoK.BAG_INBOX_I])[bi[AsoK.I_INBOX_HEAD] * AsoK.INBOX_STRIDE + 1 + index];
        }

        public static double PeekArgD(object[] bag, int index)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            if (bi[AsoK.I_INBOX_COUNT] <= 0 || index < 0 || index >= AsoK.ARG_D) return 0.0;
            return ((double[])bag[AsoK.BAG_INBOX_D])[bi[AsoK.I_INBOX_HEAD] * AsoK.ARG_D + index];
        }

        public static object PeekArgO(object[] bag, int index)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            if (bi[AsoK.I_INBOX_COUNT] <= 0 || index < 0 || index >= AsoK.ARG_O) return null;
            return ((object[])bag[AsoK.BAG_INBOX_O])[bi[AsoK.I_INBOX_HEAD] * AsoK.ARG_O + index];
        }

        // Events that nothing sends a second time may use the INBOX_RESERVE records.
        private static bool Reserved(int ev)
        {
            return ev == AsoK.EV_INIT || ev == AsoK.EV_ENABLE || ev == AsoK.EV_TIMER || ev == AsoK.EV_SLOT_GRANTED
                || (ev >= AsoK.EV_BACKEND_READY && ev <= AsoK.EV_BACKEND_TEXTURE)
                || ev == AsoK.EV_VERDICT || ev == AsoK.EV_POST_SERIALIZE || ev == AsoK.EV_USER;
        }
    }
}
