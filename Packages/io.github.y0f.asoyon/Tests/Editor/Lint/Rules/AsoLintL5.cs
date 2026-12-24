using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Asoyon.Tests
{
    public sealed class AsoLintL5 : AsoLintRule
    {
        public const string NetFile = "AsoPlayer.Net.cs";

        public override string Id { get { return "L5"; } }

        public override void Check(AsoLintPass pass, AsoLintFile file)
        {
            foreach (AttributeSyntax attribute in AsoLintSyntax.All<AttributeSyntax>(file.Root))
            {
                if (!AsoLintSyntax.IsAttribute(attribute, "NetworkCallable")) continue;
                MethodDeclarationSyntax method = attribute.Parent.Parent as MethodDeclarationSyntax;
                if (!file.IsUdon || file.Name != NetFile)
                {
                    pass.Report(this, attribute, "[NetworkCallable] appears only in " + NetFile);
                }
                else if (method == null || !method.Identifier.ValueText.StartsWith("Net", System.StringComparison.Ordinal))
                {
                    pass.Report(this, attribute, "[NetworkCallable] is only for methods named Net*");
                }
            }
        }
    }
}
