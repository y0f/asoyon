using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Asoyon.Tests
{
    // Each rule against source that breaks it and source that must pass.
    public class AsoLintRuleTests
    {
        private static IEnumerable<AsoLintCase> Cases()
        {
            return AsoLintCases.All();
        }

        private static AsoLintInput Input(AsoLintCase c)
        {
            AsoLintInput input = AsoLintPackage.Empty();
            foreach (KeyValuePair<string, string> source in c.Sources) input.Sources[source.Key] = source.Value;
            return input;
        }

        [TestCaseSource(nameof(Cases))]
        public void RuleReportsExactlyTheMarkedLines(AsoLintCase c)
        {
            AsoLintInput input = Input(c);
            List<string> errors = AsoLint.BindErrors(input);
            Assert.IsEmpty(errors, "the fixture does not compile:\n" + string.Join("\n", errors));

            List<AsoLintFinding> findings = AsoLint.Run(input, new[] { c.Rule });
            List<string> reported = findings.Select(f => f.Path + "(" + f.Line + ")").Distinct().OrderBy(s => s, System.StringComparer.Ordinal).ToList();
            CollectionAssert.AreEqual(c.Expected(), reported, "\n" + string.Join("\n", findings));
        }

        [Test]
        public void EveryRuleHasACaseThatFailsAndTheCasesAreNamedApart()
        {
            List<AsoLintCase> cases = AsoLintCases.All().ToList();
            foreach (AsoLintRule rule in AsoLint.Rules)
            {
                Assert.IsTrue(cases.Any(c => c.Rule.Id == rule.Id && c.Expected().Count > 0), rule.Id);
            }
            CollectionAssert.AllItemsAreUnique(cases.Select(c => c.ToString()).ToList());
        }

        private const string Branches = @"namespace Asoyon.Core {
    public static class AsoText {
        public static char First(string s) {
#if ASO_NEVER_DEFINED
            return s[0];
#elif UNITY_ANDROID && !UNITY_EDITOR
            return s[0];
#else
            return ' ';
#endif
        }
        public static char Last(string s) {
#if !UNITY_EDITOR
#if UNITY_ANDROID
            return s[s.Length - 1];
#endif
#endif
            return ' ';
        }
EXTRA
    }
}";

        private static void AssertEveryBranchIsRead(AsoLintInput input)
        {
            List<AsoLintFinding> findings = AsoLint.Run(input);
            CollectionAssert.AreEqual(new[] { 5, 7, 15 }, findings.Select(f => f.Line).ToArray(), string.Join("\n", findings));
            Assert.IsTrue(findings.All(f => f.Rule == "L11" && f.Path == "Runtime/Core/AsoText.cs"), string.Join("\n", findings));
        }

        [Test]
        public void AFindingInAnInactiveBranchIsStillReported()
        {
            AsoLintInput input = AsoLintPackage.Empty();
            input.Sources["Runtime/Core/AsoText.cs"] = Branches.Replace("EXTRA", "");
            List<string[]> sets = AsoLint.SymbolSets(input);
            Assert.AreEqual(16, sets.Count);
            Assert.IsTrue(sets.Any(s => s.Length == 0));
            Assert.IsTrue(sets.Any(s => s.Length == 1 && s[0] == AsoLint.UdonDefine));
            Assert.IsTrue(sets.Any(s => s.SequenceEqual(new[] { "UNITY_ANDROID" })));
            AssertEveryBranchIsRead(input);
        }

        [Test]
        public void EveryBranchIsReachedWhenTheSymbolsAreTooManyForThePowerSet()
        {
            AsoLintInput input = AsoLintPackage.Empty();
            input.Defines.AddRange(new[] { "UNITY_EDITOR", "ASO_PROJECT" });
            input.Sources["Runtime/Core/AsoText.cs"] = Branches.Replace("EXTRA", @"#if ASO_A || ASO_B || ASO_C || ASO_D
        public const int WIDE = 1;
#endif
#if ASO_A && !ASO_A
        public static char Never(string s) { return s[1]; }
#endif");
            List<string[]> sets = AsoLint.SymbolSets(input);
            Assert.Less(sets.Count, 10);
            Assert.IsTrue(sets.All(s => s.Contains("ASO_PROJECT")));
            Assert.IsTrue(sets.Any(s => s.Contains("UNITY_EDITOR") && s.Contains(AsoLint.UdonDefine)));
            AssertEveryBranchIsRead(input);
        }

        [Test]
        public void TheAllowlistsNameFilesOfTheRuntimeAndGiveAReason()
        {
            AsoLintInput input = AsoLintPackage.Input();
            foreach (AsoLintAllow[] list in new[] { AsoLintAllow.FrameLoops, AsoLintAllow.DelayedFrames, AsoLintAllow.SharedMaterialReads })
            {
                foreach (AsoLintAllow entry in list)
                {
                    Assert.IsTrue(input.Sources.ContainsKey("Runtime/Udon/" + entry.File), entry.File);
                    Assert.IsTrue(entry.Reason.Length > 20, entry.File);
                }
            }
        }
    }
}
