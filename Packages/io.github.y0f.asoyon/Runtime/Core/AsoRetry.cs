// asoyon by y0f (jonathan)
namespace Asoyon.Core
{
    public static class AsoRetry
    {
        public const int VOD_ATTEMPTS = 4;
        public const int LIVE_ATTEMPTS = 10;
        public const int RATE_LIMITED_FREE = 6;
        public const int STALL_MAX = 2;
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

        // The backoff step n is the attempt the delay follows: a plan that costs an attempt continues at attempt n + 1.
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

            if (failClass == AsoK.FAIL_RATE_LIMITED && rateLimitedRun < RATE_LIMITED_FREE)
            {
                return Retry(failClass, a, 0, liveOrMaybeLive, hasAlt, otherBackendCanPlay);
            }
            if (failClass == AsoK.FAIL_STALL)
            {
                if (stallCount >= STALL_MAX) return Stop(failClass);
                return Retry(failClass, a, 0, liveOrMaybeLive, hasAlt, otherBackendCanPlay);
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
                return Stop(failClass);
            }

            if (a >= max) return Stop(liveOrMaybeLive ? AsoK.FAIL_STREAM_OFFLINE : failClass);
            return Retry(failClass, a + 1, a, liveOrMaybeLive, hasAlt, otherBackendCanPlay);
        }

        public static double Delay(int plan, double random01)
        {
            if ((plan & AsoK.PLAN_RETRY) == 0) return 0.0;
            int n = (plan >> AsoK.PLAN_BACKOFF_SHIFT) & 0xFF;
            if (n < 1) return 0.0;
            double seconds = BACKOFF_BASE;
            for (int i = 1; i < n && seconds < BACKOFF_MAX; i++) seconds *= 2.0;
            if (seconds > BACKOFF_MAX) seconds = BACKOFF_MAX;
            if (!AsoNum.IsFinite(random01) || random01 < 0.0) random01 = 0.0;
            if (random01 > 1.0) random01 = 1.0;
            return seconds * (1.0 + BACKOFF_JITTER * random01);
        }

        public static bool IsPermanent(int failClass)
        {
            return failClass == AsoK.FAIL_BLOCKED || failClass == AsoK.FAIL_INVALID
                || failClass == AsoK.FAIL_INSECURE || failClass == AsoK.FAIL_UNSUPPORTED;
        }

        public static double PlanSeconds(double loadTimeout, double slotInterval)
        {
            return VOD_ATTEMPTS * (loadTimeout + slotInterval)
                + (1.0 + BACKOFF_JITTER) * (BACKOFF_BASE + 2.0 * BACKOFF_BASE + 4.0 * BACKOFF_BASE);
        }

        // I_DEAD_NEXT counts every stop, so a zeroed bag holds no entry; a forgotten entry has the time NO_TIME.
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
            else if (nextAttempt == 2)
            {
                if (otherBackendCanPlay) plan |= AsoK.PLAN_OTHER_BACKEND;
            }
            else if (nextAttempt == 3)
            {
                if (hasAlt) plan |= AsoK.PLAN_USE_ALT;
            }
            return plan;
        }
    }
}
