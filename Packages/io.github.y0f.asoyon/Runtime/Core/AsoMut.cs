// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
#if !COMPILER_UDONSHARP
namespace Asoyon.Core
{
    // Simulator only: an id in bag slot SLOT turns that mechanism off for the client. No call of Off may be compiled into Udon.
    internal static class AsoMut
    {
        internal const int SLOT = 384;

        internal const int EPOCH_REAPPLY = 1;
        internal const int ANTI_ENTROPY = 2;
        internal const int FOREIGN_WRITER_GUARD = 3;
        internal const int PENDING_UNTIL_VISIBLE = 4;
        internal const int ENQUEUE_IDEMPOTENT = 5;
        internal const int PLAYING_MARK = 6;
        internal const int RECONCILE_QUEUE = 7;
        internal const int CORE_BEFORE_QUEUE = 8;
        internal const int EXPECT_MEDIA_ID = 9;
        internal const int SOURCE_IDENTITY = 10;
        internal const int DEADLINE_START = 11;
        internal const int END_VOTES = 12;
        internal const int FAIL_SKIP = 13;
        internal const int LIVENESS_TAKEOVER = 14;
        internal const int REPORT_REPEAT = 15;
        internal const int SLOT_BUDGET = 16;
        internal const int STOPPED_LATCH = 17;
        internal const int APPLY_DISCONTINUITY = 18;
        internal const int DRIFT_CHECK = 19;
        internal const int RETURN_TO_HOLD = 20;
        internal const int BACKEND_PARAMS = 21;
        internal const int PAUSE_GUARD = 22;
        internal const int LOOP_GUARD = 23;
        internal const int LIVE_HINT_GUARD = 24;
        internal const int CONFIRMED_CLOCK = 25;
        internal const int VOTE_MINIMUM = 26;
        internal const int EMPTY_SINCE = 27;
        internal const int REBUILD_GUARD = 28;
        internal const int AUTHORITY_PRECHECK = 29;
        internal const int DETECT_FREEZE = 30;
        internal const int PASSIVE_HOLD = 31;
        internal const int HAS_STATE = 32;
        internal const int PAYLOAD_LIMITS = 33;
        internal const int WRAP_DELTA = 34;
        internal const int REANCHOR = 35;
        internal const int DEDUPE_TABLE = 36;
        internal const int COLD_EXPECTATIONS = 37;
        internal const int REQUEST_RESEND = 38;
        internal const int OWNER_SEND = 39;
        internal const int CLAIM_CONFIRM = 40;
        internal const int FOREIGN_STEP_BACK = 41;
        internal const int CHALLENGE_ONCE = 42;
        internal const int LOAD_SERIAL = 43;
        internal const int SEEK_TARGET_TEST = 44;
        internal const int DRIFT_SEEK_LIMIT = 45;
        internal const int WRAP_FROM_TARGET = 46;
        internal const int LOCAL_LIVE = 47;
        internal const int STICKY_VOTES = 48;
        internal const int LOOP_RESTART = 49;
        internal const int WRAP_WATCHDOG = 50;
        internal const int REANCHOR_ON_LOOP_EDIT = 51;
        internal const int DURATION_HYSTERESIS = 52;
        internal const int FOLD_ON_DURATION = 53;
        internal const int TICK_WATCHDOGS = 54;
        internal const int INBOX_RESERVE = 55;
        internal const int PRIVATE_HOLD = 56;
        internal const int PRIVATE_REPORT = 57;
        internal const int EVER_APPLIED = 58;
        internal const int DOUBT = 59;
        internal const int OWNER_ID_GUARD = 60;
        internal const int SAT_CASTS = 61;
        internal const int REPORT_ON_EPOCH = 62;
        internal const int REPORT_REFRESH = 63;
        internal const int UNCONFIRM = 64;
        internal const int NOT_OWNER_ANSWER = 65;
        internal const int REPORT_ON_DISC = 66;
        internal const int COUNT = 66;

        internal static bool Off(object[] bag, int mechanism)
        {
            return ((int[])bag[AsoK.BAG_I])[SLOT] == mechanism;
        }
    }
}
#endif
