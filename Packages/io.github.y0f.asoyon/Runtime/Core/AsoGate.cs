// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
namespace Asoyon.Core
{
    public static class AsoGate
    {
        private const int GROUP_MS = 1000;
        private const double DURATION_EPS = 0.001;
        private const int AGREED_UNKNOWN = -1;

        public static void OnReport(object[] bag, int callerId, int mediaId, int discSeq, int state, int value)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            if (bi[AsoK.I_ROLE] != AsoK.R_AUTHORITY) return;
            if (callerId != bi[AsoK.I_LOCAL_ID]) AsoRole.Confirm(bag);
            if (mediaId != bi[AsoK.I_MEDIA_ID]) return;
            if (state < AsoK.REP_NONE || state > AsoK.REP_AWAY) return;
            int row = AsoRole.RosterIndex(bag, callerId);
            if (row < 0) return;
            int[] rs = (int[])bag[AsoK.BAG_ROSTER_I];
            int at = row * AsoK.RS_STRIDE;
            if (state == AsoK.REP_NONE)
            {
                value = 0;
                discSeq = 0;
            }
            if (state == AsoK.REP_ENDED && discSeq == bi[AsoK.I_DISC_SEQ])
            {
                ((double[])bag[AsoK.BAG_ROSTER_D])[row * AsoK.RD_STRIDE + AsoK.RD_ENDED_AT] = ((double[])bag[AsoK.BAG_D])[AsoK.D_NOW_LOCAL];
                rs[at + AsoK.RS_ENDED_DISC] = discSeq;
            }
            // A repeated report is not a tally change and restarts no timer.
            if (rs[at + AsoK.RS_TALLY_STATE] == state && rs[at + AsoK.RS_TALLY_VALUE] == value && rs[at + AsoK.RS_TALLY_DISC] == discSeq) return;
            // A client that gave up goes on trying, and another reason for its failure must not put off the skip.
            bool stillFailed = state == AsoK.REP_FAILED && rs[at + AsoK.RS_TALLY_STATE] == AsoK.REP_FAILED;
            rs[at + AsoK.RS_TALLY_STATE] = state;
            rs[at + AsoK.RS_TALLY_VALUE] = value;
            rs[at + AsoK.RS_TALLY_DISC] = discSeq;
            if (!stillFailed) OnTallyChanged(bag);
        }

        private static void OnTallyChanged(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            bd[AsoK.D_LAST_REPORT_CHANGE] = bd[AsoK.D_NOW_LOCAL];
            TrackReady(bag);
            if (bi[AsoK.I_PHASE] == AsoK.PHASE_LOADING && (bi[AsoK.I_FLAGS] & AsoK.F_START_PENDING) != 0 && StartEvidence(bag, false))
            {
                AsoAuthority.PullInStart(bag);
            }
        }

        public static void ClearTallies(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            int[] rs = (int[])bag[AsoK.BAG_ROSTER_I];
            int count = bi[AsoK.I_ROSTER_COUNT];
            for (int row = 0; row < count; row++)
            {
                int at = row * AsoK.RS_STRIDE;
                rs[at + AsoK.RS_TALLY_STATE] = AsoK.REP_NONE;
                rs[at + AsoK.RS_TALLY_VALUE] = 0;
                rs[at + AsoK.RS_TALLY_DISC] = 0;
            }
            ClearStickyVotes(bag);
            bd[AsoK.D_FIRST_READY_LOCAL] = AsoK.NO_TIME;
            bd[AsoK.D_LAST_REPORT_CHANGE] = bd[AsoK.D_NOW_LOCAL];
            bd[AsoK.D_OWN_DUR_STABLE_SINCE] = AsoK.NO_TIME;
            bi[AsoK.I_OWN_DUR_MS] = 0;
            bi[AsoK.I_DURATION_CONFIRMED] = 0;
        }

        public static void ClearStickyVotes(object[] bag)
        {
            int[] rs = (int[])bag[AsoK.BAG_ROSTER_I];
            double[] rd = (double[])bag[AsoK.BAG_ROSTER_D];
            int count = ((int[])bag[AsoK.BAG_I])[AsoK.I_ROSTER_COUNT];
            for (int row = 0; row < count; row++)
            {
                rs[row * AsoK.RS_STRIDE + AsoK.RS_ENDED_DISC] = 0;
                rd[row * AsoK.RD_STRIDE + AsoK.RD_ENDED_AT] = AsoK.NO_TIME;
            }
        }

