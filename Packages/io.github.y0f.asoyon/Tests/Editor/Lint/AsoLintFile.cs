using System;
using Microsoft.CodeAnalysis;

namespace Asoyon.Tests
{
    public sealed class AsoLintFile
    {
        public readonly string Path;
        public readonly string Name;
        public readonly SyntaxNode Root;
        public readonly SemanticModel Model;

        public AsoLintFile(string path, SyntaxNode root, SemanticModel model)
        {
            Path = path;
            Name = path.Substring(path.LastIndexOf('/') + 1);
            Root = root;
            Model = model;
        }

        public bool IsCore { get { return Path.StartsWith("Runtime/Core/", StringComparison.Ordinal); } }
        public bool IsUdon { get { return Path.StartsWith("Runtime/Udon/", StringComparison.Ordinal); } }

        public bool IsPlayer
        {
            get
            {
                return IsUdon && (Name == "AsoPlayer.cs"
                    || (Name.StartsWith("AsoPlayer.", StringComparison.Ordinal) && Name.EndsWith(".cs", StringComparison.Ordinal)));
            }
        }

        public bool IsSynced
        {
            get { return IsPlayer || (IsUdon && (Name == "AsoQueueStore.cs" || Name == "AsoHistoryStore.cs")); }
        }
    }
}
