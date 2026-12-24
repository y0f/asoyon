using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Asoyon.Tests
{
    public sealed class AsoLintL3 : AsoLintRule
    {
        public override string Id { get { return "L3"; } }

        public override void Check(AsoLintPass pass, AsoLintFile file)
        {
            foreach (ExpressionSyntax access in file.Root.DescendantNodes().OfType<ExpressionSyntax>())
            {
                if (!(access is MemberAccessExpressionSyntax) && !(access is MemberBindingExpressionSyntax)) continue;
                string name = AsoLintSyntax.RightName(access);
                bool instantiates = name == "material" || name == "materials";
                bool shared = name == "sharedMaterial" || name == "sharedMaterials";
                if ((!instantiates && !shared) || !OnRenderer(file.Model, access)) continue;

                if (instantiates)
                {
                    pass.Report(this, access, "Renderer." + name + " instantiates a material; use a MaterialPropertyBlock or a CRT asset");
                }
                else if (AsoLintAllow.Find(AsoLintAllow.SharedMaterialReads, file.Name, null, null) == null)
                {
                    pass.Report(this, access, "Renderer." + name + " is read only in AsoBackendAVPro.cs");
                }
                else if (IsWritten(access))
                {
                    pass.Report(this, access, "Renderer." + name + " is only read, never assigned");
                }
            }
        }

        // An access the binder cannot resolve counts: the rule must not pass because a type was missing.
        private static bool OnRenderer(SemanticModel model, ExpressionSyntax access)
        {
            ISymbol member = model.GetSymbolInfo(access).Symbol;
            if (member != null) return AsoLintSyntax.Derives(member.ContainingType, "UnityEngine.Renderer");
            MemberAccessExpressionSyntax dotted = access as MemberAccessExpressionSyntax;
            if (dotted == null) return true;
            ITypeSymbol receiver = AsoLintSyntax.Type(model, dotted.Expression);
            return receiver == null || receiver.TypeKind == TypeKind.Error || AsoLintSyntax.Derives(receiver, "UnityEngine.Renderer");
        }

        private static bool IsWritten(ExpressionSyntax access)
        {
            SyntaxNode node = access;
            while (node.Parent is ParenthesizedExpressionSyntax || node.Parent is ConditionalAccessExpressionSyntax) node = node.Parent;
            AssignmentExpressionSyntax assignment = node.Parent as AssignmentExpressionSyntax;
            return assignment != null && assignment.Left == node;
        }
    }
}
