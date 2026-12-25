using Asoyon.Core;
using NUnit.Framework;

namespace Asoyon.Tests
{
    public class AsoRetryTests
    {
        private const int R = AsoK.PLAN_RETRY;
        private const int OTHER = AsoK.PLAN_OTHER_BACKEND;
        private const int ALT = AsoK.PLAN_USE_ALT;
        private const int COST = AsoK.PLAN_COSTS_ATTEMPT;
        private const int FAILED = AsoK.PLAN_REPORT_FAILED;
        private const int ERROR = AsoK.PLAN_RAISE_ERROR;

        private static int Plan(int flags, int failClass, int step)
        {
            return flags | (failClass << AsoK.PLAN_CLASS_SHIFT) | (step << AsoK.PLAN_BACKOFF_SHIFT);
        }

        private static int Stop(int failClass)
        {
            return Plan(0, failClass, 0);
        }

        private static object[] DeadBag(double now)
        {
            object[] bag = new object[AsoK.BAG_COUNT];
            bag[AsoK.BAG_I] = new int[512];
            bag[AsoK.BAG_D] = new double[160];
            bag[AsoK.BAG_DEAD_I] = new int[AsoRetry.DEAD_CAP];
            bag[AsoK.BAG_DEAD_D] = new double[AsoRetry.DEAD_CAP];
            At(bag, now);
            return bag;
        }

        private static void At(object[] bag, double now)
        {
            ((double[])bag[AsoK.BAG_D])[AsoK.D_NOW_LOCAL] = now;
        }

        // SDK order of VideoError: Unknown, InvalidURL, AccessDenied, PlayerError, RateLimited.
        [TestCase(0, AsoK.FAIL_UNKNOWN)]
        [TestCase(1, AsoK.FAIL_INVALID)]
        [TestCase(2, AsoK.FAIL_BLOCKED)]
        [TestCase(3, AsoK.FAIL_PLAYER)]
        [TestCase(4, AsoK.FAIL_RATE_LIMITED)]
        [TestCase(5, AsoK.FAIL_UNKNOWN)]
        [TestCase(-1, AsoK.FAIL_UNKNOWN)]
        [TestCase(int.MaxValue, AsoK.FAIL_UNKNOWN)]
        [TestCase(int.MinValue, AsoK.FAIL_UNKNOWN)]
        public void Classify_A25_UsesTheFiveVideoErrorValues(int videoError, int expected)
        {
            Assert.AreEqual(expected, AsoRetry.Classify(videoError));
        }

        [TestCase(AsoK.FAIL_PLAYER)]
        [TestCase(AsoK.FAIL_UNKNOWN)]
        [TestCase(AsoK.FAIL_TIMEOUT)]
        [TestCase(AsoK.FAIL_STREAM_END)]
        public void Next_TransientOnDemandPlan_WalksFourAttempts(int failClass)
        {
            Assert.AreEqual(Plan(R | COST | OTHER, failClass, 1), AsoRetry.Next(failClass, 1, 0, 0, false, true, true));
            Assert.AreEqual(Plan(R | COST | ALT, failClass, 2), AsoRetry.Next(failClass, 2, 0, 0, false, true, true));
            Assert.AreEqual(Plan(R | COST, failClass, 3), AsoRetry.Next(failClass, 3, 0, 0, false, true, true));
        }

        [TestCase(AsoK.FAIL_PLAYER)]
        [TestCase(AsoK.FAIL_UNKNOWN)]
        [TestCase(AsoK.FAIL_TIMEOUT)]
        [TestCase(AsoK.FAIL_RATE_LIMITED)]
        [TestCase(AsoK.FAIL_INVALID)]
        public void Next_OnDemandPlan_AfterItsAttemptsItKeepsTryingEveryMinute(int failClass)
        {
            const int KEEP = R | COST | FAILED;
            Assert.AreEqual(Plan(KEEP | ERROR | OTHER, failClass, 5), AsoRetry.Next(failClass, 4, 0, 6, false, true, true));
            Assert.AreEqual(Plan(KEEP | ALT, failClass, 6), AsoRetry.Next(failClass, 6, 0, 0, false, true, true));
            Assert.AreEqual(Plan(KEEP, failClass, 7), AsoRetry.Next(failClass, 7, 0, 0, false, true, true));
            Assert.AreEqual(Plan(KEEP | OTHER, failClass, 5), AsoRetry.Next(failClass, 8, 0, 0, false, true, true));
            Assert.AreEqual(Plan(KEEP | OTHER, failClass, 5), AsoRetry.Next(failClass, int.MaxValue, 0, 0, false, true, true));
            for (int attempt = AsoRetry.VOD_SLOW_FIRST; attempt <= AsoRetry.VOD_SLOW_LAST; attempt++)
            {
                int plan = AsoRetry.Next(failClass, attempt, 0, 0, false, false, false);
                Assert.AreEqual(AsoRetry.BACKOFF_MAX, AsoRetry.Delay(plan, 0.0), "attempt " + attempt);
                Assert.AreEqual(0, plan & (OTHER | ALT), "attempt " + attempt);
            }
        }

