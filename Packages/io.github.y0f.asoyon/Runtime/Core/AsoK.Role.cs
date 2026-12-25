// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
namespace Asoyon.Core
{
    public static partial class AsoK
    {
        public const int R_VIEWER = 0;
        public const int R_CLAIM = 1;
        public const int R_PASSIVE = 2;
        public const int R_AUTHORITY = 3;

        public const int PASSIVE_NO_STATE = 1;
        public const int PASSIVE_WOKE = 2;

        public const int CLAIM_NEW = 0;
        public const int CLAIM_CHALLENGED = 1;

        public const int RF_SUSPENDED = 1;
        public const int RF_MASTER = 2;
        public const int RF_INSTANCE_OWNER = 4;
        public const int RF_ALLOWLISTED = 8;

        public const int SYNC_CORE = 1;
        public const int SYNC_QUEUE = 2;
        public const int SYNC_HISTORY = 4;
        public const int SYNC_ALL = 7;

        public const int TRANSFER_OPEN = 0;
        public const int TRANSFER_STRICT = 1;
        public const int ROSTER_CAP = 128;

        public const int I_ROLE = 256;
        public const int I_HAS_STATE = 257;
        public const int I_PASSIVE_REASON = 258;
        public const int I_FOREIGN_SEEN = 259;
        public const int I_KNOWN_AUTH_ID = 260;
        public const int I_KNOWN_AUTH_SEQ = 261;
        public const int I_OWNER_ID = 262;
        public const int I_ROSTER_COUNT = 263;
        public const int I_BEAT_REV = 264;
        public const int I_BEAT_QREV = 265;
        public const int I_BEAT_HREV = 266;
        public const int I_APPLIED_REV = 267;
        public const int I_APPLIED_QREV = 268;
        public const int I_APPLIED_HREV = 269;
        public const int I_SETTLED = 270;
        public const int I_CORE_EVER_RECEIVED = 271;
        public const int I_FIRST_STEP_DONE = 272;
        public const int I_QUEUE_EVER_RECEIVED = 273;
        public const int I_HISTORY_EVER_RECEIVED = 274;
        public const int I_SELF_BOOT = 275;
        public const int I_CLAIM_REASON = 276;
        public const int I_FOREIGN_APPLIED = 277;
        public const int I_BEAT_AUTH_ID = 278;
        public const int I_BEAT_AUTH_SEQ = 279;
        public const int I_CHALLENGE_ID = 280;
        public const int I_CHALLENGE_SEQ = 281;
        public const int I_DENIED_ID = 282;
        public const int I_DENIED_SEQ = 283;
        public const int I_CONFIRMED = 284;
        public const int I_HEARD_OTHERS = 285;
        public const int I_NEED_CONFIRM = 286;
        public const int I_PREV_OWNER_ID = 287;
        public const int I_CORE_FORCED = 288;
        public const int I_RX_HELD = 289;
        public const int I_PAIR_SPLIT = 290;
        public const int I_LEFT_ENTRY = 291;
        public const int I_LEFT_REV = 295;
        public const int LEFT_CAP = 4;
        public const int I_COPY_REPLACED = 299;
        public const int I_SLEPT_COPY = 300;
        public const int I_ASSUMED = 301;

        public const int D_LAST_STEP_LOCAL = 96;
        public const int D_LAST_STEP_SERVER = 97;
        public const int D_CLAIM_AT = 98;
        public const int D_PASSIVE_SINCE = 99;
        public const int D_BECAME_AT = 100;
        public const int D_LAST_OWNER_SIGNAL = 101;
        public const int D_HOLLOW_AT = 102;
        public const int D_TAKEOVER_AT = 103;
        public const int D_SETTLED_AT = 104;
        public const int D_SYNC_CHECK_AT = 105;
        public const int D_LAST_SYNC_PLEASE = 106;
        public const int D_LAST_BEAT_SENT = 107;
        public const int D_OWNER_MISSING_SINCE = 108;
        public const int D_PASSIVE_HOLD = 109;
        public const int D_DOUBT_SINCE = 110;
        public const int D_UNCONFIRMED_SINCE = 111;
        public const int D_CONFIRM_WAIT = 112;
        public const int D_TOOK_AT = 113;
        public const int D_WOKE_AT = 114;

        public const int RS_ID = 0;
        public const int RS_FLAGS = 1;
        public const int RS_TALLY_STATE = 2;
        public const int RS_TALLY_VALUE = 3;
        public const int RS_TALLY_DISC = 4;
        public const int RS_ENDED_DISC = 5;
        public const int RS_REQ_HIGH = 6;
        public const int RS_REQ_LOW = 7;
        public const int RS_REQ_ID = 8;
        public const int RS_REQ_RESULT = 16;
        public const int RS_THROTTLE_COUNT = 24;
        public const int RS_THROTTLE_ACKED = 25;
        public const int RS_STRIDE = 32;

        public const int RD_FIRST_SEEN = 0;
        public const int RD_SUSPENDED_SINCE = 1;
        public const int RD_THROTTLE_START = 2;
        public const int RD_ENDED_AT = 3;
        public const int RD_STRIDE = 4;
    }
}
