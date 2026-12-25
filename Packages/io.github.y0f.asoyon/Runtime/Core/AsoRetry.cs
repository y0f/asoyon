// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
namespace Asoyon.Core
{
    public static class AsoRetry
    {
        public const int VOD_ATTEMPTS = 4;
        public const int LIVE_ATTEMPTS = 10;
        // The attempts a file repeats after its plan. Each waits BACKOFF_MAX.
        public const int VOD_SLOW_FIRST = 6;
        public const int VOD_SLOW_LAST = 8;
        public const int RATE_LIMITED_FREE = 6;
        public const int STALL_MAX = 2;
        public const int STALL_STEP_MAX = 5;
        public const int DEAD_CAP = 8;
        public const double DEAD_SECONDS = 600.0;
        public const double BACKOFF_BASE = 5.25;
        public const double BACKOFF_MAX = 60.0;
        public const double BACKOFF_JITTER = 0.25;

        public static int Classify(int videoError)
        {
            if (videoError == 1) return AsoK.FAIL_INVALID;
            if (videoError == 2) return AsoK.FAIL_BLOCKED;
            if (videoError == 3) return AsoK.FAIL_PLAYER;
            if (videoError == 4) return AsoK.FAIL_RATE_LIMITED;
            return AsoK.FAIL_UNKNOWN;
        }

        // Backoff step n is the wait after attempt n; a plan that costs an attempt continues at attempt n + 1.
        public static int Next(int failClass, int attempt, int stallCount, int rateLimitedRun, bool liveOrMaybeLive, bool hasAlt, bool otherBackendCanPlay)
        {
            int a = attempt < 1 ? 1 : attempt;
            int max = liveOrMaybeLive ? LIVE_ATTEMPTS : VOD_ATTEMPTS;

            if (failClass == AsoK.FAIL_INSECURE || failClass == AsoK.FAIL_UNSUPPORTED || failClass == AsoK.FAIL_KNOWN_DEAD
                || failClass == AsoK.FAIL_STREAM_OFFLINE)
            {
                return Stop(failClass);
            }
            if (failClass < AsoK.FAIL_RATE_LIMITED || failClass > AsoK.FAIL_STREAM_END) failClass = AsoK.FAIL_UNKNOWN;

            if (failClass == AsoK.FAIL_RATE_LIMITED && rateLimitedRun < RATE_LIMITED_FREE && (liveOrMaybeLive || a <= VOD_ATTEMPTS))
            {
                return Retry(failClass, a, 0, liveOrMaybeLive, hasAlt, otherBackendCanPlay);
            }
            if (failClass == AsoK.FAIL_STALL)
            {
                int plan = Retry(failClass, a, 0, liveOrMaybeLive, hasAlt, otherBackendCanPlay);
                if (stallCount < STALL_MAX) return plan;
                // The media itself plays, so the plan has no end and the load stays the same: only the waits grow.
                int step = stallCount - STALL_MAX + 1;
                if (step > STALL_STEP_MAX) step = STALL_STEP_MAX;
                return GivenUp(plan | (step << AsoK.PLAN_BACKOFF_SHIFT), stallCount == STALL_MAX);
            }
            if (failClass == AsoK.FAIL_BLOCKED)
            {
                int altAttempt = liveOrMaybeLive ? 2 : 3;
                if (!hasAlt || a >= altAttempt) return Stop(failClass);
                return Retry(failClass, altAttempt, altAttempt - 1, liveOrMaybeLive, hasAlt, false);
            }
            if (failClass == AsoK.FAIL_INVALID && !liveOrMaybeLive)
            {
                if (a == 1 && otherBackendCanPlay) return Retry(failClass, 2, 1, false, hasAlt, true);
                if (a <= 2 && hasAlt) return Retry(failClass, 3, 2, false, true, otherBackendCanPlay);
                return KeepTrying(failClass, a, hasAlt, otherBackendCanPlay);
            }

            if (a < max) return Retry(failClass, a + 1, a, liveOrMaybeLive, hasAlt, otherBackendCanPlay);
            if (!liveOrMaybeLive) return KeepTrying(failClass, a, hasAlt, otherBackendCanPlay);
            // A stream can come back at any time. The attempt alternates past the limit, so the alternate keeps its turn.
            int next = a == max + 1 ? max + 2 : max + 1;
            return GivenUp(Retry(AsoK.FAIL_STREAM_OFFLINE, next, next - 1, true, hasAlt, false), a == max);
        }

        // The fault can be this viewer's alone and pass while the others still watch. The other backend and the alternate keep their turns.
        private static int KeepTrying(int failClass, int attempt, bool hasAlt, bool otherBackendCanPlay)
        {
            int next = attempt >= VOD_SLOW_FIRST && attempt < VOD_SLOW_LAST ? attempt + 1 : VOD_SLOW_FIRST;
            return GivenUp(Retry(failClass, next, next - 1, false, hasAlt, otherBackendCanPlay), attempt <= VOD_ATTEMPTS);
        }

        // The client goes on by itself, but the instance need not wait for it.
        private static int GivenUp(int plan, bool first)
        {
            return plan | AsoK.PLAN_REPORT_FAILED | (first ? AsoK.PLAN_RAISE_ERROR : 0);
        }

