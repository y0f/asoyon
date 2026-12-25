using System;
using System.Collections.Generic;
using Asoyon.Core;

namespace Asoyon.Tests.Sim
{
    // The kernel switches a mechanism off when its id is in bag slot SimBag.I_TEST_MUTATION (AsoMut, not in the Udon programs).
    public static class SimMutation
    {
        public const int EPOCH_REAPPLY = 1, ANTI_ENTROPY = 2, FOREIGN_WRITER_GUARD = 3;
        public const int PENDING_UNTIL_VISIBLE = 4, ENQUEUE_IDEMPOTENT = 5, PLAYING_MARK = 6, RECONCILE_QUEUE = 7, CORE_BEFORE_QUEUE = 8;
        public const int EXPECT_MEDIA_ID = 9;
        public const int SOURCE_IDENTITY = 10;
        public const int DEADLINE_START = 11, END_VOTES = 12, FAIL_SKIP = 13, LIVENESS_TAKEOVER = 14, REPORT_REPEAT = 15;
        public const int SLOT_BUDGET = 16, STOPPED_LATCH = 17;
        public const int APPLY_DISCONTINUITY = 18, DRIFT_CHECK = 19, RETURN_TO_HOLD = 20, BACKEND_PARAMS = 21;
        public const int PAUSE_GUARD = 22, LOOP_GUARD = 23, LIVE_HINT_GUARD = 24, CONFIRMED_CLOCK = 25, VOTE_MINIMUM = 26, EMPTY_SINCE = 27, REBUILD_GUARD = 28;
        public const int AUTHORITY_PRECHECK = 29;
        public const int DETECT_FREEZE = 30, PASSIVE_HOLD = 31, HAS_STATE = 32;
        public const int PAYLOAD_LIMITS = 33;
        public const int WRAP_DELTA = 34, REANCHOR = 35;
        public const int DEDUPE_TABLE = 36, COLD_EXPECTATIONS = 37, REQUEST_RESEND = 38, OWNER_SEND = 39;
        public const int CLAIM_CONFIRM = 40, FOREIGN_STEP_BACK = 41, CHALLENGE_ONCE = 42;
        public const int LOAD_SERIAL = 43;
        public const int SEEK_TARGET_TEST = 44, DRIFT_SEEK_LIMIT = 45, WRAP_FROM_TARGET = 46;
        public const int LOCAL_LIVE = 47, STICKY_VOTES = 48;
        public const int LOOP_RESTART = 49, WRAP_WATCHDOG = 50, REANCHOR_ON_LOOP_EDIT = 51;
        public const int DURATION_HYSTERESIS = 52, FOLD_ON_DURATION = 53;
        public const int TICK_WATCHDOGS = 54, INBOX_RESERVE = 55;
        public const int PRIVATE_HOLD = 56, PRIVATE_REPORT = 57;
        public const int EVER_APPLIED = 58, DOUBT = 59;
        public const int OWNER_ID_GUARD = 60, SAT_CASTS = 61;
        public const int REPORT_ON_EPOCH = 62, REPORT_REFRESH = 63;
        public const int UNCONFIRM = 64, NOT_OWNER_ANSWER = 65;
        public const int REPORT_ON_DISC = 66;
        public const int COUNT = 66;

