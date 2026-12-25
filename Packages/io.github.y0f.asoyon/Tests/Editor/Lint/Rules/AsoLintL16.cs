using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Asoyon.Tests
{
    public sealed class AsoLintL16 : AsoLintRule
    {
        private const string Player = "VRC.SDKBase.VRCPlayerApi";

        public override string Id { get { return "L16"; } }

        public override void Check(AsoLintPass pass, AsoLintFile file)
        {
            SemanticModel model = file.Model;
            foreach (SyntaxNode node in file.Root.DescendantNodes())
            {
                if (node is InvocationExpressionSyntax call && AsoLintSyntax.InvokedName(call) == "GetOwner" && IsOn(model, call, "Networking")
                    && AsoLintSyntax.MemberName(call) != "_OwnerId")
                {
                    pass.Report(this, node, "Networking.GetOwner is called only in _OwnerId(), which tests the result");
                }

                ExpressionSyntax receiver = Receiver(node);
                if (receiver == null || !AsoLintSyntax.Is(AsoLintSyntax.Type(model, receiver), Player)) continue;
                if (model.GetSymbolInfo(receiver).Symbol is ITypeSymbol) continue;
                if (IsChecked(model, node, receiver)) continue;
                pass.Report(this, node, "a member of " + receiver + " is read before Utilities.IsValid(" + receiver
                    + "); an invalid VRCPlayerApi throws and halts the behaviour");
            }
        }

        private static bool IsOn(SemanticModel model, InvocationExpressionSyntax call, string type)
        {
            IMethodSymbol method = AsoLintSyntax.Method(model, call);
            return method != null ? method.ContainingType.Name == type : AsoLintSyntax.ReceiverName(call) == type;
        }

        // The p of p.member and of p?.member.
        private static ExpressionSyntax Receiver(SyntaxNode node)
        {
            if (node is MemberAccessExpressionSyntax access) return AsoLintSyntax.Strip(access.Expression);
            if (node is ConditionalAccessExpressionSyntax conditional) return AsoLintSyntax.Strip(conditional.Expression);
            return null;
        }

        private static bool IsChecked(SemanticModel model, SyntaxNode read, ExpressionSyntax receiver)
        {
            SyntaxNode member = AsoLintSyntax.Member(read);
            if (member == null) return false;
            ISymbol variable = Variable(model, receiver);
            List<ISymbol> parts = receiver.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>()
                .Select(n => Variable(model, n)).Where(s => s != null).ToList();
            foreach (InvocationExpressionSyntax call in AsoLintSyntax.All<InvocationExpressionSyntax>(member))
            {
                if (call.Span.End > read.SpanStart || AsoLintSyntax.InvokedName(call) != "IsValid" || !IsOn(model, call, "Utilities")) continue;
                if (call.ArgumentList.Arguments.Count != 1) continue;
                ExpressionSyntax tested = AsoLintSyntax.Strip(call.ArgumentList.Arguments[0].Expression);
                bool same = variable != null
                    ? SymbolEqualityComparer.Default.Equals(variable, Variable(model, tested))
                    : SyntaxFactory.AreEquivalent(tested, receiver);
                if (same && !IsWrittenBetween(model, member, parts, call, read)) return true;
            }
            return false;
        }

        private static ISymbol Variable(SemanticModel model, ExpressionSyntax expression)
        {
            if (!(expression is IdentifierNameSyntax)) return null;
            ISymbol symbol = model.GetSymbolInfo(expression).Symbol;
            return symbol is ILocalSymbol || symbol is IParameterSymbol || symbol is IFieldSymbol ? symbol : null;
        }

        // A write to anything the tested expression names, after the test and before the read. In a loop that does not contain
        // the test, a write below the read also comes before the read of the next turn.
        private static bool IsWrittenBetween(SemanticModel model, SyntaxNode member, List<ISymbol> parts, SyntaxNode test, SyntaxNode read)
        {
            SyntaxNode loop = read.Ancestors().TakeWhile(n => n != member).LastOrDefault(n => IsLoop(n) && !n.Span.Contains(test.Span));
            foreach (SyntaxNode node in member.DescendantNodes())
            {
                ExpressionSyntax target = Written(node);
                if (target == null) continue;
                bool between = node.SpanStart >= test.Span.End && node.SpanStart < read.SpanStart;
                if (!between && (loop == null || !loop.Span.Contains(node.Span))) continue;
                while (target is ElementAccessExpressionSyntax element) target = AsoLintSyntax.Strip(element.Expression);
                if (target is MemberAccessExpressionSyntax access && access.Expression is ThisExpressionSyntax) target = access.Name;
                ISymbol written = Variable(model, target);
                if (written != null && parts.Any(p => SymbolEqualityComparer.Default.Equals(p, written))) return true;
            }
            return false;
        }

        private static ExpressionSyntax Written(SyntaxNode node)
        {
            switch (node)
            {
                case AssignmentExpressionSyntax assignment: return AsoLintSyntax.Strip(assignment.Left);
                case PrefixUnaryExpressionSyntax prefix when prefix.IsKind(SyntaxKind.PreIncrementExpression) || prefix.IsKind(SyntaxKind.PreDecrementExpression):
                    return AsoLintSyntax.Strip(prefix.Operand);
                case PostfixUnaryExpressionSyntax postfix when postfix.IsKind(SyntaxKind.PostIncrementExpression) || postfix.IsKind(SyntaxKind.PostDecrementExpression):
                    return AsoLintSyntax.Strip(postfix.Operand);
                case ArgumentSyntax argument when !argument.RefKindKeyword.IsKind(SyntaxKind.None) && !argument.RefKindKeyword.IsKind(SyntaxKind.InKeyword):
                    return AsoLintSyntax.Strip(argument.Expression);
                default: return null;
            }
        }

        private static bool IsLoop(SyntaxNode node)
        {
            return node is WhileStatementSyntax || node is DoStatementSyntax || node is ForStatementSyntax || node is CommonForEachStatementSyntax;
        }
    }
}
