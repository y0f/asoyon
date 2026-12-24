using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Asoyon.Tests
{
    // The lint for Udon code. It reads the source text only, so it also sees code that Unity compiles out.
    public static class AsoLint
    {
        public const string UdonDefine = "COMPILER_UDONSHARP";

        public static readonly AsoLintRule[] Rules =
        {
            new AsoLintL1(), new AsoLintL2(), new AsoLintL3(), new AsoLintL4(), new AsoLintL5(), new AsoLintL5b(),
            new AsoLintL6(), new AsoLintL7(), new AsoLintL8(), new AsoLintL9(), new AsoLintL10(), new AsoLintL11(),
            new AsoLintL12(), new AsoLintL13(), new AsoLintL14(), new AsoLintL15(), new AsoLintL16(),
        };

        public static List<AsoLintFinding> Run(AsoLintInput input)
        {
            return Run(input, Rules);
        }

        public static List<AsoLintFinding> Run(AsoLintInput input, IEnumerable<AsoLintRule> rules)
        {
            HashSet<AsoLintFinding> findings = new HashSet<AsoLintFinding>();
            foreach (string[] symbols in SymbolSets(input))
            {
                AsoLintPass pass = new AsoLintPass(input, symbols, findings);
                foreach (AsoLintRule rule in rules)
                {
                    foreach (AsoLintFile file in pass.Files) rule.Check(pass, file);
                }
            }
            return findings
                .OrderBy(f => f.Path, StringComparer.Ordinal).ThenBy(f => f.Line)
                .ThenBy(f => f.Rule, StringComparer.Ordinal).ThenBy(f => f.Message, StringComparer.Ordinal)
                .ToList();
        }

        // Errors of the two passes that use the project's own symbols. A rule that asks for a type is only as good as the binding.
        public static List<string> BindErrors(AsoLintInput input)
        {
            List<string> errors = new List<string>();
            foreach (bool udon in new[] { false, true })
            {
                AsoLintPass pass = new AsoLintPass(input, WithUdon(input.Defines, udon), new HashSet<AsoLintFinding>());
                foreach (Diagnostic diagnostic in pass.Compilation.GetDiagnostics())
                {
                    if (diagnostic.Severity == DiagnosticSeverity.Error) errors.Add((udon ? "[udon] " : "[plain] ") + diagnostic);
                }
            }
            return errors;
        }

        // More symbols than this and the power set is replaced by one symbol set per branch.
        public const int PowerSetLimit = 6;

        // A rule must hold in every branch of an #if. While the directives name few symbols every combination is run, so
        // "A && !B" and an #if nested in another are reached. Symbols no directive names keep the project's value.
        public static List<string[]> SymbolSets(AsoLintInput input)
        {
            List<SyntaxTree> trees = input.Sources.Values.Select(text => CSharpSyntaxTree.ParseText(text)).ToList();
            SortedSet<string> named = new SortedSet<string>(StringComparer.Ordinal) { UdonDefine };
            foreach (SyntaxTree tree in trees)
            {
                foreach (ExpressionSyntax condition in Conditions(tree)) named.UnionWith(Names(condition));
            }

            List<string[]> sets = new List<string[]>();
            HashSet<string> seen = new HashSet<string>();
            if (named.Count <= PowerSetLimit)
            {
                string[] symbols = named.ToArray();
                HashSet<string> rest = new HashSet<string>(input.Defines.Except(symbols));
                for (int mask = 0; mask < 1 << symbols.Length; mask++) Add(sets, seen, Flip(rest, symbols, mask));
                return sets;
            }

            HashSet<string> project = new HashSet<string>(input.Defines);
            foreach (bool udon in new[] { false, true }) Add(sets, seen, WithUdon(project, udon));
            foreach (SyntaxTree tree in trees)
            {
                foreach (HashSet<string> set in BranchSets(tree, project)) Add(sets, seen, set);
            }
            return sets;
        }

        private static void Add(List<string[]> sets, HashSet<string> seen, IEnumerable<string> symbols)
        {
            string[] set = symbols.OrderBy(s => s, StringComparer.Ordinal).ToArray();
            if (seen.Add(string.Join(";", set))) sets.Add(set);
        }

        private static IEnumerable<ExpressionSyntax> Conditions(SyntaxTree tree)
        {
            foreach (SyntaxTrivia trivia in tree.GetRoot().DescendantTrivia())
            {
                if (trivia.GetStructure() is ConditionalDirectiveTriviaSyntax directive) yield return directive.Condition;
            }
        }

        private static IEnumerable<string> Names(ExpressionSyntax condition)
        {
            return condition.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>().Select(n => n.Identifier.ValueText);
        }

        // The base set with the symbols whose bit is set in the mask switched to the other value.
        private static HashSet<string> Flip(HashSet<string> basis, string[] symbols, int mask)
        {
            HashSet<string> set = new HashSet<string>(basis);
            for (int i = 0; i < symbols.Length; i++)
            {
                if ((mask >> i & 1) != 0 && !set.Remove(symbols[i])) set.Add(symbols[i]);
            }
            return set;
        }

        // For every #if, #elif and #else branch of a file the symbol set nearest to the project's that compiles it:
        // its own condition and the enclosing ones hold, the earlier branches of each group do not.
        private static IEnumerable<HashSet<string>> BranchSets(SyntaxTree tree, HashSet<string> project)
        {
            Stack<List<ExpressionSyntax>> groups = new Stack<List<ExpressionSyntax>>();
            foreach (SyntaxTrivia trivia in tree.GetRoot().DescendantTrivia())
            {
                SyntaxNode directive = trivia.GetStructure();
                if (directive is EndIfDirectiveTriviaSyntax)
                {
                    if (groups.Count > 0) groups.Pop();
                    continue;
                }
                if (directive is IfDirectiveTriviaSyntax opened) groups.Push(new List<ExpressionSyntax> { opened.Condition });
                else if (groups.Count == 0) continue;
                else if (directive is ElifDirectiveTriviaSyntax next) groups.Peek().Add(next.Condition);
                else if (directive is ElseDirectiveTriviaSyntax) groups.Peek().Add(null);
                else continue;

                HashSet<string> set = Solve(groups, project);
                if (set != null) yield return set;
            }
        }

        // In each group the last condition is the branch that must be taken; null stands for #else.
        private static HashSet<string> Solve(IEnumerable<List<ExpressionSyntax>> groups, HashSet<string> project)
        {
            List<List<ExpressionSyntax>> all = groups.ToList();
            string[] symbols = all.SelectMany(g => g).Where(c => c != null).SelectMany(Names).Distinct().ToArray();
            if (symbols.Length > 20) throw new InvalidOperationException("An #if nest names " + symbols.Length + " symbols; the lint cannot reach its branches.");
            for (int mask = 0; mask < 1 << symbols.Length; mask++)
            {
                HashSet<string> set = Flip(project, symbols, mask);
                bool taken = all.All(group =>
                {
                    ExpressionSyntax last = group[group.Count - 1];
                    return group.Take(group.Count - 1).All(c => !Holds(c, set)) && (last == null || Holds(last, set));
                });
                if (taken) return set;
            }
            return null;
        }

        private static bool Holds(ExpressionSyntax condition, HashSet<string> set)
        {
            switch (condition)
            {
                case ParenthesizedExpressionSyntax p: return Holds(p.Expression, set);
                case IdentifierNameSyntax name: return set.Contains(name.Identifier.ValueText);
                case LiteralExpressionSyntax literal: return literal.IsKind(SyntaxKind.TrueLiteralExpression);
                case PrefixUnaryExpressionSyntax not when not.IsKind(SyntaxKind.LogicalNotExpression): return !Holds(not.Operand, set);
                case BinaryExpressionSyntax b when b.IsKind(SyntaxKind.LogicalAndExpression): return Holds(b.Left, set) && Holds(b.Right, set);
                case BinaryExpressionSyntax b when b.IsKind(SyntaxKind.LogicalOrExpression): return Holds(b.Left, set) || Holds(b.Right, set);
                case BinaryExpressionSyntax b when b.IsKind(SyntaxKind.EqualsExpression): return Holds(b.Left, set) == Holds(b.Right, set);
                case BinaryExpressionSyntax b when b.IsKind(SyntaxKind.NotEqualsExpression): return Holds(b.Left, set) != Holds(b.Right, set);
                default: throw new InvalidOperationException("The lint cannot read the #if condition " + condition);
            }
        }

        private static string[] WithUdon(IEnumerable<string> symbols, bool udon)
        {
            HashSet<string> set = new HashSet<string>(symbols);
            if (udon) set.Add(UdonDefine); else set.Remove(UdonDefine);
            return set.OrderBy(s => s, StringComparer.Ordinal).ToArray();
        }
    }
}