        private static readonly int[][] ByInvariant =
        {
            new int[0],
            new[] { EPOCH_REAPPLY, ANTI_ENTROPY, FOREIGN_WRITER_GUARD },
            new[] { PENDING_UNTIL_VISIBLE, ENQUEUE_IDEMPOTENT, PLAYING_MARK, RECONCILE_QUEUE, CORE_BEFORE_QUEUE, HAS_STATE },
            new[] { EXPECT_MEDIA_ID },
            new[] { SOURCE_IDENTITY },
            new[] { DEADLINE_START, END_VOTES, FAIL_SKIP, LIVENESS_TAKEOVER, REPORT_REPEAT, TICK_WATCHDOGS },
            new[] { SLOT_BUDGET, STOPPED_LATCH },
            new[] { APPLY_DISCONTINUITY, DRIFT_CHECK, RETURN_TO_HOLD, BACKEND_PARAMS },
            new[] { PAUSE_GUARD, LOOP_GUARD, LIVE_HINT_GUARD, CONFIRMED_CLOCK, VOTE_MINIMUM, EMPTY_SINCE, REBUILD_GUARD },
            new[] { AUTHORITY_PRECHECK },
            new[] { DETECT_FREEZE, PASSIVE_HOLD, HAS_STATE },
            new[] { PAYLOAD_LIMITS },
            new[] { WRAP_DELTA, REANCHOR },
            new[] { DEDUPE_TABLE, COLD_EXPECTATIONS, REQUEST_RESEND, OWNER_SEND },
            new[] { CLAIM_CONFIRM, FOREIGN_STEP_BACK, CHALLENGE_ONCE },
            new[] { LOAD_SERIAL },
            new[] { SEEK_TARGET_TEST, DRIFT_SEEK_LIMIT, WRAP_FROM_TARGET },
            new[] { LOCAL_LIVE, STICKY_VOTES },
            new[] { LOOP_RESTART, WRAP_WATCHDOG, REANCHOR_ON_LOOP_EDIT },
            new[] { DURATION_HYSTERESIS, FOLD_ON_DURATION },
            new[] { TICK_WATCHDOGS, INBOX_RESERVE },
            new[] { PRIVATE_HOLD, PRIVATE_REPORT },
            new[] { EVER_APPLIED, DOUBT },
            new[] { OWNER_ID_GUARD, SAT_CASTS },
            new[] { REPORT_ON_EPOCH, REPORT_REFRESH, REPORT_ON_DISC },
            new[] { UNCONFIRM, NOT_OWNER_ANSWER }
        };

        public static int[] For(int invariant)
        {
            return ByInvariant[invariant];
        }
    }

