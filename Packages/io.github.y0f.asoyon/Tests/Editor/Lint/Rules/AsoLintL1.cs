using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Asoyon.Tests
{
    public sealed class AsoLintL1 : AsoLintRule
    {
        private static readonly HashSet<string> Loops = new HashSet<string> { "Update", "LateUpdate", "FixedUpdate", "PostLateUpdate" };

        public override string Id { get { return "L1"; } }

        public override void Check(AsoLintPass pass, AsoLintFile file)
        {
            foreach (MethodDeclarationSyntax method in AsoLintSyntax.All<MethodDeclarationSyntax>(file.Root))
            {
                string name = method.Identifier.ValueText;
                if (!Loops.Contains(name) || method.ParameterList.Parameters.Count != 0) continue;
                if (AsoLintAllow.Find(AsoLintAllow.FrameLoops, file.Name, name, null) != null) continue;
                pass.Report(this, method, name + " is declared outside the allowlist of per-frame events");
            }
        }
    }
}
