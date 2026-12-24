using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace Asoyon.Tests
{
    public sealed class AsoLintInput
    {
        // Path relative to the package root, with forward slashes, to source text.
        public readonly Dictionary<string, string> Sources = new Dictionary<string, string>();
        public readonly List<MetadataReference> References = new List<MetadataReference>();
        public readonly List<string> Defines = new List<string>();
        // Names UdonSharp exports as built-in events whatever their accessibility (Start, OnEnable, Interact, ...).
        public readonly HashSet<string> Events = new HashSet<string>();
    }
}