    // Fixed scenarios for mechanisms whose loss the seeded runs show rarely or never. Each returns true when it fails under the mutation.
    public static class SimMutationScenarios
    {
        public static Func<int, bool> For(int mechanism, int invariant = 0)
        {
            // The seeded runs show every serialisation without state, but not that one of them cost an entry.
            if (mechanism == SimMutation.HAS_STATE && invariant == 10) return null;
            switch (mechanism)
            {
                case SimMutation.FOREIGN_WRITER_GUARD: return m => SimScenario.Fails<SimAuthorityScenarios>(m, s => s.OldOwnersLastSerialisation_ArrivesAfterTheNewOwnersFirst());
                case SimMutation.ENQUEUE_IDEMPOTENT: return m => SimScenario.Fails<SimBugScenarios>(m, s => s.EnqueueResentToANewAuthorityIsAddedOnce());
                case SimMutation.PLAYING_MARK: return m => SimScenario.Fails<SimAuthorityScenarios>(m, s => s.OldCoreNewQueueOldHistory_TwoMissedWrites());
                case SimMutation.RECONCILE_QUEUE: return m => SimScenario.Fails<SimAuthorityScenarios>(m, s => s.NewAuthorityMissedOneOfCoreAndQueue_NoEntryLostNoneReplayed(AsoK.SYNC_QUEUE));
                case SimMutation.CORE_BEFORE_QUEUE: return m => SimScenario.Fails<SimAuthorityScenarios>(m, s => s.CoreSerialisationFailsAndTheOwnerLeavesASecondLater());
                case SimMutation.HAS_STATE: return m => SimScenario.Fails<SimAuthorityScenarios>(m, s => s.OwnerLeaves_OwnershipLandsOnAClientWithoutState());
                case SimMutation.DEADLINE_START: return m => SimScenario.Fails<SimPlaybackScenarios>(m, s => s.StartAtTheDeadlineNeedsNoAuthority());
                case SimMutation.END_VOTES: return m => SimScenario.Fails<SimPlaybackScenarios>(m, s => s.AuthoritysFileIsThirtySecondsAndTheViewersSixHundred());
                case SimMutation.FAIL_SKIP: return m => SimScenario.Fails<SimBugScenarios>(m, s => s.DeadUrlIsSkippedWhenEveryClientFailed());
                case SimMutation.LIVENESS_TAKEOVER: return m => SimScenario.Fails<SimBugScenarios>(m, s => s.SuspendedOwnerIsReplacedAndStepsDownOnWake());
                case SimMutation.REPORT_REPEAT: return m => SimScenario.Fails<SimVerifierScenarios>(m, s => s.LostEndReportsAreRepeated());
                case SimMutation.TICK_WATCHDOGS: return m => SimScenario.Fails<SimPlaybackScenarios>(m, s => s.DroppedLocalEvent_LeavesEveryLocalStateWithinItsWatchdogTime(AsoK.EV_TIMER, AsoK.T_RETRY));
                case SimMutation.STOPPED_LATCH: return m => SimScenario.Fails<SimBugScenarios>(m, s => s.BlockedStreamStopsReconnecting());
                case SimMutation.RETURN_TO_HOLD: return m => SimScenario.Fails<SimVerifierScenarios>(m, s => s.ClientThatPlaysWhenTheStartIsExtendedReturnsToItsHold());
                case SimMutation.APPLY_DISCONTINUITY: return m => SimScenario.Fails<SimPlaybackScenarios>(m, s => s.SeekWhilePausedMovesEveryClient());
                case SimMutation.PAUSE_GUARD: return m => SimScenario.Fails<SimBugScenarios>(m, s => s.EndEventsWhilePausedEndNothing());
                case SimMutation.LIVE_HINT_GUARD: return m => SimScenario.Fails<SimBugScenarios>(m, s => s.FlaggedMediaWithAFixedDurationNeverEndsByClock());
                case SimMutation.CONFIRMED_CLOCK: return m => SimScenario.Fails<SimPlaybackScenarios>(m, s => s.ClockAloneDoesNotEndMediaWhoseDurationALongerFileDisputes());
                case SimMutation.VOTE_MINIMUM: return m => SimScenario.Fails<SimBugScenarios>(m, s => s.OneClientWithAShortFileSkipsForNobody());
                case SimMutation.EMPTY_SINCE: return m => SimScenario.Fails<SimVerifierScenarios>(m, s => s.FailureCapCountsFromTheMomentNobodyCanPlay());
                case SimMutation.DETECT_FREEZE: return m => SimScenario.Fails<SimBugScenarios>(m, s => s.WokenExOwnerDoesNotActOnWhatItHeld(true));
                case SimMutation.PASSIVE_HOLD: return m => SimScenario.Fails<SimAuthorityScenarios>(m, s => s.Wake_CausesNoSyncedChange(true));
                case SimMutation.PAYLOAD_LIMITS: return m => SimScenario.Fails<SimAuthorityScenarios>(m, s => s.QueueStaysInsideItsByteBudget());
                case SimMutation.REANCHOR: return m => SimScenario.Fails<SimPlaybackScenarios>(m, s => s.RepeatOneForThirteenDaysWithAuthorityChangesEveryHour());
                case SimMutation.COLD_EXPECTATIONS: return m => SimScenario.Fails<SimAuthorityScenarios>(m, s => s.QueueClearResentToANewAuthority_DoesNotClearAgain());
                case SimMutation.REQUEST_RESEND: return m => SimScenario.Fails<SimBugScenarios>(m, s => s.RequestLostWithTheOldOwnerIsSentToTheNewOne());
                case SimMutation.OWNER_SEND: return m => SimScenario.Fails<SimBugScenarios>(m, s => s.TheAuthoritysOwnRequestNeverTravelsAsAnEvent());
                case SimMutation.CLAIM_CONFIRM: return m => SimScenario.Fails<SimAuthorityScenarios>(m, s => s.RequestSentDuringTheClaimSecond_CompletesWhenTheAuthorityActs());
                case SimMutation.FOREIGN_STEP_BACK: return m => SimScenario.Fails<SimAuthorityScenarios>(m, s => s.StaleExOwnerRepeatsAFullBeatForAMinute());
                case SimMutation.CHALLENGE_ONCE: return m => SimScenario.Fails<SimAuthorityScenarios>(m, s => s.StaleExOwnerRepeatsAFullBeatForAMinute());
                case SimMutation.LOAD_SERIAL: return m => SimScenario.Fails<SimBugScenarios>(m, s => s.EventsThatCarryTheSerialOfASupersededLoadHaveNoEffect());
                case SimMutation.DRIFT_SEEK_LIMIT: return m => SimScenario.Fails<SimPlaybackScenarios>(m, s => s.BackendThatPlaysAtOneWhateverSpeedIsSet());
                case SimMutation.WRAP_FROM_TARGET: return m => SimScenario.Fails<SimPlaybackScenarios>(m, s => s.ABWrap_ExactlyOneSeekPerPassOnEveryClient());
                case SimMutation.LOCAL_LIVE: return m => SimScenario.Fails<SimVerifierScenarios>(m, s => s.ClientThatObservesLiveMediaNeverSeeksOrHolds());
                case SimMutation.STICKY_VOTES: return m => SimScenario.Fails<SimPlaybackScenarios>(m, s => s.FileMisreadAsLiveWithThreeClientsReadyThirtySecondsApart());
                case SimMutation.WRAP_WATCHDOG: return m => SimScenario.Fails<SimPlaybackScenarios>(m, s => s.LoopWhoseEndIsTheEndOfAFile(1));
                case SimMutation.REANCHOR_ON_LOOP_EDIT: return m => SimScenario.Fails<SimVerifierScenarios>(m, s => s.SetABWithThePositionOutsideMovesTheAnchorIntoTheRange());
                case SimMutation.DURATION_HYSTERESIS: return m => SimScenario.Fails<SimVerifierScenarios>(m, s => s.ReadyClientsThatAllReloadDoNotLowerTheDuration());
                case SimMutation.FOLD_ON_DURATION: return m => SimScenario.Fails<SimVerifierScenarios>(m, s => s.DurationChangeUnderRepeatOneMovesNobody());
                case SimMutation.INBOX_RESERVE: return m => SimScenario.Fails<SimPlaybackScenarios>(m, s => s.InboxFilledByFortyNetworkEventsInOneFrame());
                case SimMutation.PRIVATE_HOLD: return m => SimScenario.Fails<SimVerifierScenarios>(m, s => s.PrivatePauseIsNotAStallAndPrivateViewersFollowMediaChanges());
                case SimMutation.PRIVATE_REPORT: return m => SimScenario.Fails<SimPlaybackScenarios>(m, s => s.PrivateSeekToTheEndByTwoOfThreeClients());
                case SimMutation.EVER_APPLIED: return m => SimScenario.Fails<SimVerifierScenarios>(m, s => s.ClientWithOnlyTheCoreSerialisesNothing());
                case SimMutation.SAT_CASTS: return m => SimScenario.Fails<SimPlaybackScenarios>(m, s => s.DurationBeyondTheIntRangeHaltsNothing());
                case SimMutation.REPORT_REFRESH: return m => SimScenario.Fails<SimVerifierScenarios>(m, s => s.LostReadyReportIsRefreshed());
                case SimMutation.REPORT_ON_DISC: return m => SimScenario.Fails<SimVerifierScenarios>(m, s => s.ViewersThatPlayOnThroughANewStartAreCountedAgain());
                case SimMutation.UNCONFIRM: return m => SimScenario.Fails<SimVerifierScenarios>(m, s => s.CandidateWhoseTakeNeverResolvesChangesNothing());
                case SimMutation.NOT_OWNER_ANSWER: return m => SimScenario.Fails<SimAuthorityScenarios>(m, s => s.HungOwner_AViewerThatSeesTheHungOwnerKeepsTheCandidateUnconfirmed());
                default: return null;
            }
        }
    }

