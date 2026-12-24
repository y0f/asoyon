using System.Collections.Generic;

namespace Asoyon.Tests
{
    // A small source set for one rule. A line that ends in //! must be reported, every other line must not.
    public sealed class AsoLintCase
    {
        public const string Marker = "//!";

        private const string UdonHead =
            "using UdonSharp; using UnityEngine; using VRC.SDKBase; using VRC.SDK3.UdonNetworkCalling; using VRC.Udon.Common.Interfaces; using Asoyon.Core;\n"
            + "namespace Asoyon {\n";

        private const string Kernel = @"namespace Asoyon.Core {
    public static class AsoKernel {
        public static bool Post(object[] bag, int ev) { return true; }
        public static int PostRequest(object[] bag, int kind) { return 1; }
        public static int Pending(object[] bag) { return 0; }
        public static int Step(object[] bag) { return 0; }
    }
    public static class AsoK {
        public const int I_REV = 15;
        public const int I_QREV_SEEN = 16;
        public const int I_APPLIED_MEDIA_ID = 65;
        public const int I_COUNT = 300;
    }
}";

        public readonly AsoLintRule Rule;
        public readonly string Name;
        public readonly Dictionary<string, string> Sources = new Dictionary<string, string>();

        public AsoLintCase(AsoLintRule rule, string name)
        {
            Rule = rule;
            Name = name;
            Sources["Runtime/Core/AsoKernel.cs"] = Kernel;
        }

        public AsoLintCase Udon(string file, string body)
        {
            Sources["Runtime/Udon/" + file] = UdonHead + body + "\n}\n";
            return this;
        }

        public AsoLintCase Core(string file, string body)
        {
            Sources["Runtime/Core/" + file] = "namespace Asoyon.Core {\n" + body + "\n}\n";
            return this;
        }

        public AsoLintCase Raw(string path, string text)
        {
            Sources[path] = text;
            return this;
        }

        public List<string> Expected()
        {
            List<string> expected = new List<string>();
            foreach (KeyValuePair<string, string> source in Sources)
            {
                string[] lines = source.Value.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    if (lines[i].TrimEnd().EndsWith(Marker)) expected.Add(source.Key + "(" + (i + 1) + ")");
                }
            }
            expected.Sort(string.CompareOrdinal);
            return expected;
        }

        public override string ToString()
        {
            return Rule.Id + " " + Name;
        }
    }
}
