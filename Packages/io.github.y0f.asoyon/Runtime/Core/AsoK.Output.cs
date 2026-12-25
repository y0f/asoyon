// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
namespace Asoyon.Core
{
    public static partial class AsoK
    {
        public const int SCREEN_DIRECT = 0;
        public const int SCREEN_OUTPUT_TEXTURE = 1;

        public const int FIT_DEFAULT = -1;
        public const int FIT_CONTAIN = 0;
        public const int FIT_COVER = 1;
        public const int FIT_STRETCH = 2;

        public const int KIND_FLAT = 0;
        public const int KIND_SPHERE = 1;

        public const int STEREO_NONE = 0;
        public const int STEREO_SBS = 1;
        public const int STEREO_SBS_SWAPPED = 2;
        public const int STEREO_OU = 3;
        public const int STEREO_OU_SWAPPED = 4;

        public const int PROJECTION_FLAT = 0;
        public const int PROJECTION_360 = 1;
        public const int PROJECTION_180 = 2;

        public const int TEX_STANDBY = 0;
        public const int TEX_LOADING = 1;
        public const int TEX_ERROR = 2;
        public const int TEX_BLOCKED = 3;
        public const int TEX_RATE_LIMITED = 4;
        public const int TEX_AUDIO_ONLY = 5;
    }
}
