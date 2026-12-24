using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Asoyon.Tests
{
    public sealed class AsoLintL12 : AsoLintRule
    {
        private const string Pump = "_Pump";
        private const string Ensure = "_EnsureInit";
        private const string Bag = "_bag";

        private AsoLintPass _pass;
        private HashSet<ISymbol> _pumping;

        public override string Id { get { return "L12"; } }

        public override void Check(AsoLintPass pass, AsoLintFile file)
        {
            if (!file.IsUdon) return;
            foreach (InvocationExpressionSyntax call in AsoLintSyntax.All<InvocationExpressionSyntax>(file.Root))
            {
                string name = AsoLintSyntax.InvokedName(call);
                if (name == "Step" && IsKernel(file.Model, call) && AsoLintSyntax.MemberName(call) != Pump)
                {
                    pass.Report(this, call, "AsoKernel.Step is called only in " + Pump);
                }
                if (file.IsSynced) CheckPump(pass, file, call, name);
            }
            if (!file.IsSynced) return;

            Dictionary<ISymbol, SyntaxNode> memo = new Dictionary<ISymbol, SyntaxNode>(SymbolEqualityComparer.Default);
            foreach (SyntaxNode member in file.Root.DescendantNodes())
            {
                string name = Exported(pass, member);
                if (name == null) continue;
                SyntaxNode touch = FirstBareTouch(pass, member, memo);
                if (touch != null)
                {
                    pass.Report(this, touch.SyntaxTree == member.SyntaxTree ? touch : member,
                        name + " touches the bag before " + Ensure + "()");
                }
            }
        }

        private static bool IsKernel(SemanticModel model, InvocationExpressionSyntax call)
        {
            IMethodSymbol method = AsoLintSyntax.Method(model, call);
            if (method != null) return method.ContainingType.Name == "AsoKernel";
            return AsoLintSyntax.ReceiverName(call) == "AsoKernel";
        }

        private void CheckPump(AsoLintPass pass, AsoLintFile file, InvocationExpressionSyntax call, string name)
        {
            // Inside the pump _inPump is set and a nested entry point returns before it pumps.
            if (AsoLintSyntax.MemberName(call) == Pump) return;
            IMethodSymbol callee = AsoLintSyntax.Method(file.Model, call);
            if (name == "SendCustomEvent" && call.ArgumentList.Arguments.Count == 1 && !(call.Expression is MemberAccessExpressionSyntax access
                && !(access.Expression is ThisExpressionSyntax)))
            {
                string sent = AsoLintSyntax.EventName(call.ArgumentList.Arguments[0].Expression);
                if (sent == Pump)
                {
                    pass.Report(this, call, Pump + " is called as " + Pump + "(), not through SendCustomEvent");
                    return;
                }
                INamedTypeSymbol type = file.Model.GetEnclosingSymbol(call.SpanStart)?.ContainingType;
                callee = sent == null || type == null ? null : type.GetMembers(sent).OfType<IMethodSymbol>().FirstOrDefault();
                name = sent;
            }
            bool pumps = callee != null ? Pumping(pass).Contains(callee.OriginalDefinition) : name == Pump;
            if (!pumps || IsTail(file.Model, call)) return;
            pass.Report(this, call, name == Pump
                ? Pump + "() must be the last statement of its method, or be followed only by a return of a local"
                : name + "() runs the pump and must be the last statement of its method, or be followed only by a return of a local");
        }

        // The methods of the synced classes that run the pump: _Pump and every method that calls one of them.
        private HashSet<ISymbol> Pumping(AsoLintPass pass)
        {
            if (_pass == pass) return _pumping;
            HashSet<ISymbol> pumping = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
            List<MethodDeclarationSyntax> methods = pass.Files.Where(f => f.IsSynced)
                .SelectMany(f => AsoLintSyntax.All<MethodDeclarationSyntax>(f.Root)).ToList();
            foreach (MethodDeclarationSyntax method in methods)
            {
                if (method.Identifier.ValueText == Pump) pumping.Add(pass.Model(method).GetDeclaredSymbol(method));
            }
            for (bool grew = true; grew;)
            {
                grew = false;
                foreach (MethodDeclarationSyntax method in methods)
                {
                    SemanticModel model = pass.Model(method);
                    ISymbol symbol = model.GetDeclaredSymbol(method);
                    if (symbol == null || pumping.Contains(symbol)) continue;
                    foreach (InvocationExpressionSyntax call in AsoLintSyntax.All<InvocationExpressionSyntax>(method))
                    {
                        IMethodSymbol callee = AsoLintSyntax.Method(model, call);
                        if (callee == null ? AsoLintSyntax.InvokedName(call) != Pump : !pumping.Contains(callee.OriginalDefinition)) continue;
                        grew = pumping.Add(symbol);
                        break;
                    }
                }
            }
            pumping.Remove(null);
            _pass = pass;
            _pumping = pumping;
            return pumping;
        }

        // Nothing may run after the pump except the return of a local: a nested call may have overwritten every field and parameter.
        private static bool IsTail(SemanticModel model, InvocationExpressionSyntax call)
        {
            if (call.Parent is ArrowExpressionClauseSyntax || call.Parent is ReturnStatementSyntax) return true;
            SyntaxNode node = call.Parent as ExpressionStatementSyntax;
            if (node == null) return false;
            while (true)
            {
                SyntaxNode parent = node.Parent;
                if (parent is BlockSyntax block)
                {
                    StatementSyntax next = block.Statements.SkipWhile(s => s != node).Skip(1).FirstOrDefault();
                    if (next != null) return EndsTheMethod(model, next);
                    node = block;
                }
                else if (parent is IfStatementSyntax) node = parent;
                else if (parent is ElseClauseSyntax) node = parent.Parent;
                else return parent is BaseMethodDeclarationSyntax || parent is AccessorDeclarationSyntax;
            }
        }

        private static bool EndsTheMethod(SemanticModel model, StatementSyntax statement)
        {
            ReturnStatementSyntax last = statement as ReturnStatementSyntax;
            if (last == null) return false;
            if (last.Expression == null) return true;
            return AsoLintSyntax.Strip(last.Expression) is IdentifierNameSyntax local && model.GetSymbolInfo(local).Symbol is ILocalSymbol;
        }

        // The name of a member UdonSharp exports: public methods, built-in events and the accessors of public properties.
        private static string Exported(AsoLintPass pass, SyntaxNode member)
        {
            if (member is MethodDeclarationSyntax method)
            {
                string name = method.Identifier.ValueText;
                if (AsoLintSyntax.Has(method.Modifiers, SyntaxKind.StaticKeyword)) return null;
                bool exported = AsoLintSyntax.Has(method.Modifiers, SyntaxKind.PublicKeyword)
                    || AsoLintSyntax.Has(method.Modifiers, SyntaxKind.OverrideKeyword) || pass.Events.Contains(name);
                return exported ? name : null;
            }
            if (member is PropertyDeclarationSyntax property && AsoLintSyntax.Has(property.Modifiers, SyntaxKind.PublicKeyword)
                && !AsoLintSyntax.Has(property.Modifiers, SyntaxKind.StaticKeyword))
            {
                return property.Identifier.ValueText;
            }
            return null;
        }

        // The first use of the bag in a member, directly or through a method or property of the same class, that no _EnsureInit() precedes.
        private static SyntaxNode FirstBareTouch(AsoLintPass pass, SyntaxNode member, Dictionary<ISymbol, SyntaxNode> memo)
        {
            SemanticModel model = pass.Model(member);
            ISymbol self = model.GetDeclaredSymbol(member);
            foreach (SyntaxNode node in member.DescendantNodes())
            {
                bool touches = false;
                if (node is IdentifierNameSyntax name)
                {
                    touches = name.Identifier.ValueText == Bag
                        || (model.GetSymbolInfo(name).Symbol is IPropertySymbol property && BareTouchOf(pass, self, property, memo) != null);
                }
                else if (node is InvocationExpressionSyntax call && AsoLintSyntax.InvokedName(call) != Ensure)
                {
                    touches = BareTouchOf(pass, self, model.GetSymbolInfo(call).Symbol as IMethodSymbol, memo) != null;
                }
                if (touches && !IsEnsured(node, member)) return node;
            }
            return null;
        }

        private static SyntaxNode BareTouchOf(AsoLintPass pass, ISymbol self, ISymbol callee, Dictionary<ISymbol, SyntaxNode> memo)
        {
            if (callee == null || self == null || callee.IsStatic
                || !SymbolEqualityComparer.Default.Equals(callee.ContainingType, self.ContainingType)) return null;
            if (memo.TryGetValue(callee, out SyntaxNode known)) return known;
            memo[callee] = null;
            SyntaxNode touch = null;
            foreach (SyntaxReference reference in callee.DeclaringSyntaxReferences)
            {
                touch = touch ?? FirstBareTouch(pass, reference.GetSyntax(), memo);
            }
            memo[callee] = touch;
            return touch;
        }

        // A statement that comes earlier in a block around the node has run before it.
        private static bool IsEnsured(SyntaxNode node, SyntaxNode member)
        {
            for (SyntaxNode n = node; n != null && n != member; n = n.Parent)
            {
                BlockSyntax block = n.Parent as BlockSyntax;
                if (block == null) continue;
                foreach (StatementSyntax statement in block.Statements)
                {
                    if (statement == n) break;
                    if (statement is ExpressionStatementSyntax expression && expression.Expression is InvocationExpressionSyntax call
                        && AsoLintSyntax.InvokedName(call) == Ensure)
                    {
                        return true;
                    }
                }
            }
            return false;
        }
    }
}
