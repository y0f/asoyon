// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using UnityEditor;

namespace Asoyon.Editor
{
    public static class AsoMenuValidate
    {
        public const string MENU = "Tools/asoyon/Validate Scene";

        [MenuItem(MENU, false, 1)]
        private static void Open()
        {
            AsoValidatorWindow.Open();
        }
    }
}
