using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Asoyon.Tests
{
    public static class AsoLintSyntax
    {
        public static IEnumerable<T> All<T>(SyntaxNode node) where T : SyntaxNode
        {
            return node.DescendantNodes().OfType<T>();
        }

        // The name a call is made by: Foo(), x.Foo() and x?.Foo() all give "Foo".
        public static string InvokedName(InvocationExpressionSyntax call)
        {
            return RightName(call.Expression);
        }

        public static string RightName(ExpressionSyntax expression)
        {
            switch (expression)
            {
                case SimpleNameSyntax simple: return simple.Identifier.ValueText;
                case MemberAccessExpressionSyntax access: return access.Name.Identifier.ValueText;
                case MemberBindingExpressionSyntax binding: return binding.Name.Identifier.ValueText;
                case QualifiedNameSyntax qualified: return qualified.Right.Identifier.ValueText;
                case AliasQualifiedNameSyntax alias: return alias.Name.Identifier.ValueText;
                default: return null;
            }
        }

        // The type or object a member is reached through: "Networking" for Networking.GetOwner and VRC.SDKBase.Networking.GetOwner.
        public static string ReceiverName(InvocationExpressionSyntax call)
        {
            MemberAccessExpressionSyntax access = call.Expression as MemberAccessExpressionSyntax;
            return access == null ? null : RightName(access.Expression);
        }

        public static ExpressionSyntax Strip(ExpressionSyntax expression)
        {
            while (expression is ParenthesizedExpressionSyntax parenthesized) expression = parenthesized.Expression;
            return expression;
        }

        // The method, accessor or constructor a node belongs to.
        public static SyntaxNode Member(SyntaxNode node)
        {
            for (SyntaxNode n = node.Parent; n != null; n = n.Parent)
            {
                if (n is BaseMethodDeclarationSyntax || n is AccessorDeclarationSyntax) return n;
                if (n is ArrowExpressionClauseSyntax && n.Parent is BasePropertyDeclarationSyntax) return n;
                if (n is TypeDeclarationSyntax) return null;
            }
            return null;
        }

        public static string MemberName(SyntaxNode node)
        {
            MethodDeclarationSyntax method = Member(node) as MethodDeclarationSyntax;
            return method == null ? null : method.Identifier.ValueText;
        }

        public static bool Has(SyntaxTokenList modifiers, SyntaxKind kind)
        {
            return modifiers.Any(m => m.IsKind(kind));
        }

        public static bool IsAttribute(AttributeSyntax attribute, string name)
        {
            string written = RightName(attribute.Name);
            return written == name || written == name + "Attribute";
        }

        // The name inside nameof(X) or "X"; null for anything the lint cannot read.
        public static string EventName(ExpressionSyntax expression)
        {
            expression = Strip(expression);
            if (expression is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.StringLiteralExpression))
            {
                return literal.Token.ValueText;
            }
            if (expression is InvocationExpressionSyntax call && call.Expression is IdentifierNameSyntax callee
                && callee.Identifier.ValueText == "nameof" && call.ArgumentList.Arguments.Count == 1)
            {
                return RightName(call.ArgumentList.Arguments[0].Expression);
            }
            return null;
        }

        public static ITypeSymbol Type(SemanticModel model, ExpressionSyntax expression)
        {
            return model.GetTypeInfo(expression).Type;
        }

        public static bool IsString(SemanticModel model, ExpressionSyntax expression)
        {
            ITypeSymbol type = Type(model, expression);
            return type != null && type.SpecialType == SpecialType.System_String;
        }

        public static bool IsFraction(ITypeSymbol type)
        {
            return type != null && (type.SpecialType == SpecialType.System_Single
                || type.SpecialType == SpecialType.System_Double || type.SpecialType == SpecialType.System_Decimal);
        }

        public static bool IsNumeric(ITypeSymbol type)
        {
            if (type == null) return false;
            switch (type.SpecialType)
            {
                case SpecialType.System_SByte:
                case SpecialType.System_Byte:
                case SpecialType.System_Int16:
                case SpecialType.System_UInt16:
                case SpecialType.System_Int32:
                case SpecialType.System_UInt32:
                case SpecialType.System_Int64:
                case SpecialType.System_UInt64:
                case SpecialType.System_Single:
                case SpecialType.System_Double:
                case SpecialType.System_Decimal:
                    return true;
                default:
                    return false;
            }
        }

        public static bool Is(ITypeSymbol type, string fullName)
        {
            return type != null && type.ToDisplayString() == fullName;
        }

        public static bool Derives(ITypeSymbol type, string fullName)
        {
            for (; type != null; type = type.BaseType)
            {
                if (type.ToDisplayString() == fullName) return true;
            }
            return false;
        }

        public static IMethodSymbol Method(SemanticModel model, InvocationExpressionSyntax call)
        {
            SymbolInfo info = model.GetSymbolInfo(call);
            return (info.Symbol ?? info.CandidateSymbols.FirstOrDefault()) as IMethodSymbol;
        }

        public static bool IsStringBuilder(IMethodSymbol method, InvocationExpressionSyntax call)
        {
            string name = InvokedName(call);
            if (name != "Format" && name != "Concat" && name != "Join") return false;
            if (method != null) return method.ContainingType.SpecialType == SpecialType.System_String;
            string receiver = ReceiverName(call);
            return receiver == "string" || receiver == "String";
        }

        public static bool IsConstant(SemanticModel model, ExpressionSyntax expression)
        {
            return model.GetConstantValue(expression).HasValue;
        }
    }
}
