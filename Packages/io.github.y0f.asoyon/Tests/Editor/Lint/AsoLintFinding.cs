using System;

namespace Asoyon.Tests
{
    public sealed class AsoLintFinding : IEquatable<AsoLintFinding>
    {
        public readonly string Rule;
        public readonly string Path;
        public readonly int Line;
        public readonly string Message;

        public AsoLintFinding(string rule, string path, int line, string message)
        {
            Rule = rule;
            Path = path;
            Line = line;
            Message = message;
        }

        public bool Equals(AsoLintFinding other)
        {
            return other != null && Rule == other.Rule && Path == other.Path && Line == other.Line && Message == other.Message;
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as AsoLintFinding);
        }

        public override int GetHashCode()
        {
            return (Rule + "|" + Path + "|" + Line + "|" + Message).GetHashCode();
        }

        public override string ToString()
        {
            return Path + "(" + Line + "): " + Rule + " " + Message;
        }
    }
}
