// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
namespace Asoyon.Core
{
    public static class AsoSchedCore
    {
        public const double INTERVAL = 5.25;
        public const double AGING = 20.0;
        public const int TABLE = 32;
        public const double NONE = -1.0;

        public const int S_D = 0;
        public const int S_I = 1;
        public const int S_USED = 2;
        public const int S_CLIENT = 3;
        public const int S_KEY = 4;
        public const int S_PRIO = 5;
        public const int S_HASH = 6;
        public const int S_RETRY = 7;
        public const int S_SORT = 8;
        public const int S_NOT_BEFORE = 9;
        public const int S_REQUESTED = 10;
        public const int S_FLY_USED = 11;
        public const int S_FLY_CLIENT = 12;
        public const int S_FLY_KEY = 13;
        public const int S_FLY_HASH = 14;
        public const int S_FLY_SINCE = 15;
        public const int S_COUNT = 16;

        public const int SD_NEXT_SLOT_AT = 0;
        public const int SD_NEXT_PUMP_AT = 1;
        public const int SD_DEBOUNCE = 2;
        public const int SD_LOAD_TIMEOUT = 3;
        public const int SD_GRANT_SLOT_AT = 4;
        public const int SD_COUNT = 5;

        public const int SI_PENDING = 0;
        public const int SI_DROPPED = 1;
        public const int SI_DROP_CLIENT = 2;
        public const int SI_DROP_KEY = 3;
        public const int SI_GRANT_CLIENT = 4;
        public const int SI_GRANT_KEY = 5;
        public const int SI_COUNT = 6;

        public static void Init(object[] sched)
        {
            double[] d = new double[SD_COUNT];
            d[SD_NEXT_PUMP_AT] = NONE;
            d[SD_DEBOUNCE] = AsoK.DEF_LOAD_DEBOUNCE;
            d[SD_LOAD_TIMEOUT] = AsoK.DEF_LOAD_TIMEOUT;
            d[SD_GRANT_SLOT_AT] = NONE;
            sched[S_D] = d;
            sched[S_I] = new int[SI_COUNT];
            sched[S_USED] = new int[TABLE];
            sched[S_CLIENT] = new int[TABLE];
            sched[S_KEY] = new int[TABLE];
            sched[S_PRIO] = new int[TABLE];
            sched[S_HASH] = new int[TABLE];
            sched[S_RETRY] = new int[TABLE];
            sched[S_SORT] = new double[TABLE];
            sched[S_NOT_BEFORE] = new double[TABLE];
            sched[S_REQUESTED] = new double[TABLE];
            sched[S_FLY_USED] = new int[TABLE];
            sched[S_FLY_CLIENT] = new int[TABLE];
            sched[S_FLY_KEY] = new int[TABLE];
            sched[S_FLY_HASH] = new int[TABLE];
            sched[S_FLY_SINCE] = new double[TABLE];
        }

        public static void Request(object[] sched, double now, int client, int key, int prio, double sortKey, int urlHash, bool isRetry, double notBefore, bool ensureOnly)
        {
            int[] used = (int[])sched[S_USED];
            int[] prios = (int[])sched[S_PRIO];
            double[] requested = (double[])sched[S_REQUESTED];
            int[] si = (int[])sched[S_I];

            int slot = Find(sched, S_USED, S_CLIENT, S_KEY, client, key);
            if (slot >= 0 && ensureOnly) return;
            if (slot < 0)
            {
                for (int i = 0; i < TABLE && slot < 0; i++)
                {
                    if (used[i] == 0) slot = i;
                }
            }
            if (slot < 0)
            {
                // The incoming request is the newest of its class, so it only displaces a lower class.
                int worst = -1;
                for (int i = 0; i < TABLE; i++)
                {
                    if (worst < 0 || prios[i] > prios[worst] || (prios[i] == prios[worst] && requested[i] > requested[worst])) worst = i;
                }
                si[SI_DROPPED]++;
                if (prios[worst] <= prio)
                {
                    si[SI_DROP_CLIENT] = client;
                    si[SI_DROP_KEY] = key;
                    return;
                }
                si[SI_DROP_CLIENT] = ((int[])sched[S_CLIENT])[worst];
                si[SI_DROP_KEY] = ((int[])sched[S_KEY])[worst];
                used[worst] = 0;
                si[SI_PENDING]--;
                slot = worst;
            }

            if (used[slot] == 0) si[SI_PENDING]++;
            used[slot] = 1;
            ((int[])sched[S_CLIENT])[slot] = client;
            ((int[])sched[S_KEY])[slot] = key;
            prios[slot] = prio;
            ((int[])sched[S_HASH])[slot] = urlHash;
            ((int[])sched[S_RETRY])[slot] = isRetry ? 1 : 0;
            ((double[])sched[S_SORT])[slot] = AsoNum.IsFinite(sortKey) ? sortKey : 0.0;
            ((double[])sched[S_NOT_BEFORE])[slot] = now + (AsoNum.IsFinite(notBefore) && notBefore > 0.0 ? notBefore : 0.0);
            requested[slot] = now;
            Plan(sched);
        }

