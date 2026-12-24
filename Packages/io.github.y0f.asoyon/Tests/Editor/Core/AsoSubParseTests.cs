using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using Asoyon.Core;
using NUnit.Framework;

namespace Asoyon.Tests
{
    public class AsoSubParseTests
    {
        private static readonly int[] Slices = { 1, 2, 3, 7, 200, 100000 };

        private int[] starts;
        private int[] ends;
        private string[] texts;
        private int[] state;
        private int steps;
        private string[] raws;

        [SetUp]
        public void SetUp()
        {
            Size(AsoSubParse.MAX_CUES);
        }

        private void Size(int n)
        {
            starts = new int[n];
            ends = new int[n];
            texts = new string[n];
        }

        private int Parse(string text, int slice = 200)
        {
            state = AsoSubParse.Begin(text);
            steps = 1;
            while (!AsoSubParse.Step(state, text, slice, starts, ends, texts))
            {
                steps++;
                Assert.Less(steps, 1000000, "Step never finished");
            }
            raws = Raws(text);
            Assert.AreEqual(AsoSubParse.Count(state), raws.Length, "cues of the line-by-line parse");
            return AsoSubParse.Count(state);
        }

        // The joined lines of every cue, in output order, read from the text range the parser holds while one line is parsed per Step.
        // It does not go through AsoText.SanitizeCue, so it checks the range itself.
        private string[] Raws(string text)
        {
            int[] s = new int[starts.Length];
            int[] e = new int[ends.Length];
            string[] x = new string[texts.Length];
            List<int> order = new List<int>();
            List<string> found = new List<string>();
            int[] st = AsoSubParse.Begin(text);
            bool done = false;
            while (!done)
            {
                int count = AsoSubParse.Count(st);
                int from = st[AsoSubParse.S_FROM];
                int to = st[AsoSubParse.S_TO];
                int start = st[AsoSubParse.S_START];
                done = AsoSubParse.Step(st, text, 1, s, e, x);
                if (AsoSubParse.Count(st) == count) continue;
                Assert.AreEqual(count + 1, AsoSubParse.Count(st), "one line gives at most one cue");
                // A timing line clears the range of the cue it ends; every other line leaves it in place.
                if (st[AsoSubParse.S_FROM] >= 0)
                {
                    from = st[AsoSubParse.S_FROM];
                    to = st[AsoSubParse.S_TO];
                    start = st[AsoSubParse.S_START];
                }
                int at = order.Count;
                while (at > 0 && order[at - 1] > start) at--;
                order.Insert(at, start);
                found.Insert(at, text.Substring(from, to - from).Replace("\r\n", "\n"));
            }
            return found.ToArray();
        }

        // The cue text is whatever AsoText.SanitizeCue makes of the joined lines; C6 owns and tests that function.
        private static string Clean(string raw)
        {
            return AsoText.SanitizeCue(raw);
        }

        private void AssertCue(int i, int start, int end, string raw)
        {
            Assert.AreEqual(start, starts[i], "start of cue " + i);
            Assert.AreEqual(end, ends[i], "end of cue " + i);
            Assert.AreEqual(raw, raws[i], "raw text of cue " + i);
            Assert.AreEqual(Clean(raw), texts[i], "text of cue " + i);
        }

        private static string Fixture(string name, [CallerFilePath] string here = "")
        {
            string path = Path.Combine(Path.GetDirectoryName(here), "..", "Fixtures", "Subtitles", name);
            return File.ReadAllText(path, Encoding.UTF8).Replace("\r\n", "\n");
        }

