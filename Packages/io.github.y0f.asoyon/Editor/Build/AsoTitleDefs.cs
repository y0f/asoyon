// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.IO;
using UnityEngine;

namespace Asoyon.Editor
{
    // The JSON keys of titles.json are these field names. Without the file no title is fetched.
    [Serializable]
    public sealed class AsoTitleDefs
    {
        public const string DataPath = "Packages/io.github.y0f.asoyon/Runtime/Data/titles.json";

        public string[] defHost = new string[0];
        public string[] defBefore = new string[0];
        public string[] defAfter = new string[0];
        public int[] defMaxChars = new int[0];

        public static AsoTitleDefs Load()
        {
            return File.Exists(DataPath) ? Parse(File.ReadAllText(DataPath)) : new AsoTitleDefs();
        }

        public static AsoTitleDefs Parse(string json)
        {
            AsoTitleDefs defs = JsonUtility.FromJson<AsoTitleDefs>(json);
            int count = defs.defHost.Length;
            if (defs.defBefore.Length != count || defs.defAfter.Length != count || defs.defMaxChars.Length != count)
            {
                throw new FormatException("[asoyon] " + DataPath + " has columns of different length");
            }
            return defs;
        }
    }
}
