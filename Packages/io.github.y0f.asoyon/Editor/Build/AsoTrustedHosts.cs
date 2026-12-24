// asoyon by y0f (jonathan)
using System.Collections.Generic;
using System.IO;

namespace Asoyon.Editor
{
    // VRChat's video allowlist, one rule per line in the form AsoHost.Matches reads.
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