        public static void ForgetFailures(object[] bag)
        {
            int[] rs = (int[])bag[AsoK.BAG_ROSTER_I];
            int count = ((int[])bag[AsoK.BAG_I])[AsoK.I_ROSTER_COUNT];
            for (int row = 0; row < count; row++)
            {
                int at = row * AsoK.RS_STRIDE;
                if (rs[at + AsoK.RS_TALLY_STATE] != AsoK.REP_FAILED) continue;
                rs[at + AsoK.RS_TALLY_STATE] = AsoK.REP_NONE;
                rs[at + AsoK.RS_TALLY_VALUE] = 0;
            }
        }

        // Before a new start the others report again. This client's own entry changes in the same step if it loads again.
        public static void ForgetReady(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            int[] rs = (int[])bag[AsoK.BAG_ROSTER_I];
            int count = bi[AsoK.I_ROSTER_COUNT];
            for (int row = 0; row < count; row++)
            {
                int at = row * AsoK.RS_STRIDE;
                int state = rs[at + AsoK.RS_TALLY_STATE];
                if (rs[at + AsoK.RS_ID] == bi[AsoK.I_LOCAL_ID] || (state != AsoK.REP_READY && state != AsoK.REP_ENDED)) continue;
                rs[at + AsoK.RS_TALLY_STATE] = AsoK.REP_NONE;
                rs[at + AsoK.RS_TALLY_VALUE] = 0;
            }
            bd[AsoK.D_LOAD_START_LOCAL] = bd[AsoK.D_NOW_LOCAL];
            bd[AsoK.D_LAST_REPORT_CHANGE] = bd[AsoK.D_NOW_LOCAL];
            bd[AsoK.D_FIRST_READY_LOCAL] = AsoK.NO_TIME;
            bd[AsoK.D_EMPTY_SINCE] = AsoK.NO_TIME;
        }

        public static void TrackReady(object[] bag)
        {
            TrackReady(bag, true);
        }