    public static class SimProperty
    {
        public const double LENGTH = 150.0;
        public const double QUIET = 30.0;
        public const double CALM = 10.0;
        // Media that nobody can play is refreshed until it is skipped, after FAIL_SKIP_CAP at the latest.
        public const double CALM_LIMIT = AsoK.DEF_FAIL_SKIP_CAP + 30.0;
        public const int ACTIONS = 40;
        public const int DEFAULT_SEEDS = 2000;
        public const double OPENING = AsoK.DEF_SETTLE_FALLBACK + AsoK.DEF_CLAIM_CONFIRM + 2.0;

        private static readonly Dictionary<string, List<SimFailure>> Cache = new Dictionary<string, List<SimFailure>>();

        public static int Seeds()
        {
            return Setting("ASO_SIM_SEEDS", DEFAULT_SEEDS);
        }

        public static int FirstSeed()
        {
            return Setting("ASO_SIM_FIRST_SEED", 1);
        }

        private static int Setting(string name, int fallback)
        {
            int value;
            string text = Environment.GetEnvironmentVariable(name);
            return int.TryParse(text, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out value) && value > 0
                ? value : fallback;
        }

        public static List<SimViolation> Run(SimProfile profile, int seed, int mutation = 0)
        {
            SimWorld world = new SimWorld(profile, seed) { Mutation = mutation, JoinFlags = AsoK.RF_ALLOWLISTED };
            SimScript.Catalog(world);
            // Every action needs the allowlist tier and one player is not on the list, so the permission invariant has a caller that must always be refused.
            for (int i = 0; i < world.CfgTiers.Length; i++) world.CfgTiers[i] = AsoK.TIER_ALLOWLIST;
            SimChecker checker = new SimChecker(world);
            bool calm;
            try
            {
                world.Join();
                world.Run(1.0);
                world.Join();
                world.JoinFlags = 0;
                checker.Denied.Add(world.Join().Id);
                world.JoinFlags = AsoK.RF_ALLOWLISTED;
                Open(world, checker, seed, world.Now + OPENING);
                SimScript.Schedule(world, SimScript.Generate(seed, LENGTH, ACTIONS));
                world.Run(LENGTH + 10.0);
                world.Heal();
                Reopen(world, checker, seed);
                world.Run(QUIET);
                // The playlist moves on by itself, so compare only after the last write had time to arrive. A lossy profile can lose the repair too.
                // The authority invariant counts from the last fault, and lossy-local keeps losing ticks in the quiet time.
                // Without an acting authority the run gets QUIET seconds more, because the report that confirms a new one can be lost.
                double acted = world.Now;
                calm = world.RunUntil(() => (Acts(world, ref acted) || world.Now - acted >= QUIET)
                    && world.Now - checker.LastWrite >= CALM && world.Net.Undelivered() == null
                    && !world.Clients.Exists(c => c.Awake && world.Now - c.Trace.LastTickGap < QUIET), CALM_LIMIT);
            }
            catch (Exception e)
            {
                List<SimViolation> halted = checker.Finish(false);
                halted.Add(new SimViolation { Invariant = 23, At = world.Now, Text = e.GetType().Name + ": " + e.Message });
                return halted;
            }
            List<SimViolation> found = checker.Finish(true);
            if (!calm) found.Add(new SimViolation { Invariant = 1, At = world.Now, Text = "never calm: " + (world.Net.Undelivered() ?? "an authority still writes") });
            string vacuous = Vacuous(world, checker);
            if (vacuous != null) found.Add(new SimViolation { Invariant = 0, At = world.Now, Text = "the run shows nothing: " + vacuous });
            return found;
        }

