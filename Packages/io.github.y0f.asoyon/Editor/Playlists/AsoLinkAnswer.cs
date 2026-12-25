// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
namespace Asoyon.Editor
{
    public sealed class AsoLinkAnswer
    {
        public AsoLinkState State;
        public string Title = "";
        public string Message = "";
        // The site is rate limiting, so the job must stop.
        public bool SlowDown;

        public static AsoLinkAnswer Works(string message = "This link works.")
        {
            return new AsoLinkAnswer { State = AsoLinkState.Works, Message = message };
        }

        public static AsoLinkAnswer Broken(string message)
        {
            return new AsoLinkAnswer { State = AsoLinkState.Broken, Message = message };
        }

        public static AsoLinkAnswer Unknown(string message, bool slowDown = false)
        {
            return new AsoLinkAnswer { Message = message, SlowDown = slowDown };
        }
    }
}
