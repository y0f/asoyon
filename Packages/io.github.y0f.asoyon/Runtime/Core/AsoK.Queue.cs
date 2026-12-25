// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
namespace Asoyon.Core
{
    public static partial class AsoK
    {
        public const int SHUFFLE_END = -1;
        public const int SHUFFLE_RESEED = -2;
        public const int ENTRY_BASE_BYTES = 24;
        public const int QUEUE_CAP_MAX = 64;
        public const int HISTORY_CAP_MAX = 32;

        public const int ENTRY_PLAYLIST_BIT = 0x40000000;
        public const int EF_STORED_MASK = EF_LIVE | EF_BACKEND_MASK | EF_PLAYLIST | EF_BAKED_SUBS;
        public const int CORE_SCALAR_BYTES = 120;
        public const int SHUFFLE_N_MAX = 0x40000000;

        public const int RECON_NONE = 0;
        public const int RECON_START = 1;
        public const int RECON_ADVANCE = 2;
        public const int RECON_EFFECT_MASK = 3;
        public const int RECON_MARK_CURRENT = 4;
        public const int RECON_RELEASE = 8;
        public const int RECON_INDEX_SHIFT = 8;

        public const int E_ID = 0;
        public const int E_MAIN = 1;
        public const int E_ALT = 2;
        public const int E_TITLE = 3;
        public const int E_BY = 4;
        public const int E_FLAGS = 5;
        public const int E_SUB = 6;
        public const int E_SUBLANG = 7;

        public const int CT_LIST_NAME = 0;
        public const int CT_LIST_START = 1;
        public const int CT_TRACK_MAIN = 2;
        public const int CT_TRACK_ALT = 3;
        public const int CT_TRACK_TITLE = 4;
        public const int CT_TRACK_FLAGS = 5;
        public const int CT_VARIANT_START = 6;
        public const int CT_VARIANT_URL = 7;
        public const int CT_VARIANT_RULE = 8;
        public const int CT_SUB_START = 9;
        public const int CT_SUB_LANG = 10;
        public const int CT_SUB_LABEL = 11;
        public const int CT_SUB_ASSET = 12;
        public const int CT_SUB_URL = 13;
        public const int CT_COUNT = 14;
    }
}
