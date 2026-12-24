using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Asoyon.Tests
{
    public sealed class AsoLintL6 : AsoLintRule
    {
        public override string Id { get { return "L6"; } }

        public override void Check(AsoLintPass pass, AsoLintFile file)
        {
            if (!file.IsSynced) return;
            foreach (MethodDeclarationSyntax method in AsoLintSyntax.All<MethodDeclarationSyntax>(file.Root))
            {
                string name = method.Identifier.ValueText;
                if (!AsoLintSyntax.Has(method.Modifiers, SyntaxKind.PublicKeyword)) continue;
                if (method.ParameterList.Parameters.Count != 0 || name.StartsWith("_", System.StringComparison.Ordinal)) continue;
                if (AsoLintSyntax.Has(method.Modifiers, SyntaxKind.OverrideKeyword) || pass.Events.Contains(name)) continue;
                pass.Report(this, method, "public " + name + "() can be run by any client as a legacy network event; name it _" + name);
            }
        }
    }
}