        [Test]
        public void Next_TransientOnDemandPlan_WithoutOtherBackendOrAlternate_RepeatsTheSameLoad()
        {
            Assert.AreEqual(Plan(R | COST, AsoK.FAIL_PLAYER, 1), AsoRetry.Next(AsoK.FAIL_PLAYER, 1, 0, 0, false, false, false));
            Assert.AreEqual(Plan(R | COST, AsoK.FAIL_PLAYER, 2), AsoRetry.Next(AsoK.FAIL_PLAYER, 2, 0, 0, false, false, false));
            Assert.AreEqual(Plan(R | COST, AsoK.FAIL_PLAYER, 3), AsoRetry.Next(AsoK.FAIL_PLAYER, 3, 0, 0, false, false, false));
            Assert.AreEqual(Plan(R | COST, AsoK.FAIL_PLAYER, 1), AsoRetry.Next(AsoK.FAIL_PLAYER, 1, 0, 0, false, true, false));
            Assert.AreEqual(Plan(R | COST | ALT, AsoK.FAIL_PLAYER, 2), AsoRetry.Next(AsoK.FAIL_PLAYER, 2, 0, 0, false, true, false));
            Assert.AreEqual(Plan(R | COST | OTHER, AsoK.FAIL_PLAYER, 1), AsoRetry.Next(AsoK.FAIL_PLAYER, 1, 0, 0, false, false, true));
            Assert.AreEqual(Plan(R | COST, AsoK.FAIL_PLAYER, 2), AsoRetry.Next(AsoK.FAIL_PLAYER, 2, 0, 0, false, false, true));
        }

        [TestCase(0)]
        [TestCase(-3)]
        [TestCase(int.MinValue)]
        public void Next_AttemptBelowOne_CountsAsTheFirstLoad(int attempt)
        {
            Assert.AreEqual(AsoRetry.Next(AsoK.FAIL_PLAYER, 1, 0, 0, false, true, true), AsoRetry.Next(AsoK.FAIL_PLAYER, attempt, 0, 0, false, true, true));
        }

        [Test]
        public void Next_LivePlan_A10_AfterTenAttemptsItKeepsCheckingEveryMinute()
        {
            for (int attempt = 1; attempt < AsoRetry.LIVE_ATTEMPTS; attempt++)
            {
                int flags = R | COST | ((attempt + 1) % 2 == 0 ? ALT : 0);
                Assert.AreEqual(Plan(flags, AsoK.FAIL_STREAM_END, attempt), AsoRetry.Next(AsoK.FAIL_STREAM_END, attempt, 0, 0, true, true, true), "attempt " + attempt);
                Assert.AreEqual(Plan(R | COST, AsoK.FAIL_PLAYER, attempt), AsoRetry.Next(AsoK.FAIL_PLAYER, attempt, 0, 0, true, false, true), "no alternate, attempt " + attempt);
            }
            Assert.AreEqual(Plan(R | COST | FAILED | ERROR, AsoK.FAIL_STREAM_OFFLINE, 10), AsoRetry.Next(AsoK.FAIL_STREAM_END, 10, 0, 0, true, true, true));
            Assert.AreEqual(Plan(R | COST | FAILED | ALT, AsoK.FAIL_STREAM_OFFLINE, 11), AsoRetry.Next(AsoK.FAIL_TIMEOUT, 11, 0, 0, true, true, false));
            Assert.AreEqual(Plan(R | COST | FAILED, AsoK.FAIL_STREAM_OFFLINE, 10), AsoRetry.Next(AsoK.FAIL_TIMEOUT, 12, 0, 0, true, true, false));
            Assert.AreEqual(AsoRetry.BACKOFF_MAX, AsoRetry.Delay(AsoRetry.Next(AsoK.FAIL_TIMEOUT, 12, 0, 0, true, true, false), 0.0));
        }

