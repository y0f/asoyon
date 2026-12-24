using System.Text;
using Asoyon.Core;
using NUnit.Framework;

namespace Asoyon.Tests
{
    public class AsoTitleParseTests
    {
        const string Z = "\u200B";

        static string Title(string inner)
        {
            return AsoTitleParse.Extract("<html><head><title>" + inner + "</title></head></html>", "<title>", "</title>", 0);
        }

        [TestCase("<title>Hello</title>", "<title>", "</title>", "Hello")]
        [TestCase("<head><title>Hello - Site</title></head>", "<title>", " - Site</title>", "Hello")]
        [TestCase("<title>First</title><title>Second</title>", "<title>", "</title>", "First")]
        [TestCase("</title><title>After</title>", "<title>", "</title>", "After")]
        [TestCase("<meta property=\"og:title\" content=\"Quoted\"><title>x</title>", "og:title\" content=\"", "\"", "Quoted")]
        [TestCase("<title></title>", "<title>", "</title>", "")]
        [TestCase("<title>  spaced \n out  </title>", "<title>", "</title>", "spaced out")]
        [TestCase("<TITLE>Upper</TITLE>", "<title>", "</title>", "")]
        [TestCase("<title>No end", "<title>", "</title>", "")]
        [TestCase("No start</title>", "<title>", "</title>", "")]
        [TestCase("</title>only before<title>x", "<title>", "</title>", "")]
        [TestCase("", "<title>", "</title>", "")]
        [TestCase("<title>x</title>", "", "</title>", "")]
        [TestCase("<title>x</title>", "<title>", "", "")]
        [TestCase(null, "<title>", "</title>", "")]
        [TestCase("<title>x</title>", null, "</title>", "")]
        [TestCase("<title>x</title>", "<title>", null, "")]
        [TestCase("abcabc", "b", "b", "ca")]
        [TestCase("aXa", "a", "a", "X")]
        public void Extract(string page, string before, string after, string expected)
        {
            Assert.AreEqual(expected, AsoTitleParse.Extract(page, before, after, 0));
        }

        [TestCase("Tom &amp; Jerry", "Tom & Jerry")]
        [TestCase("&quot;Quoted&quot; &apos;x&apos;", "\"Quoted\" 'x'")]
        [TestCase("It&#39;s &#x27;it&#X27;", "It's 'it'")]
        [TestCase("a&nbsp;&nbsp;b", "a b")]
        [TestCase("&#12486;&#12473;&#12488;", "\u30C6\u30B9\u30C8")]
        [TestCase("&#x30C6;&#x30b9;", "\u30C6\u30B9")]
        [TestCase("&#128512;", "\uD83D\uDE00")]
        [TestCase("&#x1F600;!", "\uD83D\uDE00!")]
        [TestCase("&#x10FFFF;", "\uDBFF\uDFFF")]
        [TestCase("3 &lt; 4 &gt; 2", "3 <" + Z + " 4 > 2")]
        [TestCase("&lt;b&gt;bold&lt;/b&gt;", "<" + Z + "b>bold<" + Z + "/b>")]
        [TestCase("&lt;size=999&gt;big", "<" + Z + "size=999>big")]
        [TestCase("&amp;lt;b&amp;gt;", "&lt;b&gt;")]
        [TestCase("&amp;amp;", "&amp;")]
        [TestCase("&#38;lt;", "&lt;")]
        [TestCase("&#60;color=red&#62;x", "<" + Z + "color=red>x")]
        [TestCase("&#10;line&#13;&#9;break", "line break")]
        [TestCase("&#x202E;reversed", "reversed")]
        [TestCase("AT&T", "AT&T")]
        [TestCase("a & b; c", "a & b; c")]
        [TestCase("&", "&")]
        [TestCase("&;", "&;")]
        [TestCase("&#;", "&#;")]
        [TestCase("&#x;", "&#x;")]
        [TestCase("&#xZZ;", "&#xZZ;")]
        [TestCase("&#12a;", "&#12a;")]
        [TestCase("&#-5;", "&#-5;")]
        [TestCase("&#0;", "&#0;")]
        [TestCase("&#xD800;", "&#xD800;")]
        [TestCase("&#57343;", "&#57343;")]
        [TestCase("&#x110000;", "&#x110000;")]
        [TestCase("&#1114112;", "&#1114112;")]
        [TestCase("&#99999999999;", "&#99999999999;")]
        [TestCase("&#x0000041;", "&#x0000041;")]
        [TestCase("&unknown;", "&unknown;")]
        [TestCase("&AMP; &LT; &GT; &QUOT;", "& <" + Z + " > \"")]
        [TestCase("&Amp;", "&Amp;")]
        [TestCase("&NDASH;", "&NDASH;")]
        [TestCase("How to use &lt;div&gt; in HTML", "How to use <" + Z + "div> in HTML")]
        [TestCase("Artist &ndash; Song &raquo; Site", "Artist \u2013 Song \u00BB Site")]
        [TestCase("a&ndash;b", "a\u2013b")]
        [TestCase("a&mdash;b", "a\u2014b")]
        [TestCase("a&hellip;b", "a\u2026b")]
        [TestCase("a&lsquo;b", "a\u2018b")]
        [TestCase("a&rsquo;b", "a\u2019b")]
        [TestCase("a&ldquo;b", "a\u201Cb")]
        [TestCase("a&rdquo;b", "a\u201Db")]
        [TestCase("a&laquo;b", "a\u00ABb")]
        [TestCase("a&raquo;b", "a\u00BBb")]
        [TestCase("a&middot;b", "a\u00B7b")]
        [TestCase("a&bull;b", "a\u2022b")]
        [TestCase("a&copy;b", "a\u00A9b")]
        [TestCase("a&reg;b", "a\u00AEb")]
        [TestCase("a&trade;b", "a\u2122b")]
        [TestCase("&amp", "&amp")]
        [TestCase("&amp &lt;", "&amp <" + Z)]
        [TestCase("&verylongname;", "&verylongname;")]
        [TestCase("&&amp;&", "&&&")]
        [TestCase("&#38;&#x26;", "&&")]
        public void EntitiesAreDecodedOnce(string inner, string expected)
        {
            Assert.AreEqual(expected, Title(inner));
        }

