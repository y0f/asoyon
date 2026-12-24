using System;
using System.Collections.Generic;
using Asoyon.Editor;
using NUnit.Framework;

namespace Asoyon.Tests
{
    public class AsoJsonTests
    {
        [Test]
        public void EveryKindOfValue()
        {
            object root = AsoJson.Parse("\uFEFF { \"a\": [1, -2.5e2, true, false, null], \"b\": { \"c\": \"x\\n\\\"\\u3042\\/\" }, \"d\": [], \"e\": {} } ");
            CollectionAssert.AreEqual(new object[] { 1.0, -250.0, true, false, null }, (List<object>)AsoJson.Get(root, "a"));
            Assert.AreEqual("x\n\"\u3042/", AsoJson.Path(root, "b", "c"));
            Assert.IsEmpty((List<object>)AsoJson.Get(root, "d"));
            Assert.IsNull(AsoJson.Path(root, "b", "nothing", "here"));
        }

        [TestCase("a \"b\" \\ \n\t\u0001 \u3042")]
        [TestCase("")]
        public void AQuotedTextReadsBack(string text)
        {
            Assert.AreEqual(text, AsoJson.Parse(AsoJson.Quote(text)));
        }

        [TestCase("", 1)]
        [TestCase("{\n\"a\": 1,\n}", 3)]
        [TestCase("{\n\"a\" 1 }", 2)]
        [TestCase("[1\n2]", 2)]
        [TestCase("[\"open]", 1)]
        [TestCase("[\"a\\q\"]", 1)]
        [TestCase("[\"a\\u12\"]", 1)]
        [TestCase("{} x", 1)]
        [TestCase("nul", 1)]
        [TestCase("\"a\nb\"", 1)]
        public void AnErrorNamesTheLine(string json, int line)
        {
            FormatException error = Assert.Throws<FormatException>(() => AsoJson.Parse(json));
            StringAssert.StartsWith("line " + line + ":", error.Message);
        }

        [Test]
        public void EndlessNestingIsAnErrorAndNoCrash()
        {
            Assert.Throws<FormatException>(() => AsoJson.Parse(new string('[', 100000)));
        }
    }
}
