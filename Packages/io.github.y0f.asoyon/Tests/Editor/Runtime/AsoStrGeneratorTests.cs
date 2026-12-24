using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Asoyon.Editor;
using NUnit.Framework;

namespace Asoyon.Tests
{
    public class AsoStrGeneratorTests
    {
        private const string Empty = "namespace Asoyon\n{\n    public static class AsoStr\n    {\n    }\n}\n";

        private string root;

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine("Temp", "AsoStrGeneratorTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
        }

        [TearDown]
        public void TearDown()
        {
            Directory.Delete(root, true);
        }

        private void Write(string code, string file, string json)
        {
            Directory.CreateDirectory(Path.Combine(root, code));
            File.WriteAllText(Path.Combine(root, code, file), json);
        }

        private static string Ids(string text)
        {
            List<string> ids = new List<string>();
            foreach (string line in text.Split('\n'))
            {
                string trimmed = line.Trim();
                if (trimmed.StartsWith("public const int ")) ids.Add(trimmed.Substring("public const int ".Length).TrimEnd(';'));
            }
            return string.Join(", ", ids);
        }

        [Test]
        public void TheStringIdsAreUpToDate()
        {
            string onDisk = File.ReadAllText(AsoStrGenerator.StrPath).Replace("\r\n", "\n");
            Assert.AreEqual(AsoStrGenerator.Build(), onDisk, "Run Tools > asoyon > Dev > Regenerate string ids.");
        }

        [Test]
        public void EveryConstantNamesItsKey()
        {
            int constants = 0;
            foreach (FieldInfo field in typeof(AsoStr).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (!field.IsLiteral || field.Name == nameof(AsoStr.COUNT)) continue;
                constants++;
                int id = (int)field.GetRawConstantValue();
                Assert.Less(id, AsoStr.COUNT, field.Name);
                Assert.AreEqual(field.Name, AsoLocFiles.ConstName(AsoStr.Keys[id]));
            }
            Assert.AreEqual(AsoStr.COUNT, AsoStr.Keys.Length);
            int keys = 0;
            foreach (string key in AsoStr.Keys)
            {
                if (key != null) keys++;
            }
            Assert.AreEqual(constants, keys);
        }

        [Test]
        public void TheShippedLanguagesAreConsistent()
        {
            List<string> problems = AsoLocFiles.Check(AsoLocFiles.LocalizationPath);
            Assert.IsEmpty(problems, string.Join("\n", problems));

            string[][] table = AsoLocFiles.LoadTable(AsoLocFiles.LocalizationPath, out string[] codes, out string[] names, out bool[] draft);
            Assert.AreEqual("en", codes[0]);
            Assert.IsFalse(draft[0]);
            CollectionAssert.IsSubsetOf(codes, AsoLocFiles.Languages);
            for (int language = 0; language < table.Length; language++)
            {
                Assert.IsNotEmpty(names[language]);
                for (int id = 0; id < AsoStr.COUNT; id++)
                {
                    if (AsoStr.Keys[id] != null) Assert.IsNotEmpty(table[language][id], codes[language] + " " + AsoStr.Keys[id]);
                }
            }
        }

        [Test]
        public void IdsAreAppendOnly()
        {
            string first = AsoStrGenerator.Build(new[] { "ui.play", "ui.pause", "ui.stop" }, Empty);
            Assert.AreEqual("COUNT = 3, UI_PLAY = 0, UI_PAUSE = 1, UI_STOP = 2", Ids(first));
            Assert.AreEqual(first, AsoStrGenerator.Build(new[] { "ui.stop", "ui.pause", "ui.play" }, first), "order of the files does not move an id");

            string removed = AsoStrGenerator.Build(new[] { "ui.play", "ui.pause" }, first);
            Assert.AreEqual("COUNT = 3, UI_PLAY = 0, UI_PAUSE = 1", Ids(removed));
            StringAssert.Contains("\"ui.pause\",\n            null,\n", removed);

            string added = AsoStrGenerator.Build(new[] { "player.title", "ui.play", "ui.pause" }, removed);
            Assert.AreEqual("COUNT = 4, UI_PLAY = 0, UI_PAUSE = 1, PLAYER_TITLE = 3", Ids(added));

            string restored = AsoStrGenerator.Build(new[] { "player.title", "ui.play", "ui.pause", "ui.stop" }, added);
            Assert.AreEqual("COUNT = 5, UI_PLAY = 0, UI_PAUSE = 1, PLAYER_TITLE = 3, UI_STOP = 4", Ids(restored), "the id of a removed key is not handed out again");

            Assert.AreEqual("COUNT = 0", Ids(AsoStrGenerator.Build(new string[0], Empty)));
            Assert.AreEqual("COUNT = 5", Ids(AsoStrGenerator.Build(new string[0], restored)));
        }

