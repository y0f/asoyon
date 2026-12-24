using System;
using System.Globalization;
using System.Text;
using Asoyon.Core;
using NUnit.Framework;

namespace Asoyon.Tests
{
    public class AsoTextTests
    {
        const string Z = "\u200B";

        static int Time(string text)
        {
            char[] chars = text.ToCharArray();
            return AsoText.ParseTimeMs(chars, 0, chars.Length);
        }

        [TestCase("0", 0)]
        [TestCase("7", 7)]
        [TestCase("007", 7)]
        [TestCase("2147483647", int.MaxValue)]
        [TestCase("0000000002147483647", int.MaxValue)]
        [TestCase("2147483648", -1)]
        [TestCase("2147483650", -1)]
        [TestCase("99999999999999999999", -1)]
        [TestCase("-1", -1)]
        [TestCase("+1", -1)]
        [TestCase("1 ", -1)]
        [TestCase(" 1", -1)]
        [TestCase("12a", -1)]
        [TestCase("1.0", -1)]
        [TestCase("1,000", -1)]
        [TestCase("\uFF11\uFF12", -1)]
        [TestCase("\u0661", -1)]
        public void ParseIntWholeText(string text, int expected)
        {
            char[] chars = text.ToCharArray();
            Assert.AreEqual(expected, AsoText.ParseInt(chars, 0, chars.Length));
        }

        [TestCase(2, 5, 123)]
        [TestCase(2, 3, 1)]
        [TestCase(0, 7, -1)]
        [TestCase(1, 5, -1)]
        [TestCase(2, 6, -1)]
        [TestCase(3, 3, -1)]
        [TestCase(4, 3, -1)]
        [TestCase(-1, 3, -1)]
        [TestCase(2, 8, -1)]
        [TestCase(7, 7, -1)]
        public void ParseIntRange(int from, int to, int expected)
        {
            Assert.AreEqual(expected, AsoText.ParseInt("ab123cd".ToCharArray(), from, to));
        }

        [Test]
        public void ParseIntAndTimeRefuseNullAndEmpty()
        {
            Assert.AreEqual(-1, AsoText.ParseInt(null, 0, 0));
            Assert.AreEqual(-1, AsoText.ParseInt(new char[0], 0, 0));
            Assert.AreEqual(-1, AsoText.ParseTimeMs(null, 0, 0));
            Assert.AreEqual(-1, AsoText.ParseTimeMs(new char[0], 0, 0));
        }

        [TestCase("90", 90000)]
        [TestCase("0", 0)]
        [TestCase("0090", 90000)]
        [TestCase("90.5", 90500)]
        [TestCase("90.25", 90250)]
        [TestCase("90.001", 90001)]
        [TestCase("90.123456", 90123)]
        [TestCase("90.9999", 90999)]
        [TestCase("0.5", 500)]
        [TestCase("2147483", 2147483000)]
        [TestCase("2147483.647", int.MaxValue)]
        [TestCase("2147483.648", -1)]
        [TestCase("2147484", -1)]
        [TestCase("99999999999", -1)]
        [TestCase("90.", -1)]
        [TestCase(".5", -1)]
        [TestCase("90,5", -1)]
        [TestCase("90.5.5", -1)]
        [TestCase("90.5a", -1)]
        [TestCase("-90", -1)]
        [TestCase("+90", -1)]
        [TestCase(" 90", -1)]
        [TestCase("90 ", -1)]
        [TestCase("1e3", -1)]
        [TestCase("\uFF19\uFF10", -1)]
        public void ParseTimeSeconds(string text, int expected)
        {
            Assert.AreEqual(expected, Time(text));
        }

