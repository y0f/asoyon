// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System.Collections.Generic;
using System.IO;

namespace Asoyon.Editor
{
    // VRChat's video allowlist, one AsoHost.Matches rule per line.
    public static class AsoTrustedHosts
    {
        public const string DataPath = "Packages/io.github.y0f.asoyon/Runtime/Data/hosts.txt";

        public static string[] Load()
        {
            return Parse(File.ReadAllText(DataPath));
        }

        public static string[] Parse(string text)
        {
            List<string> rules = new List<string>();
            foreach (string line in text.Split('\n'))
            {
                string rule = line.Trim();
                if (rule.Length > 0 && rule[0] != '#') rules.Add(rule);
            }
            return rules.ToArray();
        }
    }
}
