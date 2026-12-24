// asoyon by y0f (jonathan)
using System;
using System.IO;
using UnityEngine;

namespace Asoyon.Editor
{
    // Runtime/Data/titles.json, whose keys are the fields of AsoTitles. Without the file no title is fetched.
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
