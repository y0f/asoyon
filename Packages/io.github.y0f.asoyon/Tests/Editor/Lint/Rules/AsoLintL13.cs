using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Asoyon.Tests
{
    public sealed class AsoLintL13 : AsoLintRule
    {
        public override string Id { get { return "L13"; } }

        public override void Check(AsoLintPass pass, AsoLintFile file)
        {
            SemanticModel model = file.Model;
            foreach (SyntaxNode node in file.Root.DescendantNodes())
            {
                if (file.Name != "AsoNum.cs") CheckCast(pass, model, node);
                if (file.IsCore) CheckWide(pass, model, node);
            }
        }

        // UdonSharp compiles a numeric cast to System.Convert, which throws where C# wraps. A constant cast emits nothing.
        private void CheckCast(AsoLintPass pass, SemanticModel model, SyntaxNode node)
        {
            ExpressionSyntax operand;
            ITypeSymbol target;
            if (node is CastExpressionSyntax cast)
            {
                operand = cast.Expression;
                target = model.GetTypeInfo(cast.Type).Type;
            }
            else if (node is InvocationExpressionSyntax call && AsoLintSyntax.Method(model, call) is IMethodSymbol method
                && AsoLintSyntax.Is(method.ContainingType, "System.Convert") && call.ArgumentList.Arguments.Count == 1)
            {
                operand = call.ArgumentList.Arguments[0].Expression;
                target = method.ReturnType;
            }
            else
            {
                return;
            }

            ITypeSymbol source = AsoLintSyntax.Type(model, operand);
            if (source == null || target == null || model.GetConstantValue(node).HasValue) return;
            Conversion conversion = model.Compilation.ClassifyConversion(source, target);
            if (conversion.IsNumeric && conversion.IsExplicit)
            {
                pass.Report(this, node, "conversion from " + source.ToDisplayString() + " to " + target.ToDisplayString()
                    + " narrows or changes sign and throws in Udon when out of range; use AsoNum");
            }
        }

        private void CheckWide(AsoLintPass pass, SemanticModel model, SyntaxNode node)
        {
            ITypeSymbol type = null;
            if (node is TypeSyntax syntax && !(node.Parent is QualifiedNameSyntax) && !(node.Parent is UsingDirectiveSyntax)
                && !(node.Parent is MemberAccessExpressionSyntax))
            {
                type = model.GetSymbolInfo(syntax).Symbol as ITypeSymbol;
                if (syntax.IsVar && node.Parent is VariableDeclarationSyntax) type = model.GetTypeInfo(syntax).Type;
            }
            else if (node is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.NumericLiteralExpression) && !IsFolded(model, literal))
            {
                type = model.GetTypeInfo(literal).Type;
            }
            while (type is IArrayTypeSymbol array) type = array.ElementType;
            if (IsWide(type))
            {
                pass.Report(this, node, type.ToDisplayString() + " is not used in Core; hashes and counters are int");
            }
        }

        // For example unchecked((int)2166136261): the literal is a uint, but the compiled constant is an int.
        private static bool IsFolded(SemanticModel model, ExpressionSyntax literal)
        {
            for (ExpressionSyntax e = literal; e != null; e = e.Parent as ExpressionSyntax)
            {
                TypeInfo info = model.GetTypeInfo(e);
                if (model.GetConstantValue(e).HasValue && info.ConvertedType != null && !IsWide(info.ConvertedType)) return true;
            }
            return false;
        }

        private static bool IsWide(ITypeSymbol type)
        {
            return type != null && (type.SpecialType == SpecialType.System_UInt32
                || type.SpecialType == SpecialType.System_UInt64 || type.SpecialType == SpecialType.System_Int64);
        }
    }
}