        [Test]
        public void Next_LivePlan_NeverSwitchesBackend()
        {
            for (int attempt = 1; attempt <= 12; attempt++)
            {
                for (int failClass = AsoK.FAIL_RATE_LIMITED; failClass <= AsoK.FAIL_STREAM_END; failClass++)
                {
                    Assert.AreEqual(0, AsoRetry.Next(failClass, attempt, 0, 9, true, true, true) & OTHER, failClass + " at " + attempt);
                }
            }
        }

        [Test]
        public void Next_LivePlan_InvalidJoinsTheLivePlan()
        {
            Assert.AreEqual(Plan(R | COST | ALT, AsoK.FAIL_INVALID, 1), AsoRetry.Next(AsoK.FAIL_INVALID, 1, 0, 0, true, true, true));
            Assert.AreEqual(Plan(R | COST, AsoK.FAIL_INVALID, 4), AsoRetry.Next(AsoK.FAIL_INVALID, 4, 0, 0, true, true, true));
            Assert.AreEqual(Plan(R | COST | FAILED | ERROR, AsoK.FAIL_STREAM_OFFLINE, 10), AsoRetry.Next(AsoK.FAIL_INVALID, 10, 0, 0, true, true, true));
        }

        [Test]
        public void Next_RateLimited_CostsNoAttemptForTheFirstSixInARow()
        {
            for (int run = 0; run < AsoRetry.RATE_LIMITED_FREE; run++)
            {
                Assert.AreEqual(Plan(R, AsoK.FAIL_RATE_LIMITED, 0), AsoRetry.Next(AsoK.FAIL_RATE_LIMITED, 1, 0, run, false, true, true), "run " + run);
                Assert.AreEqual(Plan(R, AsoK.FAIL_RATE_LIMITED, 0), AsoRetry.Next(AsoK.FAIL_RATE_LIMITED, 4, 0, run, false, false, false), "last attempt, run " + run);
            }
            Assert.AreEqual(Plan(R | COST | OTHER, AsoK.FAIL_RATE_LIMITED, 1), AsoRetry.Next(AsoK.FAIL_RATE_LIMITED, 1, 0, 6, false, true, true));
            Assert.AreEqual(Plan(R | COST, AsoK.FAIL_RATE_LIMITED, 3), AsoRetry.Next(AsoK.FAIL_RATE_LIMITED, 3, 0, 7, false, true, true));
            Assert.AreEqual(Plan(R | COST | FAILED | ERROR | OTHER, AsoK.FAIL_RATE_LIMITED, 5), AsoRetry.Next(AsoK.FAIL_RATE_LIMITED, 4, 0, 6, false, true, true));
            Assert.AreEqual(Plan(R | COST | FAILED | ERROR, AsoK.FAIL_STREAM_OFFLINE, 10), AsoRetry.Next(AsoK.FAIL_RATE_LIMITED, 10, 0, 6, true, true, true));
        }

        [Test]
        public void Next_RateLimitedFreeRetry_RepeatsTheConfigurationOfItsAttempt()
        {
            Assert.AreEqual(Plan(R | OTHER, AsoK.FAIL_RATE_LIMITED, 0), AsoRetry.Next(AsoK.FAIL_RATE_LIMITED, 2, 0, 0, false, true, true));
            Assert.AreEqual(Plan(R | ALT, AsoK.FAIL_RATE_LIMITED, 0), AsoRetry.Next(AsoK.FAIL_RATE_LIMITED, 3, 0, 5, false, true, true));
            Assert.AreEqual(Plan(R | ALT, AsoK.FAIL_RATE_LIMITED, 0), AsoRetry.Next(AsoK.FAIL_RATE_LIMITED, 6, 0, 0, true, true, true));
            Assert.AreEqual(Plan(R, AsoK.FAIL_RATE_LIMITED, 0), AsoRetry.Next(AsoK.FAIL_RATE_LIMITED, 7, 0, 0, true, true, true));
        }