        [Test]
        public void ResultIsCappedAtEightyCharacters()
        {
            Assert.AreEqual(new string('a', 80), Title(new string('a', 300)));
            StringBuilder entities = new StringBuilder();
            for (int i = 0; i < 100; i++) entities.Append("&amp;");
            Assert.AreEqual(new string('&', 80), Title(entities.ToString()));
            Assert.AreEqual(80, AsoK.TITLE_MAX);
        }

        [Test]
        public void ARunawayMatchIsCutBeforeItIsDecoded()
        {
            string page = "<title>" + new string(' ', 5000) + "far away" + new string('x', 2000000) + "</title>";
            Assert.AreEqual("", AsoTitleParse.Extract(page, "<title>", "</title>", 0));
            StringBuilder hidden = new StringBuilder();
            for (int i = 0; i < 128; i++) hidden.Append("&#x200B;");
            Assert.AreEqual("", Title(hidden + "T"));
            page = "<title>near" + new string(' ', 5000) + "far</title>";
            Assert.AreEqual("near", AsoTitleParse.Extract(page, "<title>", "</title>", 0));
        }

        [TestCase(0, "T")]
        [TestCase(-1, "T")]
        [TestCase(1000, "T")]
        [TestCase(21, "T")]
        [TestCase(20, "T")]
        [TestCase(19, "")]
        [TestCase(1, "")]
        public void APageOverTheCapIsDropped(int maxPageChars, string expected)
        {
            string page = "<title>T</title>tail";
            Assert.AreEqual(20, page.Length);
            Assert.AreEqual(expected, AsoTitleParse.Extract(page, "<title>", "</title>", maxPageChars));
        }

        [Test]
        public void MarkersAreMatchedOrdinally()
        {
            System.Globalization.CultureInfo before = System.Globalization.CultureInfo.CurrentCulture;
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("en-US");
            try
            {
                // A culture-sensitive search ignores the soft hyphen and would match the first element.
                string page = "<title>wrong</title><ti\u00ADtle>right</ti\u00ADtle>";
                Assert.AreEqual("right", AsoTitleParse.Extract(page, "<ti\u00ADtle>", "</ti\u00ADtle>", 0));
                Assert.AreEqual("", AsoTitleParse.Extract("<title>x</title>", "<ti\u00ADtle>", "</title>", 0));
                Assert.AreEqual("", AsoTitleParse.Extract("<title>x</title>", "<title>", "</ti\u00ADtle>", 0));
            }
            finally
            {
                System.Globalization.CultureInfo.CurrentCulture = before;
            }
        }

        [Test]
        public void FixtureHasTheMeasuredShape()
        {
            string page = AsoTitlePageFixture.Build();
            Assert.AreEqual(1418027, page.Length);
            Assert.AreEqual(page.Length, Encoding.UTF8.GetByteCount(page));
            Assert.AreEqual(827418, page.IndexOf("<title>", System.StringComparison.Ordinal));
            Assert.AreEqual(page.IndexOf("<title>", System.StringComparison.Ordinal), page.LastIndexOf("<title>", System.StringComparison.Ordinal));
            Assert.AreEqual(AsoTitlePageFixture.Build(), page);
        }

        [Test]
        public void TitleOfTheMeasuredWatchPage()
        {
            string page = AsoTitlePageFixture.Build();
            Assert.AreEqual(AsoTitlePageFixture.Title, AsoTitleParse.Extract(page, "<title>", "</title>", 4000000));
            Assert.AreEqual(AsoTitlePageFixture.TitleWithoutSite, AsoTitleParse.Extract(page, "<title>", " - YouTube</title>", 4000000));
            Assert.AreEqual(AsoTitlePageFixture.Title, AsoTitleParse.Extract(page, "<title>", "</title>", AsoTitlePageFixture.Length));
            Assert.AreEqual("", AsoTitleParse.Extract(page, "<title>", "</title>", AsoTitlePageFixture.Length - 1));
            Assert.AreEqual("", AsoTitleParse.Extract(page, "<title>", "</title>", 1000000));
            Assert.AreEqual("", AsoTitleParse.Extract(page, "<title lang=", "</title>", 4000000));
        }
    }
}
