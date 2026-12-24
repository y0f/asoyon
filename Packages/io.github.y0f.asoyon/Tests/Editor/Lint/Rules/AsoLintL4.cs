using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Asoyon.Tests
{
    public sealed class AsoLintL4 : AsoLintRule
    {
        private static readonly HashSet<string> Hot = new HashSet<string> { "_T_Tick", "_Pump", "_PollTexture", "_OnCuePoll" };
        private static readonly System.Text.RegularExpressions.Regex Marker =
            new System.Text.RegularExpressions.Regex(@"^//\s*aso-lint:\s*hot\b");

        public override string Id { get { return "L4"; } }

        public override void Check(AsoLintPass pass, AsoLintFile file)
        {
            foreach (MethodDeclarationSyntax method in AsoLintSyntax.All<MethodDeclarationSyntax>(file.Root))
            {
                string name = method.Identifier.ValueText;
                if (!(file.IsUdon && Hot.Contains(name)) && !IsMarked(method)) continue;
                foreach (SyntaxNode node in method.DescendantNodes())
                {
                    string what = Allocation(file.Model, node);
                    if (what != null) pass.Report(this, node, what + " in the hot method " + name);
                }
            }
        }

        public static bool IsMarked(MethodDeclarationSyntax method)
        {
            return method.GetLeadingTrivia().Any(t => t.IsKind(SyntaxKind.SingleLineCommentTrivia) && Marker.IsMatch(t.ToString()));
        }

        private static string Allocation(SemanticModel model, SyntaxNode node)
        {
            switch (node)
            {
                case InterpolatedStringExpressionSyntax _:
                    return "string interpolation";
                case BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.AddExpression):
                    return AsoLintSyntax.IsString(model, binary) && !AsoLintSyntax.IsConstant(model, binary) ? "string concatenation" : null;
                case AssignmentExpressionSyntax assignment when assignment.IsKind(SyntaxKind.AddAssignmentExpression):
                    return AsoLintSyntax.IsString(model, assignment) ? "string concatenation" : null;
                case InvocationExpressionSyntax call:
                    string name = AsoLintSyntax.InvokedName(call);
                    if (name == "ToString") return "ToString";
                    return AsoLintSyntax.IsStringBuilder(AsoLintSyntax.Method(model, call), call) ? "string." + name : null;
                default:
                    return null;
            }
        }
    }
}