        [Test]
        public void Next_Stall_AfterTwoInARowOnlyTheWaitsGrow()
        {
            Assert.AreEqual(Plan(R, AsoK.FAIL_STALL, 0), AsoRetry.Next(AsoK.FAIL_STALL, 1, 0, 0, false, false, false));
            Assert.AreEqual(Plan(R, AsoK.FAIL_STALL, 0), AsoRetry.Next(AsoK.FAIL_STALL, 4, 1, 0, false, false, false));
            Assert.AreEqual(Plan(R | FAILED | ERROR, AsoK.FAIL_STALL, 1), AsoRetry.Next(AsoK.FAIL_STALL, 1, 2, 0, false, true, true));
            Assert.AreEqual(Plan(R | FAILED, AsoK.FAIL_STALL, 2), AsoRetry.Next(AsoK.FAIL_STALL, 1, 3, 0, true, true, true));
            Assert.AreEqual(Plan(R | FAILED, AsoK.FAIL_STALL, 5), AsoRetry.Next(AsoK.FAIL_STALL, 1, 1000, 0, false, false, false));
            Assert.AreEqual(AsoRetry.BACKOFF_MAX, AsoRetry.Delay(AsoRetry.Next(AsoK.FAIL_STALL, 1, 1000, 0, false, false, false), 0.0));
            Assert.AreEqual(Plan(R, AsoK.FAIL_STALL, 0), AsoRetry.Next(AsoK.FAIL_STALL, 10, 1, 0, true, false, false));
        }

        [Test]
        public void Next_Blocked_TriesAnUntriedAlternateOnceAndNeverSwitchesBackend()
        {
            Assert.AreEqual(Stop(AsoK.FAIL_BLOCKED), AsoRetry.Next(AsoK.FAIL_BLOCKED, 1, 0, 0, false, false, true));
            Assert.AreEqual(Plan(R | COST | ALT, AsoK.FAIL_BLOCKED, 2), AsoRetry.Next(AsoK.FAIL_BLOCKED, 1, 0, 0, false, true, true));
            Assert.AreEqual(Plan(R | COST | ALT, AsoK.FAIL_BLOCKED, 2), AsoRetry.Next(AsoK.FAIL_BLOCKED, 2, 0, 0, false, true, true));
            Assert.AreEqual(Stop(AsoK.FAIL_BLOCKED), AsoRetry.Next(AsoK.FAIL_BLOCKED, 3, 0, 0, false, true, true));
            Assert.AreEqual(Stop(AsoK.FAIL_BLOCKED), AsoRetry.Next(AsoK.FAIL_BLOCKED, 4, 0, 0, false, true, true));
            Assert.AreEqual(Plan(R | COST | ALT, AsoK.FAIL_BLOCKED, 1), AsoRetry.Next(AsoK.FAIL_BLOCKED, 1, 0, 0, true, true, true));
            Assert.AreEqual(Stop(AsoK.FAIL_BLOCKED), AsoRetry.Next(AsoK.FAIL_BLOCKED, 2, 0, 0, true, true, true));
            Assert.AreEqual(Stop(AsoK.FAIL_BLOCKED), AsoRetry.Next(AsoK.FAIL_BLOCKED, 1, 0, 0, true, false, true));
        }

        [Test]
        public void Next_Invalid_OneAttemptOnTheOtherBackendOneWithTheAlternateThenEveryMinute()
        {
            Assert.AreEqual(Plan(R | COST | OTHER, AsoK.FAIL_INVALID, 1), AsoRetry.Next(AsoK.FAIL_INVALID, 1, 0, 0, false, true, true));
            Assert.AreEqual(Plan(R | COST | ALT, AsoK.FAIL_INVALID, 2), AsoRetry.Next(AsoK.FAIL_INVALID, 2, 0, 0, false, true, true));
            Assert.AreEqual(Plan(R | COST | FAILED | ERROR | OTHER, AsoK.FAIL_INVALID, 5), AsoRetry.Next(AsoK.FAIL_INVALID, 3, 0, 0, false, true, true));
            Assert.AreEqual(Plan(R | COST | ALT, AsoK.FAIL_INVALID, 2), AsoRetry.Next(AsoK.FAIL_INVALID, 1, 0, 0, false, true, false));
            Assert.AreEqual(Plan(R | COST | FAILED | ERROR | OTHER, AsoK.FAIL_INVALID, 5), AsoRetry.Next(AsoK.FAIL_INVALID, 2, 0, 0, false, false, true));
            Assert.AreEqual(Plan(R | COST | FAILED | ERROR, AsoK.FAIL_INVALID, 5), AsoRetry.Next(AsoK.FAIL_INVALID, 1, 0, 0, false, false, false));
        }

