// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
namespace Asoyon.Core
{
    public static partial class AsoK
    {
        public const int EV_INIT = 1;
        public const int EV_ENABLE = 2;
        public const int EV_TIMER = 3;
        public const int EV_CORE_RECEIVED = 4;
        public const int EV_QUEUE_RECEIVED = 5;
        public const int EV_HISTORY_RECEIVED = 6;
        public const int EV_POST_SERIALIZE = 7;
        public const int EV_ROSTER = 8;
        public const int EV_LOCAL_RESUME = 9;
        public const int EV_LOCAL_REQUEST = 10;
        public const int EV_REQUEST = 11;
        public const int EV_VERDICT = 12;
        public const int EV_SEND_DEFERRED = 13;
        public const int EV_ACK = 14;
        public const int EV_NET_REPORT = 15;
        public const int EV_NET_BEAT = 16;
        public const int EV_NET_SYNC_PLEASE = 17;
        public const int EV_BACKEND_READY = 18;
        public const int EV_BACKEND_START = 19;
        public const int EV_BACKEND_ERROR = 20;
        public const int EV_BACKEND_END = 21;
        public const int EV_BACKEND_LOOP = 22;
        public const int EV_BACKEND_TEXTURE = 23;
        public const int EV_SLOT_GRANTED = 24;
        public const int EV_USER = 25;

        public const int CMD_SERIALIZE_CORE = 1;
        public const int CMD_SERIALIZE_QUEUE = 2;
        public const int CMD_SERIALIZE_HISTORY = 3;
        public const int CMD_TAKE_OWNERSHIP = 4;
        public const int CMD_SEND_REQUEST = 5;
        public const int CMD_SEND_ACK = 6;
        public const int CMD_SEND_REPORT = 7;
        public const int CMD_SEND_BEAT = 8;
        public const int CMD_SEND_SYNC_PLEASE = 9;
        public const int CMD_RUN_GUARDS = 10;
        public const int CMD_LOAD_REQUEST = 11;
        public const int CMD_LOAD_CANCEL = 12;
        public const int CMD_BACKEND_SELECT = 13;
        public const int CMD_BACKEND_LOAD = 14;
        public const int CMD_BACKEND_PLAY = 15;
        public const int CMD_BACKEND_PAUSE = 16;
        public const int CMD_BACKEND_STOP = 17;
        public const int CMD_BACKEND_SEEK = 18;
        public const int CMD_BACKEND_SPEED = 19;
        public const int CMD_BACKEND_LOOP = 20;
        public const int CMD_SLOT_RESULT = 21;
        public const int CMD_TIMER = 22;
        public const int CMD_OUTPUT_STATE = 23;
        public const int CMD_LOCAL_STATE = 24;
        public const int CMD_RAISE = 25;
        public const int CMD_REQUEST_RESULT = 26;
        public const int CMD_LOG = 27;

        public const int T_TICK = 0;
        public const int T_HOLD = 1;
        public const int T_WRAP = 2;
        public const int T_RETRY = 3;
        public const int T_REPORT = 4;
        public const int T_FLUSH = 5;
        public const int T_SPEED = 6;
        public const int T_COUNT = 7;

        public const int RAISE_MEDIA_CHANGED = 1;
        public const int RAISE_LOADING = 2;
        public const int RAISE_READY = 3;
        public const int RAISE_PLAY = 4;
        public const int RAISE_PAUSE = 5;
        public const int RAISE_SEEK = 6;
        public const int RAISE_END = 7;
        public const int RAISE_STOP = 8;
        public const int RAISE_ERROR = 9;
        public const int RAISE_RETRY = 10;
        public const int RAISE_LIVE_CHANGED = 11;
        public const int RAISE_DURATION_CHANGED = 12;
        public const int RAISE_SPEED_CHANGED = 13;
        public const int RAISE_REPEAT_CHANGED = 14;
        public const int RAISE_AB_CHANGED = 15;
        public const int RAISE_VIDEO_MODE_CHANGED = 16;
        public const int RAISE_LOCK_CHANGED = 17;
        public const int RAISE_AUTHORITY_CHANGED = 18;
        public const int RAISE_QUEUE_CHANGED = 19;
        public const int RAISE_TITLE_CHANGED = 20;
        public const int RAISE_LOCAL_STATE_CHANGED = 21;
        public const int RAISE_SUBTITLE_TRACKS_CHANGED = 22;
        public const int RAISE_LOOP = 23;
        public const int RAISE_SWITCH_FAILED = 24;

        public const int SAMPLE_READY = 1;
        public const int SAMPLE_PLAYING = 2;
        public const int SAMPLE_SETTLED = 4;
        public const int SAMPLE_CLOGGED = 8;
        public const int SAMPLE_SPEED_FIXED = 16;
        public const int SAMPLE_OFF = 32;

        public const int INBOX_CAP = 32;
        public const int INBOX_RESERVE = 8;
        public const int CMD_CAP = 32;
        public const int PUMP_MAX = 64;
        public const int ARG_I = 8;
        public const int ARG_D = 4;
        public const int ARG_O = 6;

        public const int LOAD_IS_RETRY = 1;
        public const int LOAD_ENSURE_ONLY = 2;

        public const int LOG_INFO = 0;
        public const int LOG_WARN = 1;
        public const int LOG_ERROR = 2;
        public const int LOG_VERBOSE = 3;

        public const int I_INBOX_HEAD = 320;
        public const int I_INBOX_COUNT = 321;
        public const int I_TIMER_ARMED = 322;
        public const int I_CMD_COUNT = 329;
        public const int I_INBOX_TICK = 330;
        public const int I_INBOX_DROPPED = 331;
        public const int I_CMD_DROPPED = 332;
        public const int I_SPILL_COUNT = 333;
        public const int I_SPILL = 336;
        public const int I_TIMER_AGAIN = 368;

        public const int D_TIMER_DUE = 128;
        public const int D_SPILL = 135;

        public const int INBOX_STRIDE = ARG_I + 1;
        public const int COMMAND_STRIDE = 4;
        public const int SPILL_CAP = 8;
        public const double TIMER_EARLY = 0.05;

        // CMD_LOG code ids. 1 to 63 kernel, 64 to 127 AsoK.Sync.cs, 128 to 199 AsoK.Log.cs, 200 to 255 AsoK.Authority.cs.
        public const int LC_KERNEL_INBOX_FULL = 1;
        public const int LC_KERNEL_CMD_FULL = 2;
        public const int LC_KERNEL_BAD_CORE = 3;
    }
}
