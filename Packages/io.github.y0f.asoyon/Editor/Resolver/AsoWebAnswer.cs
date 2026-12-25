// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
namespace Asoyon.Editor
{
    public sealed class AsoWebAnswer
    {
        // 0 when the site could not be reached; Problem then says why.
        public int Status;
        public string Problem = "";
        public string ContentType = "";
        // Cut at the byte limit of the request.
        public string Text = "";

        public bool Ok
        {
            get { return Status >= 200 && Status < 300; }
        }
    }
}