        [TestCase("1h2m3s", 3723000)]
        [TestCase("1h", 3600000)]
        [TestCase("2m", 120000)]
        [TestCase("45s", 45000)]
        [TestCase("1h3s", 3603000)]
        [TestCase("1h2m", 3720000)]
        [TestCase("2m3s", 123000)]
        [TestCase("90m", 5400000)]
        [TestCase("0h0m0s", 0)]
        [TestCase("596h31m23s", 2147483000)]
        [TestCase("596h31m24s", -1)]
        [TestCase("600h", -1)]
        [TestCase("2147483647h", -1)]
        [TestCase("1m30", -1)]
        [TestCase("1s2m", -1)]
        [TestCase("1m2h", -1)]
        [TestCase("1h1h", -1)]
        [TestCase("1s1s", -1)]
        [TestCase("h", -1)]
        [TestCase("1hm", -1)]
        [TestCase("s", -1)]
        [TestCase("1H", -1)]
        [TestCase("1d", -1)]
        [TestCase("1.5s", -1)]
        [TestCase("1m2.5s", -1)]
        [TestCase("90s5", -1)]
        [TestCase("1h 2m", -1)]
        public void ParseTimeUnits(string text, int expected)
        {
            Assert.AreEqual(expected, Time(text));
        }

        [TestCase("00:01:02,500", 62500)]
        [TestCase("00:01:02.500", 62500)]
        [TestCase("00:01:02", 62000)]
        [TestCase("01:02.500", 62500)]
        [TestCase("01:02,500", 62500)]
        [TestCase("1:02", 62000)]
        [TestCase("0:0:0", 0)]
        [TestCase("00:00:00,000", 0)]
        [TestCase("01:00:00,000", 3600000)]
        [TestCase("100:00:00.000", 360000000)]
        [TestCase("75:30", 4530000)]
        [TestCase("00:01:02,5", 62500)]
        [TestCase("00:01:02,05", 62050)]
        [TestCase("00:01:02.5678", 62567)]
        [TestCase("596:31:23.647", int.MaxValue)]
        [TestCase("596:31:23.648", -1)]
        [TestCase("597:00:00", -1)]
        [TestCase("00:60:00", -1)]
        [TestCase("00:00:60", -1)]
        [TestCase("1:60", -1)]
        [TestCase("1:2:3:4", -1)]
        [TestCase(":01", -1)]
        [TestCase("01:", -1)]
        [TestCase("01::02", -1)]
        [TestCase(":", -1)]
        [TestCase("00:01:02,", -1)]
        [TestCase("00:01:02,5a", -1)]
        [TestCase("00:01:02,5,5", -1)]
        [TestCase("00:01.5:02", -1)]
        [TestCase("00:01:02 ", -1)]
        [TestCase("00:-1:02", -1)]
        [TestCase("1h:02", -1)]
        public void ParseTimeClock(string text, int expected)
        {
            Assert.AreEqual(expected, Time(text));
        }

        [TestCase(2, 14, 62500)]
        [TestCase(19, 31, 65000)]
        [TestCase(2, 15, -1)]
        [TestCase(0, 14, -1)]
        [TestCase(14, 14, -1)]
        [TestCase(-1, 14, -1)]
        [TestCase(2, 99, -1)]
        public void ParseTimeRange(int from, int to, int expected)
        {
            Assert.AreEqual(expected, AsoText.ParseTimeMs("xx00:01:02,500 --> 00:01:05,000".ToCharArray(), from, to));
        }

        [TestCase(0, false, "0:00")]
        [TestCase(999, false, "0:00")]
        [TestCase(1000, false, "0:01")]
        [TestCase(59999, false, "0:59")]
        [TestCase(60000, false, "1:00")]
        [TestCase(61000, false, "1:01")]
        [TestCase(600000, false, "10:00")]
        [TestCase(3599000, false, "59:59")]
        [TestCase(3600000, false, "60:00")]
        [TestCase(int.MaxValue, false, "35791:23")]
        [TestCase(0, true, "0:00:00")]
        [TestCase(61000, true, "0:01:01")]
        [TestCase(3600000, true, "1:00:00")]
        [TestCase(3723000, true, "1:02:03")]
        [TestCase(36000000, true, "10:00:00")]
        [TestCase(int.MaxValue, true, "596:31:23")]
        [TestCase(-999, false, "0:00")]
        [TestCase(-1000, false, "-0:01")]
        [TestCase(-5000, false, "-0:05")]
        [TestCase(-3723000, true, "-1:02:03")]
        [TestCase(int.MinValue, true, "-596:31:23")]
        [TestCase(int.MinValue, false, "-35791:23")]
        public void FormatMs(int ms, bool withHours, string expected)
        {
            Assert.AreEqual(expected, AsoText.FormatMs(ms, withHours));
        }