        private static bool Acts(SimWorld world, ref double at)
        {
            if (world.ActingAuthorities().Count == 0) return false;
            at = world.Now;
            return true;
        }

        // The script alone may never play anything; an opening URL gives every run a load and an accepted request to check.
        // It is asked once the instance can have booted, and again while nothing has been loaded.
        private static void Open(SimWorld world, SimChecker checker, int seed, double at)
        {
            if (at > LENGTH) return;
            world.At(at, () =>
            {
                if (world.Clients.Exists(c => c.Trace.Count(AsoK.CMD_BACKEND_LOAD) > 0)) return;
                SimClient opener = world.Clients.Find(c => c.Awake && !checker.Denied.Contains(c.Id));
                if (opener != null) opener.PlayUrl(SimScript.Urls[seed % SimScript.Urls.Length]);
                Open(world, checker, seed, at + OPENING);
            });
        }

        // An owner that hung early can leave a run without a load or an accepted request, so the opening is asked once more after it woke.
        private static void Reopen(SimWorld world, SimChecker checker, int seed)
        {
            if (world.Clients.Exists(c => c.Trace.Count(AsoK.CMD_BACKEND_LOAD) > 0)
                && world.Clients.Exists(c => c.Trace.Results.Exists(r => r.Result == AsoK.RES_OK))) return;
            world.Run(OPENING + AsoK.DEF_WAKE_HOLD);
            SimClient opener = world.Clients.Find(c => c.Awake && !checker.Denied.Contains(c.Id));
            if (opener == null)
            {
                // The script left only the denied player.
                opener = world.Join();
                world.Run(OPENING);
            }
            opener.PlayUrl(SimScript.Urls[seed % SimScript.Urls.Length]);
        }

