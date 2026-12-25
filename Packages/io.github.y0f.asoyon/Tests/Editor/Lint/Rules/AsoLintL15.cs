using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Asoyon.Tests
{
    public sealed class AsoLintL15 : AsoLintRule
    {
        // The request API. Any other method that reaches AsoKernel.PostRequest also counts as a request.
        private static readonly HashSet<string> Requests = new HashSet<string>
        {
            "PlayUrl", "PlayUrlAt", "Enqueue", "EnqueueWithSubtitle", "QueueRemove", "QueueMove", "_QueueClear", "PlayEntry", "PlayTrack",
            "SetPaused", "Seek", "SetSpeed", "SetRepeat", "SetShuffle", "SetAB", "Advance", "_StopMedia", "SetLocked",
            "Grant", "SetVideoMode", "SetBackendHint", "AddSubtitleUrl", "RemoveSubtitleUrl", "SetTitle", "SetQueueTitle", "_ReloadForEveryone",
        };

        public override string Id { get { return "L15"; } }

        public override void Check(AsoLintPass pass, AsoLintFile file)
        {
            if (!file.IsUdon || file.Name != "AsoPlayer.Api.cs") return;
            foreach (MethodDeclarationSyntax method in AsoLintSyntax.All<MethodDeclarationSyntax>(file.Root))
            {
                if (!AsoLintSyntax.Has(method.Modifiers, SyntaxKind.PublicKeyword)) continue;
                if (!(method.ReturnType is PredefinedTypeSyntax returned) || !returned.Keyword.IsKind(SyntaxKind.IntKeyword)) continue;
                string name = method.Identifier.ValueText;
                if (!Requests.Contains(name) && !Posts(pass, method, new HashSet<ISymbol>(SymbolEqualityComparer.Default))) continue;
                if (!StartsWithGuard(method))
                {
                    pass.Report(this, method, name + " must start with: if (NetworkCalling.InNetworkCall && !_inPump) return -1;");
                }
            }
        }

        private static bool Posts(AsoLintPass pass, SyntaxNode method, HashSet<ISymbol> seen)
        {
            SemanticModel model = pass.Model(method);
            ISymbol self = model.GetDeclaredSymbol(method);
            foreach (InvocationExpressionSyntax call in AsoLintSyntax.All<InvocationExpressionSyntax>(method))
            {
                if (AsoLintSyntax.InvokedName(call) == "PostRequest") return true;
                IMethodSymbol callee = model.GetSymbolInfo(call).Symbol as IMethodSymbol;
                if (callee == null || self == null || !SymbolEqualityComparer.Default.Equals(callee.ContainingType, self.ContainingType)) continue;
                if (!seen.Add(callee)) continue;
                if (callee.DeclaringSyntaxReferences.Any(r => Posts(pass, r.GetSyntax(), seen))) return true;
            }
            return false;
        }

        private static bool StartsWithGuard(MethodDeclarationSyntax method)
        {
            if (method.Body == null || method.Body.Statements.Count == 0) return false;
            IfStatementSyntax guard = method.Body.Statements[0] as IfStatementSyntax;
            if (guard == null || guard.Else != null) return false;
            BinaryExpressionSyntax both = AsoLintSyntax.Strip(guard.Condition) as BinaryExpressionSyntax;
            if (both == null || !both.IsKind(SyntaxKind.LogicalAndExpression) || AsoLintSyntax.Strip(both.Right).ToString() != "!_inPump") return false;
            MemberAccessExpressionSyntax condition = AsoLintSyntax.Strip(both.Left) as MemberAccessExpressionSyntax;
            if (condition == null || condition.Name.Identifier.ValueText != "InNetworkCall"
                || AsoLintSyntax.RightName(condition.Expression) != "NetworkCalling") return false;

            StatementSyntax then = guard.Statement;
            if (then is BlockSyntax block) then = block.Statements.Count == 1 ? block.Statements[0] : null;
            ReturnStatementSyntax result = then as ReturnStatementSyntax;
            return result != null && result.Expression != null && AsoLintSyntax.Strip(result.Expression).ToString() == "-1";
        }
    }
}