        private static string Cues(int n, int firstMs, int stepMs)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < n; i++)
            {
                sb.Append(i + 1).Append('\n');
                sb.Append(Srt(firstMs + i * stepMs)).Append(" --> ").Append(Srt(firstMs + i * stepMs + stepMs / 2)).Append('\n');
                sb.Append("cue ").Append(i).Append("\n\n");
            }
            return sb.ToString();
        }

        private static string Srt(int ms)
        {
            return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}:{2:00},{3:000}", ms / 3600000, ms / 60000 % 60, ms / 1000 % 60, ms % 1000);
        }

        [Test]
        public void BeginOnNullIsFinishedAndEmpty()
        {
            Assert.AreEqual(0, Parse(null));
            Assert.AreEqual(1, steps);
            Assert.AreEqual(0, state[AsoSubParse.S_CUT]);
        }

        [TestCase("")]
        [TestCase("\n")]
        [TestCase("\n\n\r\n  \n")]
        [TestCase("WEBVTT")]
        [TestCase("WEBVTT\n\n")]
        [TestCase("\uFEFF")]
        [TestCase("1\nno timing line here\n")]
        public void TextWithoutCuesGivesNone(string text)
        {
            Assert.AreEqual(0, Parse(text));
            Assert.AreEqual(0, state[AsoSubParse.S_CUT]);
        }

        [TestCase("WEBVTT\n\n00:01.000 --> 00:02.000\na", 1, 0)]
        [TestCase("\uFEFFWEBVTT\n\n00:01.000 --> 00:02.000\na", 1, 1)]
        [TestCase("WEBVTT", 1, 0)]
        [TestCase("1\n00:00:01,000 --> 00:00:02,000\na", 0, 0)]
        [TestCase("\uFEFF1\n00:00:01,000 --> 00:00:02,000\na", 0, 1)]
        [TestCase(" WEBVTT\n", 0, 0)]
        [TestCase("webvtt\n", 0, 0)]
        [TestCase("1\nWEBVTT\n", 0, 0)]
        [TestCase("", 0, 0)]
        public void BeginDetectsTheFormatAndSkipsTheByteOrderMark(string text, int vtt, int pos)
        {
            int[] s = AsoSubParse.Begin(text);
            Assert.AreEqual(AsoSubParse.S_SIZE, s.Length);
            Assert.AreEqual(vtt, s[AsoSubParse.S_VTT]);
            Assert.AreEqual(pos, s[AsoSubParse.S_POS]);
            Assert.AreEqual(text.Length, s[AsoSubParse.S_LIMIT]);
            Assert.AreEqual(0, s[AsoSubParse.S_DONE]);
            Assert.AreEqual(0, AsoSubParse.Count(s));
        }

        [TestCase("\uFEFF1\n00:00:01,000 --> 00:00:02,000\na\n")]
        [TestCase("\uFEFF00:00:01,000 --> 00:00:02,000\na\n")]
        [TestCase("\uFEFFWEBVTT\n\n00:01.000 --> 00:02.000\na\n")]
        public void ByteOrderMarkDoesNotHideTheFirstCue(string text)
        {
            Assert.AreEqual(1, Parse(text));
            AssertCue(0, 1000, 2000, "a");
        }

        [TestCase("00:00:01,000 --> 00:00:04,000", 1000, 4000)]
        [TestCase("00:00:01.000 --> 00:00:04.000", 1000, 4000)]
        [TestCase("00:01.500 --> 00:04.250", 1500, 4250)]
        [TestCase("00:00.000 --> 00:00.001", 0, 1)]
        [TestCase("1:02:03,004 --> 1:02:05,678", 3723004, 3725678)]
        [TestCase("01:02:03,004 --> 01:02:05,678", 3723004, 3725678)]
        [TestCase("100:00:00.000 --> 100:00:00.001", 360000000, 360000001)]
        [TestCase("00:00:00,000 --> 500:59:59,999", 0, 1803599999)]
        [TestCase("0:0:1,0 --> 0:0:2", 1000, 2000)]
        [TestCase("00:00:01 --> 00:00:02", 1000, 2000)]
        [TestCase("00:00:01,5 --> 00:00:01,75", 1500, 1750)]
        [TestCase("00:00:01,007 --> 00:00:01,05", 1007, 1050)]
        [TestCase("00:00:01,1234 --> 00:00:01,999999", 1123, 1999)]
        [TestCase("00:00:01,000-->00:00:04,000", 1000, 4000)]
        [TestCase("  00:00:01,000   -->   00:00:04,000  ", 1000, 4000)]
        [TestCase("\t00:00:01,000\t-->\t00:00:04,000\t", 1000, 4000)]
        [TestCase("00:01.000 --> 00:04.000 line:0 position:20% align:start", 1000, 4000)]
        [TestCase("00:01.000 --> 00:04.000\tregion:top", 1000, 4000)]
        [TestCase("00:00:01,000 --> 00:00:04,000 X1:10 X2:20 Y1:30 Y2:40", 1000, 4000)]
        [TestCase("00:00:01,000 --> 00:00:04,000 --> 00:00:09,000", 1000, 4000)]
        [TestCase("00:00:01,000 --> 00:00:01,000", -1, -1)]
        [TestCase("00:00:04,000 --> 00:00:01,000", -1, -1)]
        [TestCase("501:00:00.000 --> 502:00:00.000", -1, -1)]
        [TestCase("00:00:00.000 --> 501:00:00.000", -1, -1)]
        [TestCase("0000:00:01.000 --> 00:00:04.000", -1, -1)]
        [TestCase("00:60:00.000 --> 01:10:00.000", -1, -1)]
        [TestCase("00:00:60.000 --> 00:02:00.000", -1, -1)]
        [TestCase("60:00.000 --> 61:00.000", -1, -1)]
        [TestCase("00:00:001.000 --> 00:00:04.000", -1, -1)]
        [TestCase("00:00:01;000 --> 00:00:04;000", -1, -1)]
        [TestCase("00:00:01, --> 00:00:04,000", -1, -1)]
        [TestCase("00:00:01,000 --> 00:00:04.", -1, -1)]
        [TestCase("00:00:01,00x --> 00:00:04,000", -1, -1)]
        [TestCase("00:00:01,000 --> 00:00:04,0x0", -1, -1)]
        [TestCase(":00:01,000 --> 00:00:04,000", -1, -1)]
        [TestCase("00::01,000 --> 00:00:04,000", -1, -1)]
        [TestCase("00:00:,000 --> 00:00:04,000", -1, -1)]
        [TestCase("00:00:00:01,000 --> 00:00:04,000", -1, -1)]
        [TestCase("-00:00:01,000 --> 00:00:04,000", -1, -1)]
        [TestCase("+00:00:01,000 --> 00:00:04,000", -1, -1)]
        [TestCase("a0:00:01,000 --> 00:00:04,000", -1, -1)]
        [TestCase("00:00:0１,000 --> 00:00:04,000", -1, -1)]
        [TestCase("1 --> 4", -1, -1)]
        [TestCase("1,000 --> 4,000", -1, -1)]
        [TestCase("90.5 --> 95.5", -1, -1)]
        [TestCase("1h2m3s --> 1h2m4s", -1, -1)]
        [TestCase(" --> 00:00:04,000", -1, -1)]
        [TestCase("00:00:01,000 --> ", -1, -1)]
        [TestCase("00:00:01,000 -->", -1, -1)]
        [TestCase("-->", -1, -1)]
        [TestCase("00:00:01,000 00:00:02,000 --> 00:00:04,000", -1, -1)]
        public void TimingLines(string line, int start, int end)
        {
            int count = Parse(line + "\ntext\n");
            if (start < 0)
            {
                Assert.AreEqual(0, count);
                return;
            }
            Assert.AreEqual(1, count);
            AssertCue(0, start, end, "text");
        }

        [TestCase("nl-NL")]
        [TestCase("tr-TR")]
        [TestCase("ar-SA")]
        [TestCase("ja-JP")]
        public void TimingDoesNotDependOnTheCulture(string culture)
        {
            CultureInfo before = Thread.CurrentThread.CurrentCulture;
            Thread.CurrentThread.CurrentCulture = new CultureInfo(culture);
            try
            {
                Assert.AreEqual(2, Parse("1\n00:00:01,500 --> 00:00:04.250\ni\n\n2\n01:02:03.004 --> 01:02:05,678\nI\n"));
                AssertCue(0, 1500, 4250, "i");
                AssertCue(1, 3723004, 3725678, "I");
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = before;
            }
        }

        private void AssertBasic(int count)
        {
            Assert.AreEqual(3, count);
            AssertCue(0, 1000, 4000, "Hello, world.");
            AssertCue(1, 5500, 7250, "<i>Two lines</i>\nof text.");
            AssertCue(2, 3723004, 3725678, "こんにちは、世界。");
            Assert.AreEqual(0, state[AsoSubParse.S_CUT]);
        }

        [Test]
        public void SrtFixtureInEverySliceSize([ValueSource(nameof(Slices))] int slice, [Values(false, true)] bool crlf)
        {
            string text = Fixture("basic.srt");
            if (crlf) text = text.Replace("\n", "\r\n");
            AssertBasic(Parse(text, slice));
            Assert.AreEqual(0, state[AsoSubParse.S_VTT]);
        }

        [Test]
        public void VttFixtureInEverySliceSize([ValueSource(nameof(Slices))] int slice, [Values(false, true)] bool crlf)
        {
            string text = Fixture("basic.vtt");
            if (crlf) text = text.Replace("\n", "\r\n");
            AssertBasic(Parse(text, slice));
            Assert.AreEqual(1, state[AsoSubParse.S_VTT]);
        }

        [Test]
        public void MessyFixtureInEverySliceSize([ValueSource(nameof(Slices))] int slice, [Values(false, true)] bool crlf)
        {
            string text = Fixture("messy.srt");
            if (crlf) text = text.Replace("\n", "\r\n");
            Assert.AreEqual(5, Parse(text, slice));
            AssertCue(0, 1000, 3000, "first");
            AssertCue(1, 2000, 6000, "second, overlapping\n4");
            AssertCue(2, 10000, 12000, "third");
            AssertCue(3, 20000, 21000, "fourth, no blank line before");
            AssertCue(4, 60500, 61000, "last, no newline at the end");
            Assert.AreEqual(0, state[AsoSubParse.S_CUT]);
        }

        [Test]
        public void StepTakesAtMostMaxLinesPerCall()
        {
            string text = Cues(10, 0, 1000);
            Assert.AreEqual(10, Parse(text, 4));
            Assert.AreEqual(10, steps);
            Assert.AreEqual(10, Parse(text, 40));
            Assert.AreEqual(1, steps);
            Assert.AreEqual(10, Parse(text, 39));
            Assert.AreEqual(2, steps);
        }

        [Test]
        public void StepReportsCuesAsTheyComplete()
        {
            string text = Cues(3, 0, 1000);
            int[] s = AsoSubParse.Begin(text);
            Assert.IsFalse(AsoSubParse.Step(s, text, 3, starts, ends, texts));
            Assert.AreEqual(0, AsoSubParse.Count(s));
            Assert.IsFalse(AsoSubParse.Step(s, text, 1, starts, ends, texts));
            Assert.AreEqual(1, AsoSubParse.Count(s));
            Assert.IsFalse(AsoSubParse.Step(s, text, 4, starts, ends, texts));
            Assert.AreEqual(2, AsoSubParse.Count(s));
            Assert.IsTrue(AsoSubParse.Step(s, text, 4, starts, ends, texts));
            Assert.AreEqual(3, AsoSubParse.Count(s));
        }

        [TestCase(0)]
        [TestCase(-1)]
        [TestCase(int.MinValue)]
        public void StepWithoutLinesMakesNoProgress(int maxLines)
        {
            string text = Cues(2, 0, 1000);
            int[] s = AsoSubParse.Begin(text);
            Assert.IsFalse(AsoSubParse.Step(s, text, maxLines, starts, ends, texts));
            Assert.AreEqual(0, s[AsoSubParse.S_POS]);
            Assert.IsTrue(AsoSubParse.Step(s, text, 100, starts, ends, texts));
            Assert.AreEqual(2, AsoSubParse.Count(s));
        }

        [Test]
        public void StepAfterTheEndChangesNothing()
        {
            string text = Cues(3, 0, 1000);
            Assert.AreEqual(3, Parse(text));
            int[] snapshot = (int[])state.Clone();
            int[] startsBefore = (int[])starts.Clone();
            Assert.IsTrue(AsoSubParse.Step(state, text, 200, starts, ends, texts));
            Assert.IsTrue(AsoSubParse.Step(state, null, 200, null, null, null));
            CollectionAssert.AreEqual(snapshot, state);
            CollectionAssert.AreEqual(startsBefore, starts);
        }

        [Test]
        public void LastCueWithoutATrailingNewlineIsKept()
        {
            Assert.AreEqual(1, Parse("00:00:01,000 --> 00:00:02,000\nlast"));
            AssertCue(0, 1000, 2000, "last");
            Assert.AreEqual(1, Parse("00:00:01,000 --> 00:00:02,000\r\nlast\r"));
            AssertCue(0, 1000, 2000, "last");
        }

        [Test]
        public void TimingLineAtTheEndWithoutTextIsDropped()
        {
            Assert.AreEqual(1, Parse("00:00:01,000 --> 00:00:02,000\na\n\n00:00:03,000 --> 00:00:04,000"));
            Assert.AreEqual(1, Parse("00:00:01,000 --> 00:00:02,000\na\n\n00:00:03,000 --> 00:00:04,000\n\n\n"));
        }

        [Test]
        public void CueWithoutTextIsDropped()
        {
            Assert.AreEqual(2, Parse("1\n00:00:01,000 --> 00:00:02,000\n\n2\n00:00:03,000 --> 00:00:04,000\nb\n\n3\n00:00:05,000 --> 00:00:06,000\n2\n"));
            AssertCue(0, 3000, 4000, "b");
            AssertCue(1, 5000, 6000, "2");
        }

        [Test]
        public void CueWhoseSanitizedTextIsEmptyIsDropped()
        {
            int expected = Clean("{\\an8}") == "" ? 1 : 2;
            Assert.AreEqual(expected, Parse("00:00:01,000 --> 00:00:02,000\n{\\an8}\n\n00:00:03,000 --> 00:00:04,000\nb\n"));
            AssertCue(expected - 1, 3000, 4000, "b");
        }

        [Test]
        public void CueTextGoesThroughSanitizeCueWithItsLinesJoinedByNewlines()
        {
            const string raw = "{\\an8}<font color=\"red\">a</font> < b\n<i>c</i>\n<b>d</b>\ne";
            Assert.AreEqual(1, Parse("00:00:01,000 --> 00:00:02,000\r\n" + raw.Replace("\n", "\r\n") + "\r\n\r\n"));
            AssertCue(0, 1000, 2000, raw);
        }

        [TestCase("Tom &amp; Jerry", "Tom & Jerry")]
        [TestCase("a&nbsp;b", "a b")]
        [TestCase("&lt;3", "<\u200B3", Description = "a loose bracket is kept apart, as in any cue")]
        [TestCase("&amp;lt;", "&lt;", Description = "decoded once")]
        [TestCase("&lt;size=900&gt;big&lt;/size&gt;", "big", Description = "a reference brings no tag past the rules")]
        [TestCase("Q&A; R&D", "Q&A; R&D")]
        public void WebVttReferencesAreDecodedBeforeTheTagRules(string cue, string expected)
        {
            Assert.AreEqual(1, Parse("WEBVTT\n\n00:01.000 --> 00:02.000\n" + cue + "\n"));
            Assert.AreEqual(expected, texts[0]);
            Assert.AreEqual(1, Parse("00:00:01,000 --> 00:00:02,000\n" + cue + "\n"));
            Assert.AreEqual(Clean(cue), texts[0], "SubRip has no references");
        }

        [Test]
        public void LeadingAndInnerSpacesOfTheTextAreKept()
        {
            Assert.AreEqual(1, Parse("00:00:01,000 --> 00:00:02,000\n  - a  b \n\t- c\n"));
            AssertCue(0, 1000, 2000, "  - a  b \n\t- c");
        }

        [TestCase("")]
        [TestCase(" ")]
        [TestCase("   \t ")]
        [TestCase("\r")]
        [TestCase(" \r")]
        public void BlankLineEndsACue(string blank)
        {
            Assert.AreEqual(2, Parse("00:00:01,000 --> 00:00:02,000\na\n" + blank + "\nnot text\n00:00:03,000 --> 00:00:04,000\nb\n"));
            AssertCue(0, 1000, 2000, "a");
            AssertCue(1, 3000, 4000, "b");
        }

        [Test]
        public void TimingLineInsideTextStartsTheNextCue()
        {
            Assert.AreEqual(2, Parse("00:00:01,000 --> 00:00:02,000\na\n00:00:03,000 --> 00:00:04,000\nb\n"));
            AssertCue(0, 1000, 2000, "a");
            AssertCue(1, 3000, 4000, "b");
        }

        [Test]
        public void TwoTimingLinesInARowKeepTheSecond()
        {
            Assert.AreEqual(1, Parse("00:00:01,000 --> 00:00:02,000\n00:00:03,000 --> 00:00:04,000\nb\n"));
            AssertCue(0, 3000, 4000, "b");
        }

        [Test]
        public void ArrowInsideTextThatIsNoTimingStaysText()
        {
            Assert.AreEqual(1, Parse("00:00:01,000 --> 00:00:02,000\na --> b\nc\n"));
            AssertCue(0, 1000, 2000, "a --> b\nc");
        }

        [Test]
        public void TextRangeOfOneCue([Values(false, true)] bool crlf, [Values(false, true)] bool newlineAtTheEnd)
        {
            string[] cases = { "one", "one\ntwo\nthree", "  lead\n\ttab ", "a --> b", "1" };
            foreach (string raw in cases)
            {
                string text = "7\n00:00:01,000 --> 00:00:02,000\n" + raw + (newlineAtTheEnd ? "\n" : "");
                if (crlf) text = text.Replace("\n", "\r\n");
                foreach (int slice in Slices)
                {
                    Assert.AreEqual(1, Parse(text, slice));
                    AssertCue(0, 1000, 2000, raw);
                    string held = text.Substring(state[AsoSubParse.S_FROM], state[AsoSubParse.S_TO] - state[AsoSubParse.S_FROM]);
                    Assert.AreEqual(raw, held.Replace("\r\n", "\n"), "slice " + slice);
                }
            }
        }

        [Test]
        public void TimingLineWithBadValuesInsideTextEndsTheCueAndDropsItsOwnBlock()
        {
            Assert.AreEqual(1, Parse("00:00:01,000 --> 00:00:02,000\nhello\n2\n00:00:05,000 --> 00:00:04,000\nbad\n"));
            AssertCue(0, 1000, 2000, "hello\n2");

            Assert.AreEqual(2, Parse("00:00:01,000 --> 00:00:02,000\nhello\n00:00:05,000 --> 00:00:05,000\nbad\n00:00:07,000 --> 00:00:08,000\nalso bad\n\n00:00:09,000 --> 00:00:10,000\nnext\n"));
            AssertCue(0, 1000, 2000, "hello");
            AssertCue(1, 9000, 10000, "next");
        }

        [TestCase("00:00:05,000 --> soon")]
        [TestCase("later --> 00:00:05,000")]
        [TestCase("00:00:05,000 -> 00:00:06,000")]
        public void LineWithoutTwoTimestampsStaysText(string line)
        {
            Assert.AreEqual(1, Parse("00:00:01,000 --> 00:00:02,000\na\n" + line + "\n"));
            AssertCue(0, 1000, 2000, "a\n" + line);
        }

        [Test]
        public void InvalidTimingLineDropsItsBlockOnly()
        {
            Assert.AreEqual(1, Parse("1\n00:00:04,000 --> 00:00:01,000\nlost\nalso lost\n\n2\n00:00:05,000 --> 00:00:06,000\nkept\n"));
            AssertCue(0, 5000, 6000, "kept");
        }

        [Test]
        public void ValidTimingInsideADroppedBlockIsDroppedToo()
        {
            Assert.AreEqual(0, Parse("x --> y\n00:00:05,000 --> 00:00:06,000\nlost\n"));
        }

        [TestCase("NOTE")]
        [TestCase("NOTE a comment")]
        [TestCase("NOTE\ta comment")]
        [TestCase("STYLE")]
        [TestCase("STYLE ")]
        [TestCase("REGION")]
        public void VttBlockIsSkippedToTheNextBlankLine(string head)
        {
            Assert.AreEqual(1, Parse("WEBVTT\n\n" + head + "\n00:01.000 --> 00:02.000\nhidden\n\n00:03.000 --> 00:04.000\nshown\n"));
            AssertCue(0, 3000, 4000, "shown");
        }

        [TestCase("NOTEBOOK")]
        [TestCase("NOTE-1")]
        [TestCase("note")]
        [TestCase(" NOTE")]
        [TestCase("STYLES")]
        [TestCase("REGIONAL")]
        [TestCase("cue 1")]
        [TestCase("1")]
        public void VttCueIdentifierIsIgnored(string id)
        {
            Assert.AreEqual(1, Parse("WEBVTT\n\n" + id + "\n00:01.000 --> 00:02.000\nshown\n"));
            AssertCue(0, 1000, 2000, "shown");
        }

        [TestCase("NOTE")]
        [TestCase("STYLE")]
        [TestCase("REGION")]
        public void BlockWordsMeanNothingInSrt(string head)
        {
            Assert.AreEqual(1, Parse(head + "\n00:00:01,000 --> 00:00:02,000\n" + head + "\n"));
            AssertCue(0, 1000, 2000, head);
        }

        [Test]
        public void VttBlockWordInsideCueTextIsText()
        {
            Assert.AreEqual(1, Parse("WEBVTT\n\n00:01.000 --> 00:02.000\nNOTE\nSTYLE\n"));
            AssertCue(0, 1000, 2000, "NOTE\nSTYLE");
        }

        [Test]
        public void VttHeaderLinesAreIgnored()
        {
            Assert.AreEqual(1, Parse("WEBVTT Kind: captions\nLanguage: en\n\n00:01.000 --> 00:02.000\na\n"));
            AssertCue(0, 1000, 2000, "a");
        }

        [Test]
        public void CuesComeOutInStartOrder()
        {
            StringBuilder sb = new StringBuilder();
            int n = 500;
            int[] order = new int[n];
            int x = 12345;
            for (int i = 0; i < n; i++)
            {
                x = x * 1103515245 + 12345;
                order[i] = (x >> 8 & 0x7FFFFFFF) % 3000 * 100;
                sb.Append(Srt(order[i])).Append(" --> ").Append(Srt(order[i] + 50)).Append("\ncue ").Append(i).Append("\n\n");
            }
            Assert.AreEqual(n, Parse(sb.ToString(), 17));

            bool[] seen = new bool[n];
            for (int i = 0; i < n; i++)
            {
                if (i > 0) Assert.LessOrEqual(starts[i - 1], starts[i]);
                Assert.AreEqual(starts[i] + 50, ends[i]);
                int source = -1;
                for (int k = 0; k < n; k++)
                {
                    if (!seen[k] && order[k] == starts[i])
                    {
                        source = k;
                        break;
                    }
                }
                Assert.GreaterOrEqual(source, 0);
                seen[source] = true;
                Assert.AreEqual(Clean("cue " + source), texts[i], "equal starts keep the order of the file");
            }
        }

        [Test]
        public void ReversedFileIsSorted()
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 9; i >= 0; i--) sb.Append(Srt(i * 1000)).Append(" --> ").Append(Srt(i * 1000 + 500)).Append("\ncue ").Append(i).Append("\n\n");
            Assert.AreEqual(10, Parse(sb.ToString(), 5));
            for (int i = 0; i < 10; i++) AssertCue(i, i * 1000, i * 1000 + 500, "cue " + i);
        }

        [Test]
        public void EqualStartsKeepFileOrder()
        {
            Assert.AreEqual(4, Parse(
                "00:00:05,000 --> 00:00:06,000\nlate\n\n00:00:01,000 --> 00:00:02,000\na\n\n00:00:01,000 --> 00:00:03,000\nb\n\n00:00:01,000 --> 00:00:04,000\nc\n"));
            AssertCue(0, 1000, 2000, "a");
            AssertCue(1, 1000, 3000, "b");
            AssertCue(2, 1000, 4000, "c");
            AssertCue(3, 5000, 6000, "late");
        }

        [Test]
        public void ExactlyMaxCuesIsNotCut()
        {
            Assert.AreEqual(AsoSubParse.MAX_CUES, Parse(Cues(AsoSubParse.MAX_CUES, 0, 100), 1000));
            Assert.AreEqual(0, state[AsoSubParse.S_CUT]);
            AssertCue(AsoSubParse.MAX_CUES - 1, 499900, 499950, "cue 4999");
        }

        [Test]
        public void TrackIsCutAfterMaxCues()
        {
            Size(AsoSubParse.MAX_CUES + 10);
            Assert.AreEqual(AsoSubParse.MAX_CUES, Parse(Cues(AsoSubParse.MAX_CUES + 5, 0, 100), 1000));
            Assert.AreEqual(1, state[AsoSubParse.S_CUT]);
            AssertCue(AsoSubParse.MAX_CUES - 1, 499900, 499950, "cue 4999");
            Assert.IsNull(texts[AsoSubParse.MAX_CUES]);
            Assert.AreEqual(0, starts[AsoSubParse.MAX_CUES]);
        }

        [Test]
        public void TrackIsCutAtTheSmallestOutputArray()
        {
            starts = new int[7];
            ends = new int[3];
            texts = new string[5];
            Assert.AreEqual(3, Parse(Cues(4, 0, 1000)));
            Assert.AreEqual(1, state[AsoSubParse.S_CUT]);
            AssertCue(2, 2000, 2500, "cue 2");

            ends = new int[4];
            Assert.AreEqual(4, Parse(Cues(4, 0, 1000)));
            Assert.AreEqual(0, state[AsoSubParse.S_CUT]);
        }

        [Test]
        public void EmptyCueAfterTheCapDoesNotCountAsCut()
        {
            Size(2);
            Assert.AreEqual(2, Parse(Cues(2, 0, 1000) + "00:01:00,000 --> 00:01:01,000\n\n"));
            Assert.AreEqual(0, state[AsoSubParse.S_CUT]);
        }

        private static string Padded(string head, int length, string tail)
        {
            return head + new string('\n', length - head.Length) + tail;
        }

        [Test]
        public void TextOfExactlyMaxCharsIsNotCut()
        {
            const string tail = "00:10:00,000 --> 00:10:01,000\nb";
            string text = Padded("00:00:01,000 --> 00:00:02,000\na\n", AsoSubParse.MAX_CHARS - tail.Length, tail);
            Assert.AreEqual(AsoSubParse.MAX_CHARS, text.Length);
            Assert.AreEqual(2, Parse(text, 100000));
            Assert.AreEqual(0, state[AsoSubParse.S_CUT]);
            AssertCue(1, 600000, 601000, "b");
        }

        [Test]
        public void TextOverMaxCharsIsCutAtTheLastWholeLine()
        {
            string text = Padded("00:00:01,000 --> 00:00:02,000\na\n", AsoSubParse.MAX_CHARS - 40, "00:10:00,000 --> 00:10:01,000\nkept\nthis line crosses the limit\n\n00:20:00,000 --> 00:20:01,000\nlost\n");
            Assert.Greater(text.Length, AsoSubParse.MAX_CHARS);
            foreach (int slice in new[] { 1000, 100000, AsoSubParse.MAX_CHARS - 71, AsoSubParse.MAX_CHARS - 70, AsoSubParse.MAX_CHARS - 69 })
            {
                Assert.AreEqual(2, Parse(text, slice), "slice " + slice);
                Assert.AreEqual(1, state[AsoSubParse.S_CUT]);
                Assert.AreEqual(AsoSubParse.MAX_CHARS, state[AsoSubParse.S_LIMIT]);
                AssertCue(1, 600000, 601000, "kept");
            }
        }

        [Test]
        public void LineThatEndsExactlyAtTheLimitIsKept()
        {
            const string tail = "00:10:00,000 --> 00:10:01,000\nkept\n";
            string text = Padded("", AsoSubParse.MAX_CHARS - tail.Length, tail) + "lost\n";
            Assert.AreEqual(1, Parse(text, 100000));
            AssertCue(0, 600000, 601000, "kept");
            Assert.AreEqual(1, state[AsoSubParse.S_CUT]);

            text = Padded("", AsoSubParse.MAX_CHARS - tail.Length + 1, tail) + "lost\n";
            Assert.AreEqual(0, Parse(text, 100000), "the text line has its newline past the limit");
        }

        [Test]
        public void CuesBeyondTheSizeLimitAreNeverRead()
        {
            string text = Padded("", AsoSubParse.MAX_CHARS, "00:00:01,000 --> 00:00:02,000\na\n");
            Assert.AreEqual(0, Parse(text, 100000));
            Assert.AreEqual(1, state[AsoSubParse.S_CUT]);
        }

        [Test]
        public void ParsingOneTextTwiceGivesTheSameResult()
        {
            string text = Fixture("messy.srt");
            int count = Parse(text, 3);
            int[] s1 = (int[])starts.Clone();
            int[] e1 = (int[])ends.Clone();
            string[] t1 = (string[])texts.Clone();
            SetUp();
            Assert.AreEqual(count, Parse(text, 200));
            CollectionAssert.AreEqual(s1, starts);
            CollectionAssert.AreEqual(e1, ends);
            CollectionAssert.AreEqual(t1, texts);
        }

        [Test]
        public void TwoParsesCanInterleave()
        {
            string a = Cues(5, 0, 1000);
            string b = Fixture("basic.vtt");
            int[] sa = AsoSubParse.Begin(a);
            int[] sb = AsoSubParse.Begin(b);
            int[] bStarts = new int[10];
            int[] bEnds = new int[10];
            string[] bTexts = new string[10];
            bool doneA = false;
            bool doneB = false;
            for (int i = 0; i < 1000 && !(doneA && doneB); i++)
            {
                doneA = AsoSubParse.Step(sa, a, 2, starts, ends, texts);
                doneB = AsoSubParse.Step(sb, b, 3, bStarts, bEnds, bTexts);
            }
            Assert.AreEqual(5, AsoSubParse.Count(sa));
            Assert.AreEqual(3, AsoSubParse.Count(sb));
            raws = Raws(a);
            AssertCue(4, 4000, 4500, "cue 4");
            Assert.AreEqual(3723004, bStarts[2]);
        }
    }
}