        [TestCase(AsoK.FAIL_INSECURE)]
        [TestCase(AsoK.FAIL_UNSUPPORTED)]
        [TestCase(AsoK.FAIL_KNOWN_DEAD)]
        [TestCase(AsoK.FAIL_STREAM_OFFLINE)]
        public void Next_ClassesThatIssueNoLoad_Stop(int failClass)
        {
            Assert.AreEqual(Stop(failClass), AsoRetry.Next(failClass, 1, 0, 0, false, true, true));
            Assert.AreEqual(Stop(failClass), AsoRetry.Next(failClass, 1, 0, 0, true, true, true));
        }

        [TestCase(AsoK.FAIL_NONE)]
        [TestCase(-1)]
        [TestCase(13)]
        [TestCase(int.MaxValue)]
        public void Next_UnknownClass_IsTransientUnknown(int failClass)
        {
            Assert.AreEqual(Plan(R | COST | OTHER, AsoK.FAIL_UNKNOWN, 1), AsoRetry.Next(failClass, 1, 0, 0, false, true, true));
            Assert.AreEqual(Plan(R | COST | FAILED | ERROR | OTHER, AsoK.FAIL_UNKNOWN, 5), AsoRetry.Next(failClass, 4, 0, 0, false, true, true));
        }

        [Test]
        public void Next_I6_AttemptsNeverExceedThePlan()
        {
            bool[] flag = { false, true };
            foreach (bool live in flag)
            foreach (bool hasAlt in flag)
            foreach (bool other in flag)
            {
                for (int failClass = AsoK.FAIL_RATE_LIMITED; failClass <= AsoK.FAIL_STREAM_END; failClass++)
                {
                    int attempt = 1;
                    int loads = 1;
                    int max = live ? AsoRetry.LIVE_ATTEMPTS : AsoRetry.VOD_ATTEMPTS;
                    int free = 0;
                    int stalls = 0;
                    int run = 0;
                    while (true)
                    {
                        int plan = AsoRetry.Next(failClass, attempt, stalls, run, live, hasAlt, other);
                        int planClass = (plan >> AsoK.PLAN_CLASS_SHIFT) & 0xF;
                        if ((plan & R) == 0 || (plan & FAILED) != 0)
                        {
                            Assert.AreNotEqual(AsoK.FAIL_NONE, planClass);
                            break;
                        }
                        Assert.AreEqual(failClass, planClass);
                        if ((plan & COST) != 0)
                        {
                            int next = (plan >> AsoK.PLAN_BACKOFF_SHIFT) + 1;
                            Assert.Greater(next, attempt);
                            attempt = next;
                        }
                        else
                        {
                            free++;
                        }
                        if (failClass == AsoK.FAIL_STALL) stalls++;
                        if (failClass == AsoK.FAIL_RATE_LIMITED) run++;
                        loads++;
                        Assert.LessOrEqual(attempt, max);
                        Assert.LessOrEqual(free, AsoRetry.RATE_LIMITED_FREE);
                        Assert.Less(loads, 32);
                    }
                }
            }
        }

        [TestCase(1, 5.25)]
        [TestCase(2, 10.5)]
        [TestCase(3, 21.0)]
        [TestCase(4, 42.0)]
        [TestCase(5, 60.0)]
        [TestCase(9, 60.0)]
        [TestCase(200, 60.0)]
        public void Delay_BackoffDoublesUpToSixtySecondsWithJitter(int step, double seconds)
        {
            int plan = Plan(R | COST, AsoK.FAIL_PLAYER, step);
            Assert.AreEqual(seconds, AsoRetry.Delay(plan, 0.0), 1e-9);
            Assert.AreEqual(seconds * 1.125, AsoRetry.Delay(plan, 0.5), 1e-9);
            Assert.AreEqual(seconds * 1.25, AsoRetry.Delay(plan, 1.0), 1e-9);
        }

        [Test]
        public void Delay_NoBackoffStepOrNoRetry_IsZero()
        {
            Assert.AreEqual(0.0, AsoRetry.Delay(Plan(R, AsoK.FAIL_RATE_LIMITED, 0), 0.9));
            Assert.AreEqual(0.0, AsoRetry.Delay(Stop(AsoK.FAIL_PLAYER), 0.9));
            Assert.AreEqual(0.0, AsoRetry.Delay(Plan(0, AsoK.FAIL_PLAYER, 3), 0.9));
            Assert.AreEqual(0.0, AsoRetry.Delay(0, 0.0));
        }