        public static double Delay(int plan, double random01)
        {
            if ((plan & AsoK.PLAN_RETRY) == 0) return 0.0;
            int n = (plan >> AsoK.PLAN_BACKOFF_SHIFT) & 0xFF;
            if (n < 1) return 0.0;
            if (!AsoNum.IsFinite(random01) || random01 < 0.0) random01 = 0.0;
            if (random01 > 1.0) random01 = 1.0;
            return Backoff(n) * (1.0 + BACKOFF_JITTER * random01);
        }

        public static bool IsPermanent(int failClass)
        {
            return failClass == AsoK.FAIL_BLOCKED || failClass == AsoK.FAIL_INVALID
                || failClass == AsoK.FAIL_INSECURE || failClass == AsoK.FAIL_UNSUPPORTED;
        }

        public static double PlanSeconds(double loadTimeout, double slotInterval)
        {
            return PlanSeconds(VOD_ATTEMPTS, loadTimeout, slotInterval);
        }

        public static double LivePlanSeconds(double loadTimeout, double slotInterval)
        {
            return PlanSeconds(LIVE_ATTEMPTS, loadTimeout, slotInterval);
        }

        private static double PlanSeconds(int attempts, double loadTimeout, double slotInterval)
        {
            double waits = 0.0;
            for (int n = 1; n < attempts; n++) waits += Backoff(n);
            return attempts * (loadTimeout + slotInterval) + (1.0 + BACKOFF_JITTER) * waits;
        }

        private static double Backoff(int step)
        {
            double seconds = BACKOFF_BASE;
            for (int i = 1; i < step && seconds < BACKOFF_MAX; i++) seconds *= 2.0;
            return seconds > BACKOFF_MAX ? BACKOFF_MAX : seconds;
        }

        // I_DEAD_NEXT returns to DEAD_CAP and never to 0, so 0 means empty. A forgotten entry has the time NO_TIME.
        public static void RememberDead(object[] bag, int urlHash)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            double[] bagD = (double[])bag[AsoK.BAG_D];
            int[] hashes = (int[])bag[AsoK.BAG_DEAD_I];
            double[] times = (double[])bag[AsoK.BAG_DEAD_D];
            int used = Used(bagI[AsoK.I_DEAD_NEXT]);
            int slot = -1;
            for (int i = 0; i < used; i++)
            {
                if (hashes[i] == urlHash) slot = i;
            }
            if (slot < 0)
            {
                slot = bagI[AsoK.I_DEAD_NEXT] % DEAD_CAP;
                bagI[AsoK.I_DEAD_NEXT] = bagI[AsoK.I_DEAD_NEXT] < 2 * DEAD_CAP - 1 ? bagI[AsoK.I_DEAD_NEXT] + 1 : DEAD_CAP;
            }
            hashes[slot] = urlHash;
            times[slot] = bagD[AsoK.D_NOW_LOCAL];
        }

        public static bool IsKnownDead(object[] bag, int urlHash)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            double now = ((double[])bag[AsoK.BAG_D])[AsoK.D_NOW_LOCAL];
            int[] hashes = (int[])bag[AsoK.BAG_DEAD_I];
            double[] times = (double[])bag[AsoK.BAG_DEAD_D];
            int used = Used(bagI[AsoK.I_DEAD_NEXT]);
            for (int i = 0; i < used; i++)
            {
                if (hashes[i] == urlHash && times[i] != AsoK.NO_TIME && now - times[i] < DEAD_SECONDS) return true;
            }
            return false;
        }

        public static void ForgetDead(object[] bag, int urlHash)
        {
            int[] hashes = (int[])bag[AsoK.BAG_DEAD_I];
            double[] times = (double[])bag[AsoK.BAG_DEAD_D];
            int used = Used(((int[])bag[AsoK.BAG_I])[AsoK.I_DEAD_NEXT]);
            for (int i = 0; i < used; i++)
            {
                if (hashes[i] == urlHash) times[i] = AsoK.NO_TIME;
            }
        }

        public static void ForgetAllDead(object[] bag)
        {
            ((int[])bag[AsoK.BAG_I])[AsoK.I_DEAD_NEXT] = 0;
        }

        private static int Used(int next)
        {
            if (next < 0) return 0;
            return next < DEAD_CAP ? next : DEAD_CAP;
        }

        private static int Stop(int finalClass)
        {
            return finalClass << AsoK.PLAN_CLASS_SHIFT;
        }

        private static int Retry(int failClass, int nextAttempt, int backoffStep, bool live, bool hasAlt, bool otherBackendCanPlay)
        {
            int plan = AsoK.PLAN_RETRY | (failClass << AsoK.PLAN_CLASS_SHIFT) | (backoffStep << AsoK.PLAN_BACKOFF_SHIFT);
            if (backoffStep > 0) plan |= AsoK.PLAN_COSTS_ATTEMPT;
            if (live)
            {
                if (hasAlt && nextAttempt % 2 == 0) plan |= AsoK.PLAN_USE_ALT;
            }
            else if (nextAttempt % VOD_ATTEMPTS == 2)
            {
                if (otherBackendCanPlay) plan |= AsoK.PLAN_OTHER_BACKEND;
            }
            else if (nextAttempt % VOD_ATTEMPTS == 3)
            {
                if (hasAlt) plan |= AsoK.PLAN_USE_ALT;
            }
            return plan;
        }
    }
}
