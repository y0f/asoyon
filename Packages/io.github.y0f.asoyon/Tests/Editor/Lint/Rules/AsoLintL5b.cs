using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Asoyon.Tests
{
    public sealed class AsoLintL5b : AsoLintRule
    {
        private const string Call = "SendCustomNetworkEvent";
        private const string Prefix = "_Send";

        public override string Id { get { return "L5b"; } }

        public override void Check(AsoLintPass pass, AsoLintFile file)
        {
            Dictionary<string, string> senders = new Dictionary<string, string>();
            foreach (InvocationExpressionSyntax site in AsoLintSyntax.All<InvocationExpressionSyntax>(file.Root))
            {
                if (file.IsUdon) CheckCaller(pass, file, site);
                if (AsoLintSyntax.InvokedName(site) != Call) continue;
                MethodDeclarationSyntax sender = AsoLintSyntax.Member(site) as MethodDeclarationSyntax;
                if (!file.IsUdon || file.Name != AsoLintL5.NetFile || sender == null || !IsPrivate(sender)
                    || !sender.Identifier.ValueText.StartsWith(Prefix, System.StringComparison.Ordinal))
                {
                    pass.Report(this, site, Call + " is called only in private _Send* methods of " + AsoLintL5.NetFile);
                    continue;
                }
                CheckSender(pass, file, site, sender, senders);
                CheckUnchanged(pass, file, sender);
            }
        }

        // The null of "no argument is null" enters one call up: a sender only hands its parameters on.
        private void CheckCaller(AsoLintPass pass, AsoLintFile file, InvocationExpressionSyntax call)
        {
            string name = AsoLintSyntax.InvokedName(call);
            if (name == null || !name.StartsWith(Prefix, System.StringComparison.Ordinal)) return;
            IMethodSymbol sender = AsoLintSyntax.Method(file.Model, call);
            if (sender == null ? !file.IsPlayer : sender.ContainingType.Name != "AsoPlayer") return;
            foreach (ArgumentSyntax argument in call.ArgumentList.Arguments)
            {
                ExpressionSyntax value = AsoLintSyntax.Strip(argument.Expression);
                bool isDefault = value.IsKind(SyntaxKind.DefaultLiteralExpression) || value is DefaultExpressionSyntax;
                if (!value.IsKind(SyntaxKind.NullLiteralExpression) && !isDefault) continue;
                ITypeSymbol type = file.Model.GetTypeInfo(value).ConvertedType;
                if (isDefault && type != null && type.IsValueType) continue;
                pass.Report(this, argument, name + " is given null; send \"\" or VRCUrl.Empty");
            }
        }

        private void CheckUnchanged(AsoLintPass pass, AsoLintFile file, MethodDeclarationSyntax sender)
        {
            foreach (SyntaxNode node in sender.DescendantNodes())
            {
                ExpressionSyntax target = null;
                if (node is AssignmentExpressionSyntax assignment) target = assignment.Left;
                else if (node is PrefixUnaryExpressionSyntax prefix
                    && (prefix.IsKind(SyntaxKind.PreIncrementExpression) || prefix.IsKind(SyntaxKind.PreDecrementExpression))) target = prefix.Operand;
                else if (node is PostfixUnaryExpressionSyntax postfix
                    && (postfix.IsKind(SyntaxKind.PostIncrementExpression) || postfix.IsKind(SyntaxKind.PostDecrementExpression))) target = postfix.Operand;
                else if (node is ArgumentSyntax argument && !argument.RefKindKeyword.IsKind(SyntaxKind.None)) target = argument.Expression;
                if (target == null) continue;
                target = AsoLintSyntax.Strip(target);
                if (target is IdentifierNameSyntax && file.Model.GetSymbolInfo(target).Symbol is IParameterSymbol parameter)
                {
                    pass.Report(this, node, sender.Identifier.ValueText + " changes its parameter " + parameter.Name
                        + "; a sender hands its parameters on as it got them");
                }
            }
        }

        private void CheckSender(AsoLintPass pass, AsoLintFile file, InvocationExpressionSyntax site, MethodDeclarationSyntax sender,
            Dictionary<string, string> senders)
        {
            SeparatedSyntaxList<ArgumentSyntax> arguments = site.ArgumentList.Arguments;
            int nameAt = -1;
            string handlerName = null;
            for (int i = 0; i < arguments.Count && handlerName == null; i++)
            {
                handlerName = AsoLintSyntax.EventName(arguments[i].Expression);
                nameAt = i;
            }
            if (handlerName == null)
            {
                pass.Report(this, site, sender.Identifier.ValueText + " must name its event with nameof or a literal");
                return;
            }

            string senderName = sender.Identifier.ValueText;
            if (senders.TryGetValue(handlerName, out string first) && first != senderName)
            {
                pass.Report(this, site, handlerName + " has a second sender; " + first + " already sends it");
            }
            senders[handlerName] = senderName;

            IMethodSymbol senderSymbol = file.Model.GetDeclaredSymbol(sender);
            List<IMethodSymbol> handlers = senderSymbol == null
                ? new List<IMethodSymbol>()
                : senderSymbol.ContainingType.GetMembers(handlerName).OfType<IMethodSymbol>().ToList();
            if (handlers.Count != 1)
            {
                pass.Report(this, site, "AsoPlayer has " + handlers.Count + " methods named " + handlerName + "; a sender needs exactly one handler");
                return;
            }
            IMethodSymbol handler = handlers[0];
            if (!handlerName.StartsWith("Net", System.StringComparison.Ordinal)
                || !handler.GetAttributes().Any(a => a.AttributeClass != null && a.AttributeClass.Name == "NetworkCallableAttribute"))
            {
                pass.Report(this, site, handlerName + " is not a [NetworkCallable] Net* method");
            }

            int sent = arguments.Count - nameAt - 1;
            if (sent != handler.Parameters.Length)
            {
                pass.Report(this, site, senderName + " passes " + sent + " arguments, " + handlerName + " takes " + handler.Parameters.Length);
            }
            for (int i = 0; i < sent; i++)
            {
                ExpressionSyntax argument = AsoLintSyntax.Strip(arguments[nameAt + 1 + i].Expression);
                if (argument.IsKind(SyntaxKind.NullLiteralExpression) || argument.IsKind(SyntaxKind.DefaultLiteralExpression)
                    || argument is DefaultExpressionSyntax)
                {
                    pass.Report(this, argument, "argument " + (i + 1) + " of " + handlerName + " is null; send \"\" or VRCUrl.Empty through a parameter");
                    continue;
                }
                IParameterSymbol parameter = argument is IdentifierNameSyntax ? file.Model.GetSymbolInfo(argument).Symbol as IParameterSymbol : null;
                if (parameter == null || !SymbolEqualityComparer.Default.Equals(parameter.ContainingSymbol, senderSymbol))
                {
                    pass.Report(this, argument, "argument " + (i + 1) + " of " + handlerName + " is not a parameter of " + senderName);
                    continue;
                }
                if (i >= handler.Parameters.Length) continue;
                ITypeSymbol expected = handler.Parameters[i].Type;
                if (!SymbolEqualityComparer.Default.Equals(parameter.Type, expected))
                {
                    pass.Report(this, argument, "argument " + parameter.Name + " is " + parameter.Type.ToDisplayString() + ", "
                        + handlerName + " expects " + expected.ToDisplayString() + " at position " + (i + 1));
                }
            }
        }

        private static bool IsPrivate(MethodDeclarationSyntax method)
        {
            SyntaxTokenList m = method.Modifiers;
            return !AsoLintSyntax.Has(m, SyntaxKind.PublicKeyword) && !AsoLintSyntax.Has(m, SyntaxKind.ProtectedKeyword)
                && !AsoLintSyntax.Has(m, SyntaxKind.InternalKeyword);
        }
    }
}
