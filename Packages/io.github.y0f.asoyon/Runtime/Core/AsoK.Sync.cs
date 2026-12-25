// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
namespace Asoyon.Core
{
    public static partial class AsoK
    {
        public const int USER_OFFSET = 1;
        public const int USER_RESYNC = 2;
        public const int USER_RELOAD = 3;
        public const int USER_BACKEND = 4;
        public const int USER_VARIANT = 5;
        public const int USER_URL_CHOICE = 6;
        public const int USER_FOLLOW = 7;
        public const int USER_LOCAL_PAUSE = 8;
        public const int USER_LOCAL_SEEK = 9;
        public const int USER_AWAY = 10;

        public const int I_LOCAL = 64;
        public const int I_APPLIED_MEDIA_ID = 65;
        public const int I_APPLIED_DISC_SEQ = 66;
        public const int I_APPLIED_RELOAD_SEQ = 67;
        public const int I_APPLIED_HINTS = 68;
        public const int I_OUT_TICKS = 69;
        public const int I_MISS_COUNT = 70;
        public const int I_SYNC_GAVE_UP = 71;
        public const int I_LANDING_CHECK_PENDING = 72;
        public const int I_FOLLOW_SHARED = 73;
        public const int I_LIVE_PAUSED = 74;
        public const int I_SPEED_RELOAD_PENDING = 75;
        public const int I_HAS_TEXTURE = 76;
        public const int I_OUT_STATE = 77;
        public const int I_SAMPLE_FLAGS = 78;
        public const int I_PLATFORM = 79;
        public const int I_LOCAL_PAUSED = 80;
        public const int I_LOCAL_LIVE = 81;
        public const int I_DRIFT_SEEKS = 82;
        public const int I_PREV_PAUSED = 83;
        public const int I_SYNC_INIT = 84;
        public const int I_SEEN_MEDIA_ID = 85;
        public const int I_SEEN_DISC_SEQ = 86;
        public const int I_SEEN_PHASE = 87;
        public const int I_SEEN_FLAGS = 88;
        public const int I_SEEN_TITLE = 89;
        public const int I_SEEN_SUBS = 90;
        public const int I_LEAD_LEARNED = 91;
        public const int I_AWAY = 92;

        public const int D_NOW_SERVER = 16;
        public const int D_NOW_LOCAL = 17;
        public const int D_SAMPLE_POS = 18;
        public const int D_SAMPLE_DUR = 19;
        public const int D_USER_OFFSET = 20;
        public const int D_LOCAL_DURATION = 21;
        public const int D_TOL = 22;
        public const int D_SEEK_LEAD = 23;
        public const int D_SEEK_TARGET = 24;
        public const int D_SEEK_ISSUED_AT = 25;
        public const int D_SEEK_SETTLE_UNTIL = 26;
        public const int D_SEEK_COOLDOWN_UNTIL = 27;
        public const int D_LAST_POS = 28;
        public const int D_BUFFER_SINCE = 29;
        public const int D_HEALTHY_SINCE = 30;
        public const int D_PLAY_STARTED_AT = 31;
        public const int D_ENDED_AT = 32;
        public const int D_DUR_AT_READY = 33;
        public const int D_POS_AT_READY = 34;
        public const int D_PREV_TARGET = 35;
        public const int D_PREV_RATE = 41;
        public const int D_DRIFT_WINDOW_START = 36;
        public const int D_SEEN_SPEED = 37;
        public const int D_SEEN_DURATION = 38;
        public const int D_SEEN_AB_START = 39;
        public const int D_SEEN_AB_END = 40;
        public const int D_OTHER_SEEK_LEAD = 42;

        public const int LC_SYNC_SEEK = 64;
        public const int LC_SYNC_GAVE_UP = 65;

        public const int SEEK_DRIFT = 0;
        public const int SEEK_WRAP = 1;
    }
}