        [TestCase("de-DE")]
        [TestCase("fr-FR")]
        [TestCase("tr-TR")]
        [TestCase("ar-SA")]
        [TestCase("fa-IR")]
        public void ParseAndFormatIgnoreTheCulture(string culture)
        {
            CultureInfo before = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = new CultureInfo(culture);
            try
            {
                Assert.AreEqual(90500, Time("90.5"));
                Assert.AreEqual(-1, Time("90,5"));
                Assert.AreEqual(62500, Time("00:01:02,500"));
                Assert.AreEqual(1234567, AsoText.ParseInt("1234567".ToCharArray(), 0, 7));
                Assert.AreEqual("1:02:03", AsoText.FormatMs(3723000, true));
                Assert.AreEqual("-20576:07", AsoText.FormatMs(-1234567890, false));
            }
            finally
            {
                CultureInfo.CurrentCulture = before;
            }
        }

        [Test]
        public void FormatThenParseRoundTrips()
        {
            int[] values = { 0, 1000, 59000, 60000, 3599000, 3600000, 86399000, 2147483000 };
            foreach (int ms in values)
            {
                Assert.AreEqual(ms, Time(AsoText.FormatMs(ms, true)), "with hours " + ms);
                Assert.AreEqual(ms, Time(AsoText.FormatMs(ms, false)), "without hours " + ms);
            }
        }

        [TestCase(null, "")]
        [TestCase("", "")]
        [TestCase("   ", "")]
        [TestCase("Plain title", "Plain title")]
        [TestCase("  a  b \t\r\n c  ", "a b c")]
        [TestCase("a\u00A0b", "a b")]
        [TestCase("a\u2028b\u2029c", "a b c")]
        [TestCase("a\u0000b\u007Fc\u0085d", "a b c d")]
        [TestCase("\u65E5\u672C\u8A9E\u3000\u30BF\u30A4\u30C8\u30EB", "\u65E5\u672C\u8A9E \u30BF\u30A4\u30C8\u30EB")]
        [TestCase("<b>Bold</b> text", "<" + Z + "b>Bold<" + Z + "/b> text")]
        [TestCase("<color=red>x</color>", "<" + Z + "color=red>x<" + Z + "/color>")]
        [TestCase("<size=999>BIG", "<" + Z + "size=999>BIG")]
        [TestCase("<#FF0000>red", "<" + Z + "#FF0000>red")]
        [TestCase("<sprite name=\"x\" tint=1>y", "<" + Z + "sprite name=\"x\" tint=1>y")]
        [TestCase("<i>a</i>", "<" + Z + "i>a<" + Z + "/i>")]
        [TestCase("<a b", "<" + Z + "a b")]
        [TestCase("I <3 you", "I <" + Z + "3 you")]
        [TestCase("a < b > c", "a <" + Z + " b > c")]
        [TestCase("a<", "a<" + Z)]
        [TestCase("a</", "a<" + Z + "/")]
        [TestCase("</>", "<" + Z + "/>")]
        [TestCase("<>", "<" + Z + ">")]
        [TestCase("<<b>b>", "<" + Z + "<" + Z + "b>b>")]
        [TestCase("<i<b>>", "<" + Z + "i<" + Z + "b>>")]
        [TestCase("<si<b>ze=99>", "<" + Z + "si<" + Z + "b>ze=99>")]
        [TestCase("<\u200Bsize=99>x", "<" + Z + "size=99>x")]
        [TestCase("x\u202Ey\u202Dz", "xyz")]
        [TestCase("\u2066a\u2069\u200E\u200F\uFEFFb", "ab")]
        [TestCase("a \u200B b", "a b")]
        [TestCase("tag at the end <b>", "tag at the end <" + Z + "b>")]
        [TestCase("x<y and y>z", "x<" + Z + "y and y>z")]
        [TestCase("C++ <vector> tips", "C++ <" + Z + "vector> tips")]
        [TestCase("<b\n>x", "<" + Z + "b >x")]
        [TestCase("a\u061Cb\u00ADc\u2060d", "abcd")]
        [TestCase("a\u2003b\u3000\u205Fc", "a b c")]
        [TestCase("a\u200Db\u200Cc", "a\u200Db\u200Cc")]
        [TestCase("\u200D \u200C", "")]
        [TestCase("\u3000", "")]
        [TestCase("\u3164", "")]
        [TestCase("\u00AD", "")]
        [TestCase("\u2060", "")]
        [TestCase("\u2064", "")]
        [TestCase("\u1680", "")]
        [TestCase("\u2000", "")]
        [TestCase("\u200A", "")]
        [TestCase("\u202F", "")]
        [TestCase("\u205F", "")]
        [TestCase("\u180E", "")]
        [TestCase("\u115F", "")]
        [TestCase("\u1160", "")]
        [TestCase("\uFFA0", "")]
        [TestCase("\u061C", "")]
        [TestCase("\u2800", "")]
        [TestCase("\u200C", "")]
        [TestCase("\u200D", "")]
        public void CleanTitle(string text, string expected)
        {
            Assert.AreEqual(expected, AsoText.CleanTitle(text));
        }

