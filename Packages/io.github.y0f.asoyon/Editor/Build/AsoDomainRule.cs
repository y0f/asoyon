// asoyon by y0f (jonathan)
using System;
using Asoyon.Core;

namespace Asoyon.Editor
{
    public static class AsoDomainRule
    {
        // AsoHost.Matches compares a rule with a parsed host, so a rule that is no host ("https://a.com", "a.com/x") matches nothing.
        public static bool IsValid(string rule)
        {
            if (rule == null) return false;
            string name = rule.Trim().ToLowerInvariant();
            if (name.StartsWith("*.", StringComparison.Ordinal)) name = name.Substring(2);
            if (name.EndsWith(".", StringComparison.Ordinal)) name = name.Substring(0, name.Length - 1);
            return name.Length > 0 && AsoHost.Host("https://" + name) == name;
        }

        // What a creator probably meant: the host of a pasted link, else the text without spaces.
        public static string Suggest(string rule)
        {
            string text = (rule ?? "").Trim().ToLowerInvariant();
            string host = AsoHost.Host(text) ?? AsoHost.Host("https://" + text);
            return host ?? text;
        }
    }
}
