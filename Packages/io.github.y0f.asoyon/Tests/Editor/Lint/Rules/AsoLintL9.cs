using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Asoyon.Tests
{
    public sealed class AsoLintL9 : AsoLintRule
    {
        // The stamps as word sequences. A name is a stamp when it ends in one of them: mediaId, expectDiscSeq,
        // I_APPLIED_RELOAD_SEQ, I_QREV_SEEN, STAMP_HREV.
        private static readonly string[][] Stamps =
        {
            new[] { "media", "id" }, new[] { "disc", "seq" }, new[] { "reload", "seq" }, new[] { "auth", "seq" },
            new[] { "rev" }, new[] { "qrev" }, new[] { "hrev" }, new[] { "rev", "seen" }, new[] { "qrev", "seen" },
        };

        public override string Id { get { return "L9"; } }

        public override void Check(AsoLintPass pass, AsoLintFile file)
        {
            foreach (SyntaxNode node in file.Root.DescendantNodes())
            {
                if (node is BinaryExpressionSyntax binary && IsOrdering(binary))
                {
                    string stamp = FindStamp(binary.Left) ?? FindStamp(binary.Right);
                    if (stamp != null)
                    {
                        pass.Report(this, node, stamp + " is compared with " + binary.OperatorToken.Text + "; stamps are only equal or different");
                    }
                }
                else if (node is InvocationExpressionSyntax call)
                {
                    string name = AsoLintSyntax.InvokedName(call);
                    if (name != "Max" && name != "Min") continue;
                    string stamp = call.ArgumentList.Arguments.Select(a => FindStamp(a.Expression)).FirstOrDefault(s => s != null);
                    if (stamp != null) pass.Report(this, node, stamp + " is ordered with " + name + "; stamps are only equal or different");
                }
            }
        }

        private static bool IsOrdering(BinaryExpressionSyntax binary)
        {
            return binary.IsKind(SyntaxKind.LessThanExpression) || binary.IsKind(SyntaxKind.GreaterThanExpression)
                || binary.IsKind(SyntaxKind.LessThanOrEqualExpression) || binary.IsKind(SyntaxKind.GreaterThanOrEqualExpression);
        }

        private static string FindStamp(ExpressionSyntax operand)
        {
            // A stamp passed as an argument is not compared itself: Find(bag, mediaId) < 0 orders an index.
            foreach (IdentifierNameSyntax name in operand
                .DescendantNodesAndSelf(n => !(n is ArgumentListSyntax && n.Parent is InvocationExpressionSyntax)).OfType<IdentifierNameSyntax>())
            {
                string text = name.Identifier.ValueText;
                if (!IsStampName(text)) continue;
                if (name.Parent is InvocationExpressionSyntax) continue;
                if (name.Parent is MemberAccessExpressionSyntax access && access.Name == name && access.Parent is InvocationExpressionSyntax) continue;
                // A slot constant is a stamp only where it indexes the bag: bagI[AsoK.I_REV], not i < AsoK.I_REV.
                if (IsConstantName(text) && !IsIndex(name, operand)) continue;
                return text;
            }
            return null;
        }

        private static bool IsIndex(SyntaxNode name, SyntaxNode operand)
        {
            for (SyntaxNode n = name.Parent; n != null && n != operand.Parent; n = n.Parent)
            {
                if (n is BracketedArgumentListSyntax) return true;
            }
            return false;
        }

        private static bool IsConstantName(string name)
        {
            return name.All(c => c == '_' || char.IsDigit(c) || char.IsUpper(c));
        }

        public static bool IsStampName(string name)
        {
            List<string> words = Words(name);
            foreach (string[] stamp in Stamps)
            {
                if (words.Count < stamp.Length) continue;
                bool match = true;
                for (int i = 0; i < stamp.Length; i++)
                {
                    if (words[words.Count - stamp.Length + i] != stamp[i]) match = false;
                }
                if (match) return true;
            }
            return false;
        }

        // "expectDiscSeq" and "EXPECT_DISC_SEQ" both give expect, disc, seq. "qRev" gives q, rev; "QREV" gives qrev.
        private static List<string> Words(string name)
        {
            List<string> words = new List<string>();
            int start = 0;
            for (int i = 1; i <= name.Length; i++)
            {
                bool end = i == name.Length || name[i] == '_'
                    || (char.IsUpper(name[i]) && char.IsLower(name[i - 1]));
                if (!end) continue;
                string word = name.Substring(start, i - start).Trim('_').ToLowerInvariant();
                if (word.Length > 0) words.Add(word);
                start = i;
            }
            return words;
        }
    }
}