        [Test]
        public void CleanTitleCapsAtEightyCharacters()
        {
            Assert.AreEqual(new string('a', 80), AsoText.CleanTitle(new string('a', 100)));
            Assert.AreEqual(new string('a', 80), AsoText.CleanTitle(new string('a', 80)));
            Assert.AreEqual(new string('a', 79), AsoText.CleanTitle(new string('a', 79) + " b"));
            Assert.AreEqual(new string('a', 78) + " b", AsoText.CleanTitle(new string('a', 78) + "  b  c"));
            Assert.AreEqual(new string('a', 79), AsoText.CleanTitle(new string('a', 79) + "<3"));
            Assert.AreEqual(new string('a', 78) + "<" + Z, AsoText.CleanTitle(new string('a', 78) + "<3"));
            Assert.AreEqual("<" + Z + "b>" + new string('a', 76), AsoText.CleanTitle("<b>" + new string('a', 80) + "</b>"));
        }

        [Test]
        public void CleanTitleNeverEndsInHalfASurrogatePair()
        {
            string smile = "\uD83D\uDE00";
            Assert.AreEqual(new string('a', 79), AsoText.CleanTitle(new string('a', 79) + smile));
            Assert.AreEqual(new string('a', 78) + smile, AsoText.CleanTitle(new string('a', 78) + smile + "b"));
            Assert.AreEqual("a", AsoText.CleanTitle("a\uD83D"));
            StringBuilder many = new StringBuilder();
            for (int i = 0; i < 200; i++) many.Append(smile);
            string cleaned = AsoText.CleanTitle("a" + many);
            Assert.AreEqual(79, cleaned.Length);
            Assert.IsTrue(char.IsLowSurrogate(cleaned, 78));
        }

        [Test]
        public void CleanTitleLooksAtABoundedPrefixOfHugeInput()
        {
            string cleaned = AsoText.CleanTitle(new string('x', 5) + new string(' ', 2000000) + "tail");
            Assert.AreEqual("xxxxx", cleaned);
            Assert.AreEqual(80, AsoText.CleanTitle(new string('y', 2000000)).Length);
        }

