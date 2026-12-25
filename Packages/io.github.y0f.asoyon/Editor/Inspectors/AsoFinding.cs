// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using UnityEditor;
using Object = UnityEngine.Object;

namespace Asoyon.Editor
{
    public sealed class AsoFinding
    {
        public string Code;
        public MessageType Severity;
        public string Message;
        public AsoConfigTab Tab;
        // Null when the finding concerns the whole scene.
        public AsoConfig Player;
        public Object Target;
        public string FixLabel;
        public Action Fix;
    }
}