        [TestCase(double.NaN, 5.25)]
        [TestCase(double.NegativeInfinity, 5.25)]
        [TestCase(-0.5, 5.25)]
        [TestCase(double.PositiveInfinity, 5.25)]
        [TestCase(7.0, 6.5625)]
        public void Delay_RandomOutsideTheUnitRange_IsClamped(double random01, double expected)
        {
            Assert.AreEqual(expected, AsoRetry.Delay(Plan(R | COST, AsoK.FAIL_PLAYER, 1), random01), 1e-9);
        }

        [Test]
        public void Delay_LivePlan_TakesAboutSevenMinutes()
        {
            double shortest = 0.0;
            double longest = 0.0;
            for (int attempt = 1; attempt < AsoRetry.LIVE_ATTEMPTS; attempt++)
            {
                int plan = AsoRetry.Next(AsoK.FAIL_STREAM_END, attempt, 0, 0, true, false, false);
                shortest += AsoRetry.Delay(plan, 0.0);
                longest += AsoRetry.Delay(plan, 1.0);
            }
            Assert.AreEqual(378.75, shortest, 1e-9);
            Assert.AreEqual(473.4375, longest, 1e-9);
        }

        [TestCase(AsoK.FAIL_NONE, false)]
        [TestCase(AsoK.FAIL_RATE_LIMITED, false)]
        [TestCase(AsoK.FAIL_BLOCKED, true)]
        [TestCase(AsoK.FAIL_INVALID, true)]
        [TestCase(AsoK.FAIL_PLAYER, false)]
        [TestCase(AsoK.FAIL_UNKNOWN, false)]
        [TestCase(AsoK.FAIL_TIMEOUT, false)]
        [TestCase(AsoK.FAIL_STALL, false)]
        [TestCase(AsoK.FAIL_INSECURE, true)]
        [TestCase(AsoK.FAIL_UNSUPPORTED, true)]
        [TestCase(AsoK.FAIL_KNOWN_DEAD, false)]
        [TestCase(AsoK.FAIL_STREAM_OFFLINE, false)]
        [TestCase(AsoK.FAIL_STREAM_END, false)]
        [TestCase(99, false)]
        public void IsPermanent_ByClass(int failClass, bool expected)
        {
            Assert.AreEqual(expected, AsoRetry.IsPermanent(failClass));
        }

        [Test]
        public void PlanSeconds_V01_D24_Is187SecondsAtTheDefaults()
        {
            Assert.AreEqual(186.9375, AsoRetry.PlanSeconds(AsoK.DEF_LOAD_TIMEOUT, AsoSchedCore.INTERVAL), 1e-9);
            Assert.Less(AsoRetry.PlanSeconds(AsoK.DEF_LOAD_TIMEOUT, AsoSchedCore.INTERVAL), AsoK.DEF_FAIL_SKIP_CAP);
            Assert.AreEqual(4 * 65.25 + 45.9375, AsoRetry.PlanSeconds(60.0, 5.25), 1e-9);
            Assert.AreEqual(45.9375, AsoRetry.PlanSeconds(0.0, 0.0), 1e-9);
        }

        [Test]
        public void LivePlanSeconds_CoversTheLongestLivePlan()
        {
            double total = 0.0;
            for (int attempt = 1; attempt <= AsoRetry.LIVE_ATTEMPTS; attempt++)
            {
                total += AsoK.DEF_LOAD_TIMEOUT + AsoSchedCore.INTERVAL;
                if (attempt < AsoRetry.LIVE_ATTEMPTS) total += AsoRetry.Delay(AsoRetry.Next(AsoK.FAIL_TIMEOUT, attempt, 0, 0, true, true, true), 1.0);
            }
            Assert.AreEqual(total, AsoRetry.LivePlanSeconds(AsoK.DEF_LOAD_TIMEOUT, AsoSchedCore.INTERVAL), 1e-9);
        }

        [Test]
        public void PlanSeconds_V01_CoversTheLongestOnDemandPlan()
        {
            double total = 0.0;
            for (int attempt = 1; attempt <= AsoRetry.VOD_ATTEMPTS; attempt++)
            {
                total += AsoK.DEF_LOAD_TIMEOUT + AsoSchedCore.INTERVAL;
                if (attempt < AsoRetry.VOD_ATTEMPTS) total += AsoRetry.Delay(AsoRetry.Next(AsoK.FAIL_TIMEOUT, attempt, 0, 0, false, true, true), 1.0);
            }
            Assert.AreEqual(total, AsoRetry.PlanSeconds(AsoK.DEF_LOAD_TIMEOUT, AsoSchedCore.INTERVAL), 1e-9);
        }