        [TestCase(null, "")]
        [TestCase("", "")]
        [TestCase("Hello", "Hello")]
        [TestCase("<i>Hello</i>", "<i>Hello</i>")]
        [TestCase("<b>a</b> <u>b</u>", "<b>a</b><u> b</u>")]
        [TestCase("<I>x</I>", "<I>x</I>")]
        [TestCase("<i >x", "x")]
        [TestCase("<i/>x", "x")]
        [TestCase("<ib>x", "x")]
        [TestCase("<font color=\"red\">Hi</font>", "Hi")]
        [TestCase("<v Bob>Hi there", "Hi there")]
        [TestCase("<c.yellow>Hi</c>", "Hi")]
        [TestCase("<size=500%>Hi", "Hi")]
        [TestCase("<00:00:01.000>word <00:00:02.000>by word", "word by word")]
        [TestCase("1<2 and 3>2", "1<" + Z + "2 and 3>2")]
        [TestCase("{\\an8}Top", "Top")]
        [TestCase("{\\pos(10,20)\\b1}Both", "Both")]
        [TestCase("{\u200B\\an8}Top", "Top")]
        [TestCase("{\u202E\\an8}Top", "Top")]
        [TestCase("{\uFEFF\u200B\\an8}Top", "Top")]
        [TestCase("{<x>\\an8}Top", "Top")]
        [TestCase("{{\\a}\\b}Top", "Top")]
        [TestCase("{{\u200B\\a}<c>\\b}Top", "Top")]
        [TestCase("{<i>\\a}x", "{<i>\\a}x")]
        [TestCase("{ \\an8}x", "{ \\an8}x")]
        [TestCase("{{\\a}", "{")]
        [TestCase("a {\u200B\\an8} b", "a b")]
        [TestCase("a\n{\u200B\\an8}\nb", "a\nb")]
        [TestCase("<i>{\u200B\\an8} b", "<i>b")]
        [TestCase("1\n2\n3\n{\\an8}4", "1\n2\n3")]
        [TestCase("<i\n>x", "<" + Z + "i\n>x")]
        [TestCase("a\u3000b\u00ADc", "a bc")]
        [TestCase("a{\\i1}b{\\i0}c", "abc")]
        [TestCase("{\\an8 never closed", "{\\an8 never closed")]
        [TestCase("{\\an8\nx}", "{\\an8\nx}")]
        [TestCase("{note} stays", "{note} stays")]
        [TestCase("a < b", "a <" + Z + " b")]
        [TestCase("<3", "<" + Z + "3")]
        [TestCase("<<i>>", "<" + Z + "<i>>")]
        [TestCase("<b<i>>", "<" + Z + "b<i>>")]
        [TestCase("line1\r\nline2", "line1\nline2")]
        [TestCase("a\n\n\nb", "a\nb")]
        [TestCase("\n\n a", "a")]
        [TestCase("a \n", "a")]
        [TestCase("  a   b\t c  ", "a b c")]
        [TestCase("a  \n  b", "a\nb")]
        [TestCase("1\n2\n3", "1\n2\n3")]
        [TestCase("1\n2\n3\n4\n5", "1\n2\n3")]
        [TestCase("<i>1\n2</i>\n3\n<b>4</b>", "<i>1\n2</i>\n3<b>")]
        [TestCase("a\n<i>\n</i>", "a<i></i>")]
        [TestCase("- Hi.\n- Hello.", "- Hi.\n- Hello.")]
        [TestCase("x\u202Ey\uFEFF", "xy")]
        [TestCase("a\u0007b", "a b")]
        public void SanitizeCue(string text, string expected)
        {
            Assert.AreEqual(expected, AsoText.SanitizeCue(text));
        }

        [Test]
        public void SanitizeCueCapsAtTwoHundredCharacters()
        {
            Assert.AreEqual(new string('a', 200), AsoText.SanitizeCue(new string('a', 250)));
            Assert.AreEqual(new string('a', 199), AsoText.SanitizeCue(new string('a', 199) + " b"));
            Assert.AreEqual(new string('a', 199), AsoText.SanitizeCue(new string('a', 199) + "\nb"));
            Assert.AreEqual(new string('a', 199), AsoText.SanitizeCue(new string('a', 199) + "<3"));
            Assert.AreEqual(new string('a', 199), AsoText.SanitizeCue(new string('a', 199) + "\uD83D\uDE00"));
            Assert.AreEqual(new string('a', 198) + "x", AsoText.SanitizeCue(new string('a', 198) + "<i>x</i>"));
            Assert.AreEqual("<i>" + new string('a', 193) + "</i>", AsoText.SanitizeCue("<i>" + new string('a', 193) + "</i>"));
            Assert.AreEqual(200, AsoText.SanitizeCue(new string('z', 3000000)).Length);
            Assert.AreEqual(AsoText.CUE_MAX, 200);
            Assert.AreEqual(AsoText.CUE_LINES, 3);
        }

        static readonly string[] Hostile =
        {
            "<", "<<", "<<<<", "<b", "<b>", "</b>", "<b><", "<<b>size=9>", "<si<b>ze=9>x", "<<<b>>>", "<i<i<i>>>", "<#<b>fff>", "</<b>color>",
            "<\u200Bb>", "<\u202Eb>", "< b>", "<\tb>", "<b\n>", "<1<b>:00>", "{\\<b>}", "{\\an8}<{\\an8}b>", "<{\\an8}size=99>", "a<b{\\x}>c",
            "<noparse><</noparse>size=9>", "<i></i<b>>", "<b <b> >", "<<i>b>", "<<i>size=9>", "<<i> size=9>", "<</i>color=red>",
        };

