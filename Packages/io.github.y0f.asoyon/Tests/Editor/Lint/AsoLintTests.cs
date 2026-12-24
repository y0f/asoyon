using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Asoyon.Tests
{
    // The lint over Runtime/Core and Runtime/Udon of the package.
    public class AsoLintTests
    {
        private static readonly string[] SpecRules =
        {
            "L1", "L2", "L3", "L4", "L5", "L5b", "L6", "L7", "L8", "L9", "L10", "L11", "L12", "L13", "L14", "L15", "L16",
        };

        [Test]
        public void EveryRuleOfTheSpecIsRegisteredOnce()
        {
            CollectionAssert.AreEqual(SpecRules, AsoLint.Rules.Select(r => r.Id).ToArray());
        }

        [Test]
        public void TheRuntimeSourceIsFound()
        {
            AsoLintInput input = AsoLintPackage.Input();
            foreach (string path in new[] { "Runtime/Core/AsoNum.cs", "Runtime/Udon/AsoPlayer.Net.cs", "Runtime/Udon/AsoGraphBridge.cs" })
            {
                Assert.IsTrue(input.Sources.ContainsKey(path), path);
            }
            CollectionAssert.Contains(input.Events, "Start");
            CollectionAssert.Contains(input.Events, "OnDeserialization");
            Assert.IsTrue(input.Sources.Keys.All(p => p.StartsWith("Runtime/Core/") || p.StartsWith("Runtime/Udon/")));
        }

        // The rules ask Roslyn for types. If the source does not bind here as it does in Unity, they pass for the wrong reason.
        [Test]
        public void TheRuntimeSourceBinds()
        {
            List<string> errors = AsoLint.BindErrors(AsoLintPackage.Input());
            Assert.IsEmpty(errors, string.Join("\n", errors));
        }

        [TestCaseSource(nameof(SpecRules))]
        public void TheRuntimeSourceObeys(string rule)
        {
            List<AsoLintFinding> findings = AsoLintPackage.Findings().Where(f => f.Rule == rule).ToList();
            Assert.IsEmpty(findings, "\n" + string.Join("\n", findings));
        }
    }
}