        // A kernel that does nothing breaks almost no invariant, so a run in which nothing happened is itself a failure.
        public static string Vacuous(SimWorld world, SimChecker checker)
        {
            if (!checker.EverActed) return "no client ever acted as confirmed authority";
            // The only slot grant of a run may be a dropped event, less than SLOT_WATCHDOG before its end.
            if (!world.Clients.Exists(c => c.Trace.Count(AsoK.CMD_BACKEND_LOAD) > 0
                || (c.Trace.DroppedLocal > 0 && c.Trace.Count(AsoK.CMD_LOAD_REQUEST) > 0))) return "no backend load was issued";
            // The only request of a run may be applied while every answer to it is lost.
            if (!checker.EverApplied && !world.Clients.Exists(c => c.Trace.Results.Exists(r => r.Result == AsoK.RES_OK))) return "no request was accepted";
            return null;
        }

        public static SimProfile ProfileFor(int seed, string profileName = null)
        {
            SimProfile[] profiles = SimProfile.All();
            return profileName == null ? profiles[seed % profiles.Length] : SimProfile.ByName(profileName);
        }

        // One cached sweep per profile serves every invariant.
        public static string Failure(string profileName, int invariant)
        {
            List<SimFailure> found;
            int seeds = Seeds(), first = FirstSeed();
            lock (Cache)
            {
                if (!Cache.TryGetValue(profileName, out found)) Cache[profileName] = found = SimSweep.Failures(profileName, first, first + seeds - 1);
            }
            return SimSweep.Report(found, invariant, seeds);
        }

        // Returns 0 when no seed of the budget breaks the invariant (0: any).
        public static int FirstFailingSeed(int invariant, int mutation, int seeds, string profileName = null)
        {
            return SimSweep.First(seeds, seed => Violates(Run(ProfileFor(seed, profileName), seed, mutation), invariant));
        }

        // A vacuous run (invariant 0) shows nothing about a mechanism that is switched off.
        public static bool Violates(List<SimViolation> found, int invariant)
        {
            return found.Exists(v => invariant == 0 ? v.Invariant != 0 : v.Invariant == invariant);
        }
    }
}
