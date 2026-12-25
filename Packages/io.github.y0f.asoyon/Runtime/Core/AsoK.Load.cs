// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
namespace Asoyon.Core
{
    public static partial class AsoK
    {
        public const int REP_NONE = 0;
        public const int REP_TRYING = 1;
        public const int REP_READY = 2;
        public const int REP_FAILED = 3;
        public const int REP_ENDED = 4;
        public const int REP_AWAY = 5;

        public const int SLOT_READY = 0;
        public const int SLOT_ERROR = 1;
        public const int SLOT_RATE_LIMITED = 2;
        public const int SLOT_TIMEOUT = 3;
        public const int SLOT_ABANDONED = 4;
        public const int SLOT_DECLINED = 5;

        public const int PRIO_USER = 0;
        public const int PRIO_ACTIVE = 1;
        public const int PRIO_RETRY = 2;
        public const int PRIO_BACKGROUND = 3;

        public const int PLAN_RETRY = 1;
        public const int PLAN_OTHER_BACKEND = 2;
        public const int PLAN_USE_ALT = 4;
        public const int PLAN_COSTS_ATTEMPT = 8;
        public const int PLAN_REPORT_FAILED = 16;
        public const int PLAN_RAISE_ERROR = 32;
        public const int PLAN_CLASS_SHIFT = 8;
        public const int PLAN_BACKOFF_SHIFT = 12;

        public const int I_LOAD_SERIAL = 128;
        public const int I_LOAD_MEDIA_ID = 129;
        public const int I_ATTEMPT = 130;
        public const int I_STALL_COUNT = 131;
        public const int I_RATE_LIMITED_RUN = 132;
        public const int I_RETRY_BACKEND = 133;
        public const int I_RETRY_URL_SLOT = 134;
        public const int I_LOCAL_FAIL_CLASS = 135;
        public const int I_REPORT_MEDIA_ID = 136;
        public const int I_REPORT_STATE = 137;
        public const int I_REPORT_VALUE = 138;
        public const int I_REPORT_DISC = 139;
        public const int I_REPORTED_AUTH_ID = 140;
        public const int I_REPORTED_AUTH_SEQ = 141;
        public const int I_URL_HASH = 142;
        public const int I_ACTIVE_BACKEND = 143;
        public const int I_URL_CHOICE = 144;
        public const int I_LOCAL_BACKEND = 145;
        public const int I_VARIANT_RES = 146;
        public const int I_VARIANT_LOWLAT = 147;
        public const int I_PICKED_URL_SLOT = 148;
        public const int I_DEAD_NEXT = 149;
        public const int I_PICKED_BACKEND = 150;
        public const int I_IN_EDITOR = 151;
        public const int I_BACKEND_MASK = 152;
        public const int I_WAIT_PRIO = 153;
        public const int I_WAIT_FLAGS = 154;
        public const int I_VARIANT_PENDING = 155;
        public const int I_PICKED_VARIANT = 156;
        public const int I_DEFAULT_RES = 157;
        public const int I_DEFAULT_LOWLAT = 158;
        public const int I_SWITCH_BACK = 159;
        public const int I_SWITCH_CHOICE = 160;

        public const int D_LOAD_ISSUED_AT = 48;
        public const int D_REPORT_SENT_AT = 49;
        public const int D_REPORT_REFRESH_AT = 50;
        public const int D_WAIT_SLOT_SINCE = 51;
        public const int D_LOADED_SPEED = 52;
        public const int D_RESUME_AT = 53;
    }
}
