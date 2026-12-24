using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Asoyon.Tests
{
    public sealed class AsoLintL11 : AsoLintRule
    {
        public override string Id { get { return "L11"; } }

        public override void Check(AsoLintPass pass, AsoLintFile file)
        {
            foreach (SyntaxNode node in file.Root.DescendantNodes())
            {
                ExpressionSyntax indexed = null;
                if (node is ElementAccessExpressionSyntax access) indexed = access.Expression;
                else if (node is ElementBindingExpressionSyntax) indexed = BoundExpression(node);
                if (indexed != null && AsoLintSyntax.IsString(file.Model, indexed))
                {
                    pass.Report(this, node, "a string is indexed; UdonSharp allocates an array per character, convert once with ToCharArray()");
                }
            }
        }

        // The s of s?[i].
        private static ExpressionSyntax BoundExpression(SyntaxNode binding)
        {
            for (SyntaxNode n = binding.Parent; n != null; n = n.Parent)
            {
                if (n is ConditionalAccessExpressionSyntax conditional && conditional.WhenNotNull.Span.Contains(binding.Span)
                    && conditional.WhenNotNull.DescendantNodesAndSelf().First(d => d is ElementBindingExpressionSyntax || d is MemberBindingExpressionSyntax) == binding)
                {
                    return conditional.Expression;
                }
            }
            return null;
        }
    }
}
