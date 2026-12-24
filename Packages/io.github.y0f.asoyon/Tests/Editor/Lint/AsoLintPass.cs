using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Asoyon.Tests
{
    // The source set under one set of preprocessor symbols.
    public sealed class AsoLintPass
    {
        public readonly CSharpCompilation Compilation;
        public readonly List<AsoLintFile> Files = new List<AsoLintFile>();
        public readonly HashSet<string> Symbols;
        public readonly HashSet<string> Events;
        public readonly HashSet<AsoLintFinding> Findings;

        private readonly Dictionary<SyntaxTree, AsoLintFile> _byTree = new Dictionary<SyntaxTree, AsoLintFile>();

        public AsoLintPass(AsoLintInput input, IEnumerable<string> symbols, HashSet<AsoLintFinding> findings)
        {
            Symbols = new HashSet<string>(symbols);
            Events = input.Events;
            Findings = findings;

            CSharpParseOptions options = CSharpParseOptions.Default
                .WithLanguageVersion(LanguageVersion.CSharp9)
                .WithPreprocessorSymbols(Symbols);
            List<SyntaxTree> trees = new List<SyntaxTree>();
            foreach (KeyValuePair<string, string> source in input.Sources)
            {
                trees.Add(CSharpSyntaxTree.ParseText(source.Value, options, source.Key));
            }
            Compilation = CSharpCompilation.Create("AsoLint", trees, input.References,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            foreach (SyntaxTree tree in trees)
            {
                AsoLintFile file = new AsoLintFile(tree.FilePath, tree.GetRoot(), Compilation.GetSemanticModel(tree));
                Files.Add(file);
                _byTree[tree] = file;
            }
        }

        public bool Udon { get { return Symbols.Contains("COMPILER_UDONSHARP"); } }

        public SemanticModel Model(SyntaxNode node)
        {
            return _byTree[node.SyntaxTree].Model;
        }

        public void Report(AsoLintRule rule, SyntaxNode node, string message)
        {
            int line = node.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
            Findings.Add(new AsoLintFinding(rule.Id, node.SyntaxTree.FilePath, line, message));
        }
    }
}