        public static void Cancel(object[] sched, int client, int key)
        {
            int slot = Find(sched, S_USED, S_CLIENT, S_KEY, client, key);
            if (slot >= 0)
            {
                ((int[])sched[S_USED])[slot] = 0;
                ((int[])sched[S_I])[SI_PENDING]--;
            }
            // The client stopped the cancelled load, so it is not in flight.
            ClearInFlight(sched, client, key);
            Plan(sched);
        }

        public static int Pump(object[] sched, double now)
        {
            double[] d = (double[])sched[S_D];
            int[] si = (int[])sched[S_I];
            if (si[SI_PENDING] <= 0 || now < d[SD_NEXT_SLOT_AT])
            {
                Plan(sched);
                return -1;
            }

            int[] used = (int[])sched[S_USED];
            int[] prios = (int[])sched[S_PRIO];
            double[] sorts = (double[])sched[S_SORT];
            double[] requested = (double[])sched[S_REQUESTED];
            int best = -1;
            int bestClass = 0;
            for (int i = 0; i < TABLE; i++)
            {
                if (used[i] == 0 || now < EligibleAt(sched, i)) continue;
                int aged = prios[i] - AsoNum.ToIntSat((now - requested[i]) / AGING);
                if (best < 0 || aged < bestClass
                    || (aged == bestClass && (sorts[i] < sorts[best] || (sorts[i] == sorts[best] && requested[i] < requested[best]))))
                {
                    best = i;
                    bestClass = aged;
                }
            }
            if (best < 0)
            {
                Plan(sched);
                return -1;
            }

            used[best] = 0;
            si[SI_PENDING]--;
            d[SD_NEXT_SLOT_AT] = now + INTERVAL;
            d[SD_GRANT_SLOT_AT] = d[SD_NEXT_SLOT_AT];
            si[SI_GRANT_CLIENT] = ((int[])sched[S_CLIENT])[best];
            si[SI_GRANT_KEY] = ((int[])sched[S_KEY])[best];
            SetInFlight(sched, now, si[SI_GRANT_CLIENT], si[SI_GRANT_KEY], ((int[])sched[S_HASH])[best]);
            Plan(sched);
            return best;
        }

        public static void ReportResult(object[] sched, double now, int client, int key, int result)
        {
            double[] d = (double[])sched[S_D];
            int[] si = (int[])sched[S_I];
            ClearInFlight(sched, client, key);
            if (result == AsoK.SLOT_RATE_LIMITED)
            {
                if (d[SD_NEXT_SLOT_AT] < now + INTERVAL) d[SD_NEXT_SLOT_AT] = now + INTERVAL;
                d[SD_GRANT_SLOT_AT] = NONE;
            }
            else if (d[SD_GRANT_SLOT_AT] != NONE && client == si[SI_GRANT_CLIENT] && key == si[SI_GRANT_KEY])
            {
                // Only the grantee can give its slot back, and only that slot: a result of an earlier load does not
                // end the grant, and a later reservation or shift of the slot stands.
                if (result == AsoK.SLOT_DECLINED && d[SD_NEXT_SLOT_AT] == d[SD_GRANT_SLOT_AT] && d[SD_NEXT_SLOT_AT] > now) d[SD_NEXT_SLOT_AT] = now;
                d[SD_GRANT_SLOT_AT] = NONE;
            }
            Plan(sched);
        }

        public static void ReportExternalLoad(object[] sched, double now)
        {
            double[] d = (double[])sched[S_D];
            if (d[SD_NEXT_SLOT_AT] < now + INTERVAL) d[SD_NEXT_SLOT_AT] = now + INTERVAL;
            d[SD_GRANT_SLOT_AT] = NONE;
            Plan(sched);
        }