        [Test]
        public void KeysFollowTheRule()
        {
            Assert.AreEqual("PREFS_LANG_AUTO", AsoLocFiles.ConstName("prefs.lang.auto"));
            Assert.AreEqual("UI_SPEED_2X", AsoLocFiles.ConstName("ui.speed.2x"));
            foreach (string key in new[] { "", "ui", "ui.", ".ui", "ui..play", "Ui.play", "ui.play_now", "ui.play-now", "ui play.now", "2ui.play", "ui.プレイ" })
            {
                Assert.Throws<FormatException>(() => AsoLocFiles.ConstName(key), key);
            }
            Assert.Throws<FormatException>(() => AsoStrGenerator.Build(new[] { "ui.play", "ui.play" }, Empty));
        }

        [Test]
        public void ParseReadsAFlatObject()
        {
            List<KeyValuePair<string, string>> entries = AsoLocFiles.Parse(
                "\uFEFF{\r\n  \"b\": \"x \\\"y\\\" \\\\ \\/ \\n\\t\",\n  \"a\" : \"\\u65e5\\u672c \u8a9e {0}\",\n\"c\":\"\"}\n", "test");
            Assert.AreEqual(3, entries.Count);
            Assert.AreEqual("b", entries[0].Key);
            Assert.AreEqual("x \"y\" \\ / \n\t", entries[0].Value);
            Assert.AreEqual("a", entries[1].Key);
            Assert.AreEqual("\u65e5\u672c \u8a9e {0}", entries[1].Value);
            Assert.AreEqual("", entries[2].Value);
            Assert.IsEmpty(AsoLocFiles.Parse(" { } ", "test"));
        }

        [Test]
        public void ParseRefusesEverythingElse()
        {
            string[] invalid =
            {
                "", "[]", "{", "{\"a\"}", "{\"a\": 1}", "{\"a\": true}", "{\"a\": null}", "{\"a\": {\"b\": \"c\"}}", "{\"a\": [\"b\"]}",
                "{\"a\": \"b\",}", "{\"a\": \"b\" \"c\": \"d\"}", "{\"a\": \"b\"} x", "{\"a\": \"b\", \"a\": \"c\"}", "{a: \"b\"}",
                "{\"a\": \"b", "{\"a\": \"\\x\"}", "{\"a\": \"\\u12\"}", "{\"a\": \"\\uZZZZ\"}", "{\"a\": \"line\nbreak\"}",
            };
            foreach (string json in invalid)
            {
                Assert.Throws<FormatException>(() => AsoLocFiles.Parse(json, "test"), json);
            }
            FormatException error = Assert.Throws<FormatException>(() => AsoLocFiles.Parse("{\n\"a\": \"b\",\n\"c\": 1\n}", "file.json"));
            StringAssert.Contains("file.json line 3", error.Message);
        }

        [Test]
        public void ALanguageIsTheMergeOfItsModules()
        {
            Write("en", "_meta.json", "{\"name\": \"English\", \"review\": \"reviewed\"}");
            Write("en", "ui.json", "{\"ui.play\": \"Play\", \"ui.pause\": \"Pause\"}");
            Write("en", "player.json", "{\"player.title\": \"Title\"}");
            List<KeyValuePair<string, string>> texts = AsoLocFiles.ReadLanguage(Path.Combine(root, "en"));
            Assert.AreEqual(3, texts.Count);
            Assert.AreEqual("player.title", texts[0].Key);
            Assert.AreEqual("ui.play", texts[1].Key);
            Assert.AreEqual("ui.pause", texts[2].Key);

            Write("en", "prefs.json", "{\"ui.volume\": \"Volume\"}");
            FormatException error = Assert.Throws<FormatException>(() => AsoLocFiles.ReadLanguage(Path.Combine(root, "en")));
            StringAssert.Contains("must start with 'prefs.'", error.Message);
        }