        // rescan: false reads the I_G_* slots of the last Scan, so Duties scans the roster only once.
        private static void TrackReady(object[] bag, bool rescan)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            if (rescan) Scan(bag);
            // While everyone is away nobody has failed to load, so that time counts for no skip.
            if (bi[AsoK.I_G_ACTIVE] == 0) bd[AsoK.D_EMPTY_SINCE] = AsoK.NO_TIME;
            else if (bi[AsoK.I_G_READY] > 0)
            {
#if !COMPILER_UDONSHARP
                if (!AsoMut.Off(bag, AsoMut.EMPTY_SINCE))
#endif
                bd[AsoK.D_EMPTY_SINCE] = AsoK.NO_TIME;
                if (bd[AsoK.D_FIRST_READY_LOCAL] == AsoK.NO_TIME) bd[AsoK.D_FIRST_READY_LOCAL] = bd[AsoK.D_NOW_LOCAL];
            }
            else if (bd[AsoK.D_EMPTY_SINCE] == AsoK.NO_TIME) bd[AsoK.D_EMPTY_SINCE] = bd[AsoK.D_NOW_LOCAL];
        }

        public static void Count(object[] bag, int[] out5)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            Scan(bag);
            out5[0] = bi[AsoK.I_G_ACTIVE];
            out5[1] = bi[AsoK.I_G_READY];
            out5[2] = bi[AsoK.I_G_TRYING];
            out5[3] = bi[AsoK.I_G_FAILED];
            out5[4] = bi[AsoK.I_G_ENDED];
        }

        // Results go to the I_G_* slots, because a Core method returns one value.
        private static void Scan(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            int[] rs = (int[])bag[AsoK.BAG_ROSTER_I];
            double[] rd = (double[])bag[AsoK.BAG_ROSTER_D];
            int count = bi[AsoK.I_ROSTER_COUNT];
            int local = bi[AsoK.I_LOCAL_ID];
            int disc = bi[AsoK.I_DISC_SEQ];
            double now = bd[AsoK.D_NOW_LOCAL];
            double stickyFor = ((double[])bag[AsoK.BAG_CFG_D])[AsoK.CD_END_STICKY];
            // Sticky votes: without a live hint, clients reconnect after the end of media whose duration is live or unknown.
            bool sticky = (bi[AsoK.I_FLAGS] & AsoK.F_LIVE_HINT) == 0 && (bd[AsoK.D_DURATION] == -1.0 || bd[AsoK.D_DURATION] == 0.0);
#if !COMPILER_UDONSHARP
            if (AsoMut.Off(bag, AsoMut.STICKY_VOTES)) sticky = false;
#endif
            int active = 0;
            int ready = 0;
            int trying = 0;
            int failed = 0;
            int ended = 0;
            int live = 0;
            int positive = 0;
            int ownIn = 0;
            int ownMs = 0;
            int longest = 0;
            int shortest = 0;
            for (int row = 0; row < count; row++)
            {
                int at = row * AsoK.RS_STRIDE;
                if (rs[at + AsoK.RS_ID] <= 0 || (rs[at + AsoK.RS_FLAGS] & AsoK.RF_SUSPENDED) != 0) continue;
                int state = rs[at + AsoK.RS_TALLY_STATE];
                if (state == AsoK.REP_AWAY) continue;
                active++;
                if (state == AsoK.REP_TRYING) trying++;
                else if (state == AsoK.REP_FAILED) failed++;
                if (state != AsoK.REP_READY && state != AsoK.REP_ENDED) continue;
                ready++;
                int value = rs[at + AsoK.RS_TALLY_VALUE];
                if (value == -1) live++;
                else if (value > 0)
                {
                    positive++;
                    if (value > longest) longest = value;
                    if (shortest == 0 || value < shortest) shortest = value;
                }
                if (rs[at + AsoK.RS_ID] == local)
                {
                    ownIn = 1;
                    ownMs = value == -1 || value > 0 ? value : 0;
                }
                if (state == AsoK.REP_ENDED && rs[at + AsoK.RS_TALLY_DISC] == disc) ended++;
                else if (sticky && rs[at + AsoK.RS_ENDED_DISC] != 0 && rs[at + AsoK.RS_ENDED_DISC] == disc
                         && now - rd[row * AsoK.RD_STRIDE + AsoK.RD_ENDED_AT] < stickyFor) ended++;
            }
            bi[AsoK.I_G_ACTIVE] = active;
            bi[AsoK.I_G_READY] = ready;
            bi[AsoK.I_G_TRYING] = trying;
            bi[AsoK.I_G_FAILED] = failed;
            bi[AsoK.I_G_ENDED] = ended;
            bi[AsoK.I_G_LIVE] = live;
            bi[AsoK.I_G_OWN_IN] = ownIn;
            bi[AsoK.I_G_OWN_MS] = ownMs;
            bi[AsoK.I_G_LONGEST_MS] = longest;
            bi[AsoK.I_G_SHORTEST_MS] = shortest;
            bi[AsoK.I_G_POSITIVE] = positive;
            bi[AsoK.I_G_AGREED_N] = AGREED_UNKNOWN;
        }

        // Largest group of values within GROUP_MS, at least two players, named by its largest value; ties pick the larger. Call after Scan.
        private static void Agree(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            if (bi[AsoK.I_G_AGREED_N] != AGREED_UNKNOWN) return;
            bi[AsoK.I_G_AGREED_MS] = 0;
            bi[AsoK.I_G_AGREED_N] = 0;
            int positive = bi[AsoK.I_G_POSITIVE];
            if (positive < 2) return;
            if (bi[AsoK.I_G_LONGEST_MS] - bi[AsoK.I_G_SHORTEST_MS] <= GROUP_MS)
            {
                bi[AsoK.I_G_AGREED_MS] = bi[AsoK.I_G_LONGEST_MS];
                bi[AsoK.I_G_AGREED_N] = positive;
                return;
            }
            int[] values = SortedPositive(bag, positive);
            int best = 0;
            int bestTop = 0;
            int high = 0;
            for (int low = 0; low < positive; low++)
            {
                if (high < low) high = low;
                while (high + 1 < positive && values[high + 1] - values[low] <= GROUP_MS) high++;
                int n = high - low + 1;
                if (n > best || (n == best && values[high] > bestTop))
                {
                    best = n;
                    bestTop = values[high];
                }
            }
            if (best < 2) return;
            bi[AsoK.I_G_AGREED_MS] = bestTop;
            bi[AsoK.I_G_AGREED_N] = best;
        }

        // In rising order. Array.Sort is not exposed to Udon.
        private static int[] SortedPositive(object[] bag, int positive)
        {
            int[] rs = (int[])bag[AsoK.BAG_ROSTER_I];
            int count = ((int[])bag[AsoK.BAG_I])[AsoK.I_ROSTER_COUNT];
            int[] values = new int[positive];
            int n = 0;
            for (int row = 0; row < count && n < positive; row++)
            {
                int at = row * AsoK.RS_STRIDE;
                if (rs[at + AsoK.RS_ID] <= 0 || (rs[at + AsoK.RS_FLAGS] & AsoK.RF_SUSPENDED) != 0) continue;
                int state = rs[at + AsoK.RS_TALLY_STATE];
                if (state != AsoK.REP_READY && state != AsoK.REP_ENDED) continue;
                if (rs[at + AsoK.RS_TALLY_VALUE] <= 0) continue;
                values[n] = rs[at + AsoK.RS_TALLY_VALUE];
                n++;
            }
            for (int gap = positive / 2; gap > 0; gap /= 2)
            {
                for (int i = gap; i < positive; i++)
                {
                    int v = values[i];
                    int j = i;
                    while (j >= gap && values[j - gap] > v)
                    {
                        values[j] = values[j - gap];
                        j -= gap;
                    }
                    values[j] = v;
                }
            }
            return values;
        }

        public static bool StartEvidence(object[] bag)
        {
            return StartEvidence(bag, true);
        }

        private static bool StartEvidence(object[] bag, bool rescan)
        {
            if (rescan) Scan(bag);
            return SomeoneReady(bag) && !WaitsForViewers(bag);
        }

        // Call after Scan and TrackReady.
        private static bool WaitsForViewers(object[] bag)
        {
            double[] bd = (double[])bag[AsoK.BAG_D];
            return ((int[])bag[AsoK.BAG_I])[AsoK.I_G_TRYING] > 0
                && bd[AsoK.D_NOW_LOCAL] - bd[AsoK.D_FIRST_READY_LOCAL] < ((double[])bag[AsoK.BAG_CFG_D])[AsoK.CD_VIEWER_WAIT];
        }

        // Call after Scan.
        private static bool SomeoneReady(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            int ready = bi[AsoK.I_G_READY];
            if (ready < 1) return false;
            if (bi[AsoK.I_G_OWN_IN] != 0) return true;
            if (ready >= 2 || ready >= bi[AsoK.I_G_ACTIVE]) return true;
            // A single viewer's report must not pull the start in before an honest client can have loaded.
            return bd[AsoK.D_NOW_LOCAL] - bd[AsoK.D_LOAD_START_LOCAL] >= ((double[])bag[AsoK.BAG_CFG_D])[AsoK.CD_MIN_RESOLVE];
        }

        public static void ResolveDuration(object[] bag)
        {
            ResolveDuration(bag, true);
        }

        private static void ResolveDuration(object[] bag, bool rescan)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            double[] cd = (double[])bag[AsoK.BAG_CFG_D];
            if ((bi[AsoK.I_FLAGS] & AsoK.F_LIVE_HINT) != 0
#if !COMPILER_UDONSHARP
                && !AsoMut.Off(bag, AsoMut.LIVE_HINT_GUARD)
#endif
                )
            {
                SetDuration(bag, -1.0, AsoK.SRC_HINT);
                return;
            }
            if (rescan) Scan(bag);
            TrackOwn(bag);
            int active = bi[AsoK.I_G_ACTIVE];
            int ready = bi[AsoK.I_G_READY];
            int live = bi[AsoK.I_G_LIVE];
            double now = bd[AsoK.D_NOW_LOCAL];
            // The inherited value stands while the tallies are rebuilt.
            if (Rebuilding(bag) && (bi[AsoK.I_DURATION_SRC] != AsoK.SRC_NONE || active > 1)) return;
            Agree(bag);
            bool ownIn = bi[AsoK.I_G_OWN_IN] != 0;
            double own = bi[AsoK.I_G_OWN_MS] / 1000.0;
            bool hasAgreed = bi[AsoK.I_G_AGREED_N] >= 2;
            double agreed = bi[AsoK.I_G_AGREED_MS] / 1000.0;
            bool major = hasAgreed && bi[AsoK.I_G_AGREED_N] * 2 > ready;
            double longest = bi[AsoK.I_G_LONGEST_MS] / 1000.0;

            if (live >= 2 && live * 2 > ready)
            {
                SetDuration(bag, -1.0, AsoK.SRC_REPORTS);
                return;
            }
            if (ownIn && bi[AsoK.I_G_OWN_MS] == -1 && ready == 1)
            {
                SetDuration(bag, -1.0, AsoK.SRC_OWN);
                return;
            }

            double value = 0.0;
            int src = AsoK.SRC_NONE;
            if (ownIn && own > 0.0)
            {
                value = own;
                src = AsoK.SRC_OWN;
                // Never cut clients with a longer file. A shorter agreed value needs a strict majority.
                if (hasAgreed && agreed > own + 2.0)
                {
                    value = agreed;
                    src = AsoK.SRC_REPORTS;
                }
                else if (hasAgreed && agreed < own - 2.0 && major)
                {
                    value = agreed;
                    src = AsoK.SRC_REPORTS;
                }
                else if (!hasAgreed && longest > own + 2.0)
                {
                    value = longest;
                    src = AsoK.SRC_SINGLE;
                }
            }
            else
            {
                bool waited = bd[AsoK.D_FIRST_READY_LOCAL] != AsoK.NO_TIME && now - bd[AsoK.D_FIRST_READY_LOCAL] >= cd[AsoK.CD_DURATION_OWNER_WAIT];
                int half = (ready + 1) / 2;
                if (hasAgreed && waited && bi[AsoK.I_G_AGREED_N] >= (half > 2 ? half : 2))
                {
                    value = agreed;
                    src = AsoK.SRC_REPORTS;
                }
                else if (ready == 1 && active <= 2 && waited && longest > 0.0)
                {
                    value = longest;
                    src = AsoK.SRC_SINGLE;
                }
            }

            if (src == AsoK.SRC_NONE)
            {
                // Nobody observes a stream any more. Any other value stands: a known duration never becomes unknown.
                if (bd[AsoK.D_DURATION] == -1.0 && ready > 0 && live == 0) SetDuration(bag, 0.0, AsoK.SRC_NONE);
                return;
            }
            // Lowering a known duration takes a strict majority of at least two clients.
            if (bd[AsoK.D_DURATION] > 0.0 && value < bd[AsoK.D_DURATION] - 1.0 && !(src == AsoK.SRC_REPORTS && major && ready >= 2)
#if !COMPILER_UDONSHARP
                && !AsoMut.Off(bag, AsoMut.DURATION_HYSTERESIS)
#endif
                ) return;
            SetDuration(bag, value, src);
        }

        // Call after Scan.
        private static void TrackOwn(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            int own = bi[AsoK.I_G_OWN_IN] != 0 && bi[AsoK.I_G_OWN_MS] > 0 ? bi[AsoK.I_G_OWN_MS] : 0;
            if (own == bi[AsoK.I_OWN_DUR_MS]) return;
            bi[AsoK.I_OWN_DUR_MS] = own;
            bd[AsoK.D_OWN_DUR_STABLE_SINCE] = own > 0 ? bd[AsoK.D_NOW_LOCAL] : AsoK.NO_TIME;
        }

        public static void SetDuration(object[] bag, double value, int src)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            double change = value - bd[AsoK.D_DURATION];
            bool same = change < DURATION_EPS && change > -DURATION_EPS;
            if (same && src == bi[AsoK.I_DURATION_SRC]) return;
            // Repeat-one folds by the duration: fold the anchor under the old length first.
            bool repeatOne = (bi[AsoK.I_FLAGS] & AsoK.F_REPEAT_MASK) >> AsoK.F_REPEAT_SHIFT == AsoK.REPEAT_ONE;
            if (!same && repeatOne && bd[AsoK.D_AB_END] <= bd[AsoK.D_AB_START] && bd[AsoK.D_DURATION] > 0.0
#if !COMPILER_UDONSHARP
                && !AsoMut.Off(bag, AsoMut.FOLD_ON_DURATION)
#endif
                ) AsoAuthority.Reanchor(bag);
            if (!same) bd[AsoK.D_DURATION] = value;
            bi[AsoK.I_DURATION_SRC] = src;
            AsoAuthority.Touch(bag);
            if (!same) ClampRange(bag);
        }

        // A range set while the duration was unknown may reach beyond the end: B moves to the end, and a range that is then too short is cleared.
        private static void ClampRange(object[] bag)
        {
            double[] bd = (double[])bag[AsoK.BAG_D];
            double a = bd[AsoK.D_AB_START];
            double b = bd[AsoK.D_AB_END];
            if (!(bd[AsoK.D_DURATION] > 0.0) || b <= a || b <= bd[AsoK.D_DURATION]) return;
            if (AsoAuthority.EditAB(bag, a, b) != AsoK.RES_OK) AsoAuthority.EditAB(bag, 0.0, 0.0);
        }

        public static bool DurationConfirmed(object[] bag)
        {
            return DurationConfirmed(bag, true);
        }

        private static bool DurationConfirmed(object[] bag, bool rescan)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            double[] cd = (double[])bag[AsoK.BAG_CFG_D];
            double duration = bd[AsoK.D_DURATION];
            if (Rebuilding(bag) || !(duration > 0.0)) return false;
            if (rescan) Scan(bag);
            // With everyone away no report can confirm it or be cut short by it.
            if (bi[AsoK.I_G_ACTIVE] == 0) return true;
            if (bi[AsoK.I_G_LONGEST_MS] / 1000.0 > duration + 2.0) return false;
            if (bi[AsoK.I_DURATION_SRC] == AsoK.SRC_OWN)
            {
                TrackOwn(bag);
                double off = bi[AsoK.I_G_OWN_MS] / 1000.0 - duration;
                double since = bd[AsoK.D_OWN_DUR_STABLE_SINCE];
                return bi[AsoK.I_G_OWN_IN] != 0 && bi[AsoK.I_G_OWN_MS] > 0 && off <= 1.0 && off >= -1.0
                       && since != AsoK.NO_TIME && bd[AsoK.D_NOW_LOCAL] - since >= cd[AsoK.CD_DURATION_STABLE];
            }
            if (bi[AsoK.I_DURATION_SRC] == AsoK.SRC_REPORTS)
            {
                Agree(bag);
                return bi[AsoK.I_G_LIVE] == 0 && bi[AsoK.I_G_AGREED_N] >= 2 && bi[AsoK.I_G_AGREED_N] * 2 > bi[AsoK.I_G_READY];
            }
            return false;
        }

        public static bool EndVotes(object[] bag)
        {
            return EndVotes(bag, true);
        }

        private static bool EndVotes(object[] bag, bool rescan)
        {
#if !COMPILER_UDONSHARP
            if (AsoMut.Off(bag, AsoMut.END_VOTES)) return false;
#endif
            int[] bi = (int[])bag[AsoK.BAG_I];
            if (Rebuilding(bag)) return false;
            if (rescan) Scan(bag);
            int ready = bi[AsoK.I_G_READY];
            int ended = bi[AsoK.I_G_ENDED];
            int need = (ready + 1) / 2;
            int two = ready < 2 ? ready : 2;
            if (two > need) need = two;
#if !COMPILER_UDONSHARP
            if (AsoMut.Off(bag, AsoMut.VOTE_MINIMUM)) need = 1;
#endif
            // Never true without a vote.
            return ended >= 1 && ended >= need && (ready >= 2 || bi[AsoK.I_G_TRYING] == 0);
        }

        public static bool FailSkip(object[] bag)
        {
            return FailSkip(bag, true);
        }

        private static bool FailSkip(object[] bag, bool rescan)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