        [Test]
        public void KnownDead_EmptyCacheOfAZeroedBag_KnowsNothing()
        {
            object[] bag = DeadBag(0.0);
            Assert.IsFalse(AsoRetry.IsKnownDead(bag, 0));
            Assert.IsFalse(AsoRetry.IsKnownDead(bag, 42));
        }

        [Test]
        public void KnownDead_RememberedHash_IsDeadForTenMinutes()
        {
            object[] bag = DeadBag(100.0);
            AsoRetry.RememberDead(bag, 42);
            Assert.IsTrue(AsoRetry.IsKnownDead(bag, 42));
            Assert.IsFalse(AsoRetry.IsKnownDead(bag, 43));
            At(bag, 699.9);
            Assert.IsTrue(AsoRetry.IsKnownDead(bag, 42));
            At(bag, 700.0);
            Assert.IsFalse(AsoRetry.IsKnownDead(bag, 42));
        }

        [Test]
        public void KnownDead_HashZero_IsAnOrdinaryHash()
        {
            object[] bag = DeadBag(5.0);
            AsoRetry.RememberDead(bag, 7);
            Assert.IsFalse(AsoRetry.IsKnownDead(bag, 0));
            AsoRetry.RememberDead(bag, 0);
            Assert.IsTrue(AsoRetry.IsKnownDead(bag, 0));
        }

        [Test]
        public void KnownDead_RememberedAgain_RefreshesTheTimeAndUsesNoSecondSlot()
        {
            object[] bag = DeadBag(100.0);
            AsoRetry.RememberDead(bag, 42);
            At(bag, 500.0);
            AsoRetry.RememberDead(bag, 42);
            Assert.AreEqual(1, ((int[])bag[AsoK.BAG_I])[AsoK.I_DEAD_NEXT]);
            At(bag, 1099.0);
            Assert.IsTrue(AsoRetry.IsKnownDead(bag, 42));
            At(bag, 1100.0);
            Assert.IsFalse(AsoRetry.IsKnownDead(bag, 42));
        }

        [Test]
        public void KnownDead_HoldsEightHashesAndEvictsTheOldest()
        {
            object[] bag = DeadBag(10.0);
            for (int hash = 1; hash <= 8; hash++) AsoRetry.RememberDead(bag, hash);
            for (int hash = 1; hash <= 8; hash++) Assert.IsTrue(AsoRetry.IsKnownDead(bag, hash), "hash " + hash);
            AsoRetry.RememberDead(bag, 9);
            Assert.IsFalse(AsoRetry.IsKnownDead(bag, 1));
            for (int hash = 2; hash <= 9; hash++) Assert.IsTrue(AsoRetry.IsKnownDead(bag, hash), "hash " + hash);
            for (int hash = 10; hash < 60; hash++)
            {
                AsoRetry.RememberDead(bag, hash);
                Assert.IsTrue(AsoRetry.IsKnownDead(bag, hash));
                Assert.IsTrue(AsoRetry.IsKnownDead(bag, hash - 7), "hash " + (hash - 7));
                Assert.IsFalse(AsoRetry.IsKnownDead(bag, hash - 8), "hash " + (hash - 8));
            }
        }

        [Test]
        public void KnownDead_Forgotten_IsNoLongerDeadAndCanBeRememberedAgain()
        {
            object[] bag = DeadBag(10.0);
            AsoRetry.RememberDead(bag, 42);
            AsoRetry.RememberDead(bag, 43);
            AsoRetry.ForgetDead(bag, 42);
            AsoRetry.ForgetDead(bag, 99);
            Assert.IsFalse(AsoRetry.IsKnownDead(bag, 42));
            Assert.IsTrue(AsoRetry.IsKnownDead(bag, 43));
            AsoRetry.RememberDead(bag, 42);
            Assert.IsTrue(AsoRetry.IsKnownDead(bag, 42));
            Assert.AreEqual(2, ((int[])bag[AsoK.BAG_I])[AsoK.I_DEAD_NEXT]);
        }
    }
}
