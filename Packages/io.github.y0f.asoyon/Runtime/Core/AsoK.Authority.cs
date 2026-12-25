// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
namespace Asoyon.Core
{
    public static partial class AsoK
    {
        public const int REASON_END = 0;
        public const int REASON_FAIL = 1;
        public const int REASON_SKIP = 2;

        public const int P_WAIT_ACK = 0;
        public const int P_WAIT_STATE = 1;

        public const int ENTRY_FROM_ARGS = 0;
        public const int ENTRY_FROM_QUEUE = 1;
        public const int ENTRY_FROM_HISTORY = 2;
        public const int ENTRY_FROM_PLAYLIST = 3;
        public const int ENTRY_CURRENT = 4;

        public const int PENDING_CAP = 8;
        public const int STAGE_CAP = 4;
        public const int DEDUPE_RING = 8;
        public const int THROTTLE_COUNT = 10;
        public const double THROTTLE_WINDOW = 5.0;

        public const int I_FAIL_STREAK = 192;
        public const int I_SYNC_MASK = 193;
        public const int I_CORE_CHANGED = 194;
        public const int I_QUEUE_CHANGED = 195;
        public const int I_HISTORY_CHANGED = 196;
        public const int I_DURATION_CONFIRMED = 197;
        public const int I_PENDING_COUNT = 198;
        public const int I_STAGE_COUNT = 199;
        public const int I_LAST_REFUSAL = 200;

        public const int D_LOAD_START_LOCAL = 64;
        public const int D_LAST_REPORT_CHANGE = 65;
        public const int D_FIRST_READY_LOCAL = 66;
        public const int D_OWN_DUR_STABLE_SINCE = 67;
        public const int D_LAST_CORE_SER = 68;
        public const int D_LAST_QUEUE_SER = 69;
        public const int D_LAST_HIST_SER = 70;
        public const int D_CORE_OUTSTANDING = 71;
        public const int D_LAST_SPEED_CHANGE = 72;
        public const int D_EMPTY_SINCE = 73;

        public const int P_REQ_ID = 0;
        public const int P_KIND = 1;
        public const int P_STATE = 2;
        public const int P_TRIES = 3;
        public const int P_DEFERRALS = 4;
        public const int P_NOT_OWNER = 5;
        public const int P_ACKED_OK = 6;
        public const int P_QUEUE_OUT = 7;
        public const int P_ARG = 8;
        public const int P_STRIDE = 16;

        public const int PD_FIRST_SENT = 0;
        public const int PD_SENT = 1;
        public const int PD_WAIT = 2;
        public const int PD_BACKOFF = 3;
        public const int PD_QUEUE_AT = 4;
        public const int PD_ARG = 5;
        public const int PD_STRIDE = 9;

        public const int PO_STRIDE = 6;

        public const int ST_CALLER = 0;
        public const int ST_FLAGS = 1;
        public const int ST_KIND = 2;
        public const int ST_REQ_ID = 3;
        public const int ST_ARG = 4;
        public const int ST_COLD = 8;
        public const int ST_STRIDE = 12;

        public const int SD_ARG = 0;
        public const int SD_STAGED_AT = 3;
        public const int SD_STRIDE = 4;

        public const int SO_STRIDE = 6;

        public const int CH_STAMP = 1;
        public const int CH_SEND = 2;

        public const int LC_NET_BYTES = 200;
        public const int LC_MEDIA_ADVANCE = 201;

        public const int I_GUARDS = 201;
        public const int I_REQ_COLD = 202;
        public const int I_IN_HANDLE = 203;
        public const int I_SEND_AFTER_HANDLE = 204;
        public const int I_OWN_DUR_MS = 205;

        public const int I_G_ACTIVE = 210;
        public const int I_G_READY = 211;
        public const int I_G_TRYING = 212;
        public const int I_G_FAILED = 213;
        public const int I_G_ENDED = 214;
        public const int I_G_LIVE = 215;
        public const int I_G_OWN_IN = 216;
        public const int I_G_OWN_MS = 217;
        public const int I_G_LONGEST_MS = 218;
        public const int I_G_SHORTEST_MS = 219;
        public const int I_G_POSITIVE = 220;
        public const int I_G_AGREED_MS = 221;
        public const int I_G_AGREED_N = 222;

        public const int I_REV_OUT = 223;
        public const int I_QREV_OUT = 224;
        public const int I_HREV_OUT = 225;
        public const int I_REV_SENT = 226;
        public const int I_QREV_SENT = 227;
        public const int I_HREV_SENT = 228;

        public const int D_CORE_RETRY_AT = 74;
    }
}