#if !COMPILER_UDONSHARP
            if (AsoMut.Off(bag, AsoMut.FAIL_SKIP)) return false;
#endif
            if (Rebuilding(bag)) return false;
            if (rescan) Scan(bag);
            double now = bd[AsoK.D_NOW_LOCAL];
            int active = bi[AsoK.I_G_ACTIVE];
            int ready = bi[AsoK.I_G_READY];
            int failed = bi[AsoK.I_G_FAILED];
            // Skip when everyone failed, when the rest never answered, or when no client was ready for SkipCap seconds.
            bool skip = active > 0 && failed == active;
            if (!skip && ready == 0 && failed > 0 && bi[AsoK.I_G_TRYING] == 0)
            {
                skip = now - bd[AsoK.D_LAST_REPORT_CHANGE] > ((double[])bag[AsoK.BAG_CFG_D])[AsoK.CD_FAIL_QUIET];
            }
            if (!skip && ready == 0 && bd[AsoK.D_EMPTY_SINCE] != AsoK.NO_TIME) skip = now - bd[AsoK.D_EMPTY_SINCE] > SkipCap(bag);
            if (!skip || (CanComeBack(bag) && !AsoAuthority.HasNext(bag))) return false;
            AsoAuthority.Advance(bag, bi[AsoK.I_MEDIA_ID], AsoK.REASON_FAIL, 1);
            return true;
        }

        // Clients keep trying a stream and media that only stalled, so ending it helps nobody unless something else is waiting.
        private static bool CanComeBack(object[] bag)
        {
            int failClass = AsoAuthority.CommonFailClass(bag);
            if (failClass == AsoK.FAIL_STALL) return true;
            return (failClass == AsoK.FAIL_NONE || failClass == AsoK.FAIL_STREAM_OFFLINE) && (Live(bag) || AsoLoad.MainMaybeLive(bag));
        }

        private static bool Live(object[] bag)
        {
            return (((int[])bag[AsoK.BAG_I])[AsoK.I_FLAGS] & AsoK.F_LIVE_HINT) != 0 || ((double[])bag[AsoK.BAG_D])[AsoK.D_DURATION] == -1.0;
        }

        public static double SkipCap(object[] bag)
        {
            double[] cd = (double[])bag[AsoK.BAG_CFG_D];
            double timeout = cd[AsoK.CD_LOAD_TIMEOUT];
            double plan = Live(bag) ? AsoRetry.LivePlanSeconds(timeout, AsoSchedCore.INTERVAL) : AsoRetry.PlanSeconds(timeout, AsoSchedCore.INTERVAL);
            return cd[AsoK.CD_FAIL_SKIP_CAP] > plan ? cd[AsoK.CD_FAIL_SKIP_CAP] : plan;
        }

        public static void Duties(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            double[] cd = (double[])bag[AsoK.BAG_CFG_D];
            if (bi[AsoK.I_ROLE] != AsoK.R_AUTHORITY) return;
            // First, because an old anchor is rewritten for paused, looping and live media too.
            if (bi[AsoK.I_MEDIA_ID] != 0 && AsoTime.Delta(bd[AsoK.D_NOW_SERVER], bd[AsoK.D_ANCHOR_SERVER]) > cd[AsoK.CD_REANCHOR_AFTER]
#if !COMPILER_UDONSHARP
                && !AsoMut.Off(bag, AsoMut.REANCHOR)
#endif
                )
            {
                AsoAuthority.Reanchor(bag);
            }
            // Nothing below runs until another client has addressed this one as owner.
            if (bi[AsoK.I_CONFIRMED] == 0)
            {
                AsoRole.ConfirmCheck(bag);
                return;
            }
            if (!Running(bi)) return;
            Scan(bag);
            TrackReady(bag, false);
            double before = bd[AsoK.D_DURATION];
            bool looped = AsoSync.Looping(bag);
            ResolveDuration(bag, false);
            // The new duration cleared the range: these tallies were made inside the loop, so no end rule may read them.
            if (looped && !AsoSync.Looping(bag)) return;
            // The sticky end votes of the scan depend on the duration.
            if (bd[AsoK.D_DURATION] != before) Scan(bag);
            bi[AsoK.I_DURATION_CONFIRMED] = DurationConfirmed(bag, false) ? 1 : 0;
            bool paused = (bi[AsoK.I_FLAGS] & AsoK.F_PAUSED) != 0;
#if !COMPILER_UDONSHARP
            if (AsoMut.Off(bag, AsoMut.PAUSE_GUARD)) paused = false;
#endif
            if (!paused && FailSkip(bag, false)) return;
            bool rebuilding = Rebuilding(bag);
            if (bi[AsoK.I_PHASE] == AsoK.PHASE_LOADING)
            {
                if ((bi[AsoK.I_FLAGS] & AsoK.F_START_PENDING) == 0)
                {
                    bi[AsoK.I_PHASE] = AsoK.PHASE_PLAYING;
                    AsoAuthority.Touch(bag);
                }
                else if (StartEvidence(bag, false))
                {
                    AsoAuthority.PullInStart(bag);
                    // PullInStart's discontinuity cleared the sticky end votes.
                    Scan(bag);
                }
                // Not in a pause: unplayable media would have its start moved for as long as the pause lasts.
                else if (!paused && !rebuilding)
                {
                    bool held = AsoAuthority.StartHeld(bag);
                    if (bi[AsoK.I_G_ACTIVE] == 0)
                    {
                        if (!held && AsoSync.Elapsed(bag) > -0.5) AsoAuthority.HoldStart(bag);
                    }
                    // The first viewer who enters gets the usual wait.
                    else if (held || AsoSync.Elapsed(bag) > -0.5) AsoAuthority.ExtendStart(bag);
                }
                if (bi[AsoK.I_PHASE] == AsoK.PHASE_LOADING) return;
            }
            if (paused) return;
            // Loops do not end, whether or not the duration is known.
            if (AsoSync.Looping(bag)
#if !COMPILER_UDONSHARP
                && !AsoMut.Off(bag, AsoMut.LOOP_GUARD)
#endif
                ) return;
            int mediaId = bi[AsoK.I_MEDIA_ID];
            double duration = bd[AsoK.D_DURATION];
            if (duration == -1.0)
            {
                // Media taken for live can turn out to have an end. Media with a live hint never ends, and live media never ends by clock.
                if (((bi[AsoK.I_FLAGS] & AsoK.F_LIVE_HINT) == 0
#if !COMPILER_UDONSHARP
                    || AsoMut.Off(bag, AsoMut.LIVE_HINT_GUARD)
#endif
                    ) && EndVotes(bag, false)) AsoAuthority.Advance(bag, mediaId, AsoK.REASON_END, 1);
                return;
            }
            if (EndVotes(bag, false))
            {
                AsoAuthority.Advance(bag, mediaId, AsoK.REASON_END, 1);
                return;
            }
            if (rebuilding || !(duration > 0.0) || (bi[AsoK.I_DURATION_CONFIRMED] == 0
#if !COMPILER_UDONSHARP
                && !AsoMut.Off(bag, AsoMut.CONFIRMED_CLOCK)
#endif
                )) return;
            double position = AsoSync.RawPosition(bag);
            if (position < duration - cd[AsoK.CD_END_EPS]) return;
            if (bi[AsoK.I_G_ENDED] > 0 || position >= duration + cd[AsoK.CD_END_GRACE] * bd[AsoK.D_SPEED])
            {
                AsoAuthority.Advance(bag, mediaId, AsoK.REASON_END, 1);
            }
        }

        private static bool Running(int[] bi)
        {
            return bi[AsoK.I_PHASE] == AsoK.PHASE_LOADING || bi[AsoK.I_PHASE] == AsoK.PHASE_PLAYING;
        }

        private static bool Rebuilding(object[] bag)
        {
            double[] bd = (double[])bag[AsoK.BAG_D];
#if !COMPILER_UDONSHARP
            if (AsoMut.Off(bag, AsoMut.REBUILD_GUARD)) return false;
#endif
            return bd[AsoK.D_NOW_LOCAL] - bd[AsoK.D_BECAME_AT] < ((double[])bag[AsoK.BAG_CFG_D])[AsoK.CD_TALLY_REBUILD];
        }
    }
}