        public static double GetSafeLoadUrlDelay(object[] sched, double now)
        {
            double[] d = (double[])sched[S_D];
            double wait = d[SD_NEXT_SLOT_AT] - now;
            if (wait < 0.0) wait = 0.0;
            d[SD_NEXT_SLOT_AT] = (d[SD_NEXT_SLOT_AT] > now ? d[SD_NEXT_SLOT_AT] : now) + INTERVAL;
            d[SD_GRANT_SLOT_AT] = NONE;
            Plan(sched);
            return wait;
        }

        public static double PeekDelay(object[] sched, double now)
        {
            double wait = ((double[])sched[S_D])[SD_NEXT_SLOT_AT] - now;
            return wait > 0.0 ? wait : 0.0;
        }

        // Pump and Plan must use the same sums, so that a pump that runs exactly on time finds its request eligible.
        private static double EligibleAt(object[] sched, int i)
        {
            double[] d = (double[])sched[S_D];
            double at = ((double[])sched[S_NOT_BEFORE])[i];
            bool isRetry = ((int[])sched[S_RETRY])[i] != 0;
            if (!isRetry && ((int[])sched[S_PRIO])[i] != AsoK.PRIO_USER)
            {
                double debounced = ((double[])sched[S_REQUESTED])[i] + d[SD_DEBOUNCE];
                if (debounced > at) at = debounced;
            }
            if (isRetry)
            {
                int fly = Find(sched, S_FLY_USED, S_FLY_CLIENT, S_FLY_KEY, ((int[])sched[S_CLIENT])[i], ((int[])sched[S_KEY])[i]);
                if (fly >= 0 && ((int[])sched[S_FLY_HASH])[fly] == ((int[])sched[S_HASH])[i])
                {
                    double free = ((double[])sched[S_FLY_SINCE])[fly] + d[SD_LOAD_TIMEOUT];
                    if (free > at) at = free;
                }
            }
            return at;
        }

        private static void Plan(object[] sched)
        {
            double[] d = (double[])sched[S_D];
            int[] used = (int[])sched[S_USED];
            bool any = false;
            double earliest = 0.0;
            for (int i = 0; i < TABLE; i++)
            {
                if (used[i] == 0) continue;
                double at = EligibleAt(sched, i);
                if (!any || at < earliest) earliest = at;
                any = true;
            }
            if (!any)
            {
                d[SD_NEXT_PUMP_AT] = NONE;
                return;
            }
            d[SD_NEXT_PUMP_AT] = earliest > d[SD_NEXT_SLOT_AT] ? earliest : d[SD_NEXT_SLOT_AT];
        }

        private static int Find(object[] sched, int usedColumn, int clientColumn, int keyColumn, int client, int key)
        {
            int[] used = (int[])sched[usedColumn];
            int[] clients = (int[])sched[clientColumn];
            int[] keys = (int[])sched[keyColumn];
            for (int i = 0; i < TABLE; i++)
            {
                if (used[i] != 0 && clients[i] == client && keys[i] == key) return i;
            }
            return -1;
        }

        private static void SetInFlight(object[] sched, double now, int client, int key, int urlHash)
        {
            int[] used = (int[])sched[S_FLY_USED];
            double[] since = (double[])sched[S_FLY_SINCE];
            int slot = Find(sched, S_FLY_USED, S_FLY_CLIENT, S_FLY_KEY, client, key);
            if (slot < 0)
            {
                // A free row, else the oldest load: a load past LOAD_TIMEOUT blocks nothing.
                slot = 0;
                for (int i = 0; i < TABLE; i++)
                {
                    if (used[i] == 0)
                    {
                        slot = i;
                        break;
                    }
                    if (since[i] < since[slot]) slot = i;
                }
            }
            used[slot] = 1;
            ((int[])sched[S_FLY_CLIENT])[slot] = client;
            ((int[])sched[S_FLY_KEY])[slot] = key;
            ((int[])sched[S_FLY_HASH])[slot] = urlHash;
            since[slot] = now;
        }

        private static void ClearInFlight(object[] sched, int client, int key)
        {
            int slot = Find(sched, S_FLY_USED, S_FLY_CLIENT, S_FLY_KEY, client, key);
            if (slot >= 0) ((int[])sched[S_FLY_USED])[slot] = 0;
        }
    }
}
