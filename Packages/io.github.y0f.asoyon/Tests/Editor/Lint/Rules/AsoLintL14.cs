using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Asoyon.Tests
{
    public sealed class AsoLintL14 : AsoLintRule
    {
        public override string Id { get { return "L14"; } }

        public override void Check(AsoLintPass pass, AsoLintFile file)
        {
            SemanticModel model = file.Model;
            foreach (SyntaxNode node in file.Root.DescendantNodes())
            {
                string what = null;
                switch (node)
                {
                    case InvocationExpressionSyntax call:
                        what = Call(model, call);
                        break;
                    case InterpolationSyntax hole:
                        if (AsoLintSyntax.IsFraction(AsoLintSyntax.Type(model, hole.Expression))) what = "interpolation of a fraction";
                        break;
                    case BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.AddExpression):
                        if (AsoLintSyntax.IsString(model, binary) && !AsoLintSyntax.IsConstant(model, binary)
                            && (IsFraction(model, binary.Left) || IsFraction(model, binary.Right))) what = "concatenation of a fraction";
                        break;
                    case AssignmentExpressionSyntax assignment when assignment.IsKind(SyntaxKind.AddAssignmentExpression):
                        if (AsoLintSyntax.IsString(model, assignment.Left) && IsFraction(model, assignment.Right)) what = "concatenation of a fraction";
                        break;
                }
                if (what != null)
                {
                    pass.Report(this, node, what + " uses the client's culture; use AsoText or an overload that takes CultureInfo.InvariantCulture");
                }
            }
        }

        private static bool IsFraction(SemanticModel model, ExpressionSyntax expression)
        {
            return AsoLintSyntax.IsFraction(AsoLintSyntax.Type(model, expression));
        }

        private static string Call(SemanticModel model, InvocationExpressionSyntax call)
        {
            IMethodSymbol method = AsoLintSyntax.Method(model, call);
            if (method == null) return null;
            string name = method.Name;
            ITypeSymbol owner = method.ContainingType;
            SeparatedSyntaxList<ArgumentSyntax> arguments = call.ArgumentList.Arguments;
            IParameterSymbol provider = method.Parameters.FirstOrDefault(p => AsoLintSyntax.Is(p.Type, "System.IFormatProvider"));
            if (provider != null)
            {
                // A null provider means the current culture.
                return IsInvariant(model, Bound(arguments, provider)) ? null : name + " with a provider other than CultureInfo.InvariantCulture";
            }

            if ((name == "Parse" || name == "TryParse") && AsoLintSyntax.IsNumeric(owner)) return owner.ToDisplayString() + "." + name;
            if (AsoLintSyntax.Is(owner, "System.Convert") && method.Parameters.Length > 0)
            {
                ITypeSymbol from = method.Parameters[0].Type;
                if (from.SpecialType == SpecialType.System_String && AsoLintSyntax.IsNumeric(method.ReturnType)) return "Convert." + name + "(string)";
                if (name == "ToString" && AsoLintSyntax.IsFraction(from)) return "Convert.ToString of a fraction";
                return null;
            }
            if (name == "ToString")
            {
                MemberAccessExpressionSyntax access = call.Expression as MemberAccessExpressionSyntax;
                ITypeSymbol receiver = access == null ? owner : AsoLintSyntax.Type(model, access.Expression) ?? owner;
                return AsoLintSyntax.IsFraction(receiver) || AsoLintSyntax.IsFraction(owner) ? "ToString of a fraction" : null;
            }
            if (AsoLintSyntax.IsStringBuilder(method, call) && arguments.Any(a => IsFraction(model, a.Expression)))
            {
                return "string." + name + " of a fraction";
            }
            if (AsoLintSyntax.Is(owner, "System.Text.StringBuilder") && arguments.Any(a => IsFraction(model, a.Expression)))
            {
                return "StringBuilder." + name + " of a fraction";
            }
            return null;
        }

        private static ExpressionSyntax Bound(SeparatedSyntaxList<ArgumentSyntax> arguments, IParameterSymbol parameter)
        {
            ArgumentSyntax named = arguments.FirstOrDefault(a => a.NameColon != null && a.NameColon.Name.Identifier.ValueText == parameter.Name);
            if (named != null) return named.Expression;
            int at = parameter.Ordinal;
            return at < arguments.Count && arguments[at].NameColon == null ? arguments[at].Expression : null;
        }

        private static bool IsInvariant(SemanticModel model, ExpressionSyntax argument)
        {
            if (argument == null) return false;
            ISymbol symbol = model.GetSymbolInfo(AsoLintSyntax.Strip(argument)).Symbol;
            return symbol != null && symbol.Name == "InvariantCulture" && AsoLintSyntax.Is(symbol.ContainingType, "System.Globalization.CultureInfo");
        }
    }
}