        static int UnguardedBracket(string text, bool tagsAllowed)
        {
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] != '<') continue;
                if (i + 1 < text.Length && text[i + 1] == '\u200B') continue;
                if (tagsAllowed)
                {
                    string rest = text.Substring(i).ToLowerInvariant();
                    if (rest.StartsWith("<i>") || rest.StartsWith("<b>") || rest.StartsWith("<u>")) continue;
                    if (rest.StartsWith("</i>") || rest.StartsWith("</b>") || rest.StartsWith("</u>")) continue;
                }
                return i;
            }
            return -1;
        }

        [Test]
        public void NoTagSurvivesInATitle()
        {
            foreach (string text in Hostile)
            {
                string cleaned = AsoText.CleanTitle(text);
                Assert.AreEqual(-1, UnguardedBracket(cleaned, false), text + " -> " + cleaned);
                Assert.AreEqual(cleaned, AsoText.CleanTitle(cleaned), "idempotent: " + text);
            }
        }

        [Test]
        public void OnlyKeptTagsSurviveInACue()
        {
            foreach (string text in Hostile)
            {
                string cleaned = AsoText.SanitizeCue(text);
                Assert.AreEqual(-1, UnguardedBracket(cleaned, true), text + " -> " + cleaned);
                Assert.AreEqual(cleaned, AsoText.SanitizeCue(cleaned), "idempotent: " + text);
            }
        }

        [TestCase(0, "0", "00000000")]
        [TestCase(-412, "-412", "fffffe64")]
        [TestCase(int.MinValue, "-2147483648", "80000000")]
        [TestCase(int.MaxValue, "2147483647", "7fffffff")]
        public void NumbersIgnoreTheLocaleOfTheClient(int value, string dec, string hex)
        {
            CultureInfo before = CultureInfo.CurrentCulture;
            CultureInfo odd = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            odd.NumberFormat.NegativeSign = "\u2212";
            CultureInfo.CurrentCulture = odd;
            try
            {
                Assert.AreEqual(dec, AsoText.Int(value));
                Assert.AreEqual(hex, AsoText.Hex8(value));
            }
            finally
            {
                CultureInfo.CurrentCulture = before;
            }
        }

        [Test]
        public void RandomTextKeepsTheGuarantees()
        {
            char[] alphabet = "<>/#=ibu a1{}\\\n\u200B\u202E\uD83D\uDE00".ToCharArray();
            Random random = new Random(20261223);
            for (int round = 0; round < 4000; round++)
            {
                char[] chars = new char[random.Next(0, 400)];
                for (int i = 0; i < chars.Length; i++) chars[i] = alphabet[random.Next(alphabet.Length)];
                string text = new string(chars);

                string title = AsoText.CleanTitle(text);
                Assert.LessOrEqual(title.Length, AsoK.TITLE_MAX);
                Assert.AreEqual(-1, UnguardedBracket(title, false), "title of " + text);
                Assert.AreEqual(-1, title.IndexOf('\n'));
                Assert.AreEqual(title, title.Trim(' '));
                Assert.AreEqual(title, AsoText.CleanTitle(title));
                if (title.Length > 0) Assert.IsFalse(char.IsHighSurrogate(title, title.Length - 1));

                string cue = AsoText.SanitizeCue(text);
                Assert.LessOrEqual(cue.Length, AsoText.CUE_MAX);
                Assert.AreEqual(-1, UnguardedBracket(cue, true), "cue of " + text);
                Assert.LessOrEqual(cue.Split('\n').Length, AsoText.CUE_LINES);
                Assert.AreEqual(-1, cue.IndexOf("\n\n", StringComparison.Ordinal));
                if (cue.Length > 0) Assert.IsFalse(char.IsHighSurrogate(cue, cue.Length - 1));
                Assert.AreEqual(cue, AsoText.SanitizeCue(cue), "cue of " + text);
            }
        }
    }
}