        [Test]
        public void TheTableFallsBackToEnglish()
        {
            Write("zz", "_meta.json", "{\"name\": \"Zz\", \"review\": \"reviewed\"}");
            Write("zz", "ui.json", "{\"ui.play\": \"Zz play\"}");
            Write("ja", "_meta.json", "{\"name\": \"\u65e5\u672c\u8a9e\", \"review\": \"draft\"}");
            Write("ja", "ui.json", "{\"ui.play\": \"\u518d\u751f\", \"ui.pause\": \"\"}");
            Write("en", "_meta.json", "{\"name\": \"English\", \"review\": \"reviewed\"}");
            Write("en", "ui.json", "{\"ui.play\": \"Play\", \"ui.pause\": \"Pause\"}");
            Write("de", "_meta.json", "{}");
            Write("notes", "readme.json", "{\"ui.play\": \"not a language: no _meta.json\"}");

            string[] keys = { "ui.play", null, "ui.pause", "ui.gone" };
            string[][] table = AsoLocFiles.LoadTable(root, keys, out string[] codes, out string[] names, out bool[] draft);

            CollectionAssert.AreEqual(new[] { "en", "ja", "de", "zz" }, codes);
            CollectionAssert.AreEqual(new[] { "English", "\u65e5\u672c\u8a9e", "de", "Zz" }, names);
            CollectionAssert.AreEqual(new[] { false, true, true, false }, draft);
            CollectionAssert.AreEqual(new[] { "Play", null, "Pause", null }, table[0]);
            CollectionAssert.AreEqual(new[] { "\u518d\u751f", null, "Pause", null }, table[1]);
            CollectionAssert.AreEqual(new[] { "Play", null, "Pause", null }, table[2]);
            CollectionAssert.AreEqual(new[] { "Zz play", null, "Pause", null }, table[3]);
        }

        [Test]
        public void CheckReportsWhatALanguageGetsWrong()
        {
            Write("en", "_meta.json", "{\"name\": \"English\", \"review\": \"reviewed\"}");
            Write("en", "ui.json", "{\"ui.play\": \"Play\", \"ui.by\": \"Added by {0}\"}");
            Write("ja", "_meta.json", "{\"name\": \"\u65e5\u672c\u8a9e\", \"review\": \"draft\"}");
            Write("ja", "ui.json", "{\"ui.play\": \"\u518d\u751f\"}");
            Assert.IsEmpty(AsoLocFiles.Check(root), "a draft may be incomplete");

            Write("ja", "_meta.json", "{\"name\": \"\", \"review\": \"done\"}");
            Write("ja", "ui.json", "{\"ui.play\": \"\u518d\u751f\", \"ui.by\": \"\u8ffd\u52a0\", \"ui.extra\": \"x\"}");
            Write("de", "_meta.json", "{\"name\": \"Deutsch\", \"review\": \"reviewed\"}");
            Write("de", "ui.json", "{\"ui.play\": \"Wiedergabe\"}");
            string problems = string.Join("\n", AsoLocFiles.Check(root));
            StringAssert.Contains("ja: _meta.json has no name", problems);
            StringAssert.Contains("ja: review must be", problems);
            StringAssert.Contains("ja: 'ui.by' and its English text disagree about {0}", problems);
            StringAssert.Contains("ja: key 'ui.extra' is not in en", problems);
            StringAssert.Contains("de: reviewed, but 'ui.by' is missing", problems);
            Assert.AreEqual(5, AsoLocFiles.Check(root).Count, problems);

            Write("en", "_meta.json", "{\"name\": \"English\", \"review\": \"draft\"}");
            StringAssert.Contains("en: the reference language must be reviewed", string.Join("\n", AsoLocFiles.Check(root)));
        }
    }
}
