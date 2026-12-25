using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Asoyon.Tests
{
    public sealed class AsoLintL7 : AsoLintRule
    {
        public override string Id { get { return "L7"; } }

        public override void Check(AsoLintPass pass, AsoLintFile file)
        {
            if (!file.IsCore) return;
            bool allowed = file.Name == "AsoTime.cs" && pass.Udon;
            foreach (SyntaxNode node in file.Root.DescendantNodes())
            {
                if (node is UsingDirectiveSyntax directive)
                {
                    if ((directive.Alias != null || directive.StaticKeyword.IsKind(SyntaxKind.StaticKeyword)) && !allowed
                        && IsNetworking(file.Model, directive.Name))
                    {
                        pass.Report(this, node, "Networking is used only in AsoTime.cs under " + AsoLint.UdonDefine);
                    }
                    continue;
                }
                if (node is ParameterSyntax parameter)
                {
                    SyntaxToken modifier = parameter.Modifiers.FirstOrDefault(m =>
                        m.IsKind(SyntaxKind.RefKeyword) || m.IsKind(SyntaxKind.OutKeyword) || m.IsKind(SyntaxKind.InKeyword));
                    if (!modifier.IsKind(SyntaxKind.None))
                    {
                        pass.Report(this, parameter, "parameter " + parameter.Identifier.ValueText + " is declared " + modifier.ValueText
                            + "; Core returns through arrays or packed ints");
                    }
                }
                if (!(node is ExpressionSyntax expression) || node.FirstAncestorOrSelf<UsingDirectiveSyntax>() != null) continue;

                if (expression is IdentifierNameSyntax name && !allowed && IsNetworking(file.Model, name))
                {
                    pass.Report(this, node, "Networking is used only in AsoTime.cs under " + AsoLint.UdonDefine);
                }

                ITypeSymbol type = AsoLintSyntax.Type(file.Model, expression) ?? file.Model.GetSymbolInfo(expression).Symbol as ITypeSymbol;
                while (type is IArrayTypeSymbol array) type = array.ElementType;
                if (AsoLintSyntax.Derives(type, "UnityEngine.Object"))
                {
                    pass.Report(this, node, "Core uses the UnityEngine.Object type " + type.ToDisplayString());
                }
            }
        }

        // The type or one of its members, also through an alias or a using static. Only a name that does not bind is judged by its text.
        private static bool IsNetworking(SemanticModel model, NameSyntax name)
        {
            SymbolInfo info = model.GetSymbolInfo(name);
            ISymbol symbol = info.Symbol ?? info.CandidateSymbols.FirstOrDefault();
            if (symbol == null) return AsoLintSyntax.RightName(name) == "Networking";
            return AsoLintSyntax.Is(symbol as ITypeSymbol ?? symbol.ContainingType, "VRC.SDKBase.Networking");
        }
    }
}
