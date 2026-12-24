using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Asoyon.Tests
{
    public sealed class AsoLintL2 : AsoLintRule
    {
        private const string Call = "SendCustomEventDelayedFrames";

        private readonly AsoLintAllow[] _allowed;

        public AsoLintL2() : this(AsoLintAllow.DelayedFrames) { }

        public AsoLintL2(AsoLintAllow[] allowed)
        {
            _allowed = allowed;
        }

        public override string Id { get { return "L2"; } }

        public override void Check(AsoLintPass pass, AsoLintFile file)
        {
            List<InvocationExpressionSyntax> sites = AsoLintSyntax.All<InvocationExpressionSyntax>(file.Root)
                .Where(c => AsoLintSyntax.InvokedName(c) == Call).ToList();
            foreach (InvocationExpressionSyntax site in sites)
            {
                string method = AsoLintSyntax.MemberName(site);
                string target = Target(site);
                if (target == null)
                {
                    pass.Report(this, site, Call + " must name its event with nameof or a literal");
                    continue;
                }
                AsoLintAllow entry = AsoLintAllow.Find(_allowed, file.Name, method, target);
                if (entry == null)
                {
                    pass.Report(this, site, Call + "(" + target + ") in " + (method ?? "?") + " is not on the allowlist");
                }
                else if (!entry.Bounded && Reaches(sites, target, method))
                {
                    pass.Report(this, site, (method ?? "?") + " schedules itself every frame and its allowlist entry does not say the loop is bounded");
                }
            }
        }

        private static string Target(InvocationExpressionSyntax site)
        {
            SeparatedSyntaxList<ArgumentSyntax> arguments = site.ArgumentList.Arguments;
            return arguments.Count == 0 ? null : AsoLintSyntax.EventName(arguments[0].Expression);
        }

        // True when the event scheduled from 'from' leads back to 'to' through delayed-frame events of this file.
        private static bool Reaches(List<InvocationExpressionSyntax> sites, string from, string to)
        {
            HashSet<string> seen = new HashSet<string>();
            Stack<string> open = new Stack<string>();
            open.Push(from);
            while (open.Count > 0)
            {
                string method = open.Pop();
                if (method == to) return true;
                if (!seen.Add(method)) continue;
                foreach (InvocationExpressionSyntax site in sites)
                {
                    string next = Target(site);
                    if (next != null && AsoLintSyntax.MemberName(site) == method) open.Push(next);
                }
            }
            return false;
        }
    }
}
