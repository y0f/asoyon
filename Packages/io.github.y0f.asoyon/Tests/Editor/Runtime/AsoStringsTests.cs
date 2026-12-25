using System;
using NUnit.Framework;
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace Asoyon.Tests
{
    public class AsoStringsTests
    {
        private const int HELLO = 0;
        private const int BY = 1;
        private const int GONE = 2;
        private const int ENGLISH_ONLY = 3;

        private Func<string> previousHook;
        private string system;
        private GameObject host;
        private AsoStrings strings;
        private AsoSubscriberSpy spy;

        [SetUp]
        public void SetUp()
        {
            previousHook = VRCPlayerApi._GetCurrentLanguage;
            system = "en";
            VRCPlayerApi._GetCurrentLanguage = () => system;
            host = new GameObject("AsoStringsTests");
            spy = host.AddComponent<AsoSubscriberSpy>();
            strings = Make(new[] { "en", "ja", "de", "pt-BR", "zh-CN", "zh-HK" }, new[] { false, false, true, false, false, false });
            spy.strings = strings;
        }

        [TearDown]
        public void TearDown()
        {
            VRCPlayerApi._GetCurrentLanguage = previousHook;
            UnityEngine.Object.DestroyImmediate(host);
        }

        private AsoStrings Make(string[] codes, bool[] draft)
        {
            AsoStrings made = host.AddComponent<AsoStrings>();
            made.codes = codes;
            made.draft = draft;
            made.names = new string[codes.Length];
            made.table = new string[codes.Length][];
            for (int i = 0; i < codes.Length; i++)
            {
                made.names[i] = "Name of " + codes[i];
                made.table[i] = new[] { "hello " + codes[i], "by {0} " + codes[i], null, codes[i] == "en" ? "only English" : null };
            }
            made.subscribers = new UdonSharpBehaviour[] { null, spy };
            return made;
        }

        [TestCase("en", "en")]
        [TestCase("ja", "ja")]
        [TestCase("JA", "ja")]
        [TestCase("ja-JP", "ja")]
        [TestCase("pt-BR", "pt-BR")]
        [TestCase("pt", "pt-BR")]
        [TestCase("pt-PT", "pt-BR")]
        [TestCase("zh-HK", "zh-HK")]
        [TestCase("zh", "zh-CN")]
        [TestCase("zh-TW", "zh-CN")]
        [TestCase("de", "en")]
        [TestCase("de-AT", "en")]
        [TestCase("ko", "en")]
        [TestCase("j", "en")]
        [TestCase("", "en")]
        [TestCase(null, "en")]
        public void TheAutomaticChoice(string systemLanguage, string expected)
        {
            system = systemLanguage;
            Assert.AreEqual(expected, strings.Language);
            Assert.IsFalse(strings.LanguageIsManual);
        }

        [Test]
        public void TheBaseLanguageBeatsARegionalVariant()
        {
            AsoStrings made = Make(new[] { "en", "pt-BR", "pt" }, new[] { false, false, false });
            system = "pt-PT";
            Assert.AreEqual("pt", made.Language);
        }

        [Test]
        public void EnglishIsTheFallbackWhereverItSits()
        {
            AsoStrings made = Make(new[] { "ja", "en" }, new[] { false, false });
            system = "ko";
            Assert.AreEqual("en", made.Language);
            Assert.AreEqual(1, made.LanguageIndex);
        }

        [Test]
        public void TextComesFromTheLanguageThenEnglishThenEmpty()
        {
            system = "ja";
            Assert.AreEqual("hello ja", strings._Get(HELLO));
            Assert.AreEqual("only English", strings._Get(ENGLISH_ONLY));
            Assert.AreEqual("", strings._Get(GONE));
            Assert.AreEqual("", strings._Get(-1));
            Assert.AreEqual("", strings._Get(4));
            Assert.AreEqual("", strings._Get(int.MaxValue));
        }

        [Test]
        public void Format1ReplacesThePlaceholder()
        {
            Assert.AreEqual("by Mio en", strings._Format1(BY, "Mio"));
            Assert.AreEqual("by  en", strings._Format1(BY, null));
            Assert.AreEqual("by {1}{ en", strings._Format1(BY, "{1}{"));
            Assert.AreEqual("hello en", strings._Format1(HELLO, "unused"));
            Assert.AreEqual("", strings._Format1(GONE, "x"));
        }

        [Test]
        public void AnUnbakedBehaviourAnswersWithoutThrowing()
        {
            AsoStrings empty = host.AddComponent<AsoStrings>();
            Assert.AreEqual(0, empty.LanguageCount);
            Assert.AreEqual("", empty.Language);
            Assert.AreEqual("", empty.LanguageCode(0));
            Assert.AreEqual("", empty.LanguageName(0));
            Assert.IsFalse(empty.LanguageIsDraft(0));
            Assert.AreEqual("", empty._Get(0));
            Assert.AreEqual("", empty._Format1(0, "x"));
            Assert.IsFalse(empty._SetLanguage("en"));
            Assert.IsTrue(empty._SetLanguage(""));
            empty.OnLanguageChanged("ja");
            empty._OnAsoPrefsRestored();

            AsoStrings ragged = host.AddComponent<AsoStrings>();
            ragged.codes = new[] { "en", null, "ja" };
            ragged.table = new[] { new[] { "hello" } };
            system = "ja";
            Assert.AreEqual("ja", ragged.Language);
            Assert.AreEqual("hello", ragged._Get(0));
            Assert.AreEqual("ja", ragged.LanguageName(2));
            Assert.AreEqual("", ragged.LanguageCode(1));
        }

        [Test]
        public void TheLanguageListIsReadByIndex()
        {
            Assert.AreEqual(6, strings.LanguageCount);
            Assert.AreEqual("de", strings.LanguageCode(2));
            Assert.AreEqual("Name of de", strings.LanguageName(2));
            Assert.IsTrue(strings.LanguageIsDraft(2));
            Assert.IsFalse(strings.LanguageIsDraft(1));
            foreach (int index in new[] { -1, 6, int.MaxValue })
            {
                Assert.AreEqual("", strings.LanguageCode(index));
                Assert.AreEqual("", strings.LanguageName(index));
                Assert.IsFalse(strings.LanguageIsDraft(index));
            }
        }

        [Test]
        public void TheSystemLanguageIsFollowedUntilTheViewerPicks()
        {
            Assert.AreEqual("en", strings.Language);
            strings.OnLanguageChanged("ja");
            Assert.AreEqual("ja", strings.Language);
            Assert.AreEqual(1, spy.languageChanges);
            Assert.AreEqual("ja", spy.languageAtChange, "the new language is in force inside the event");
            Assert.AreEqual("hello ja", spy.textAtChange);
            strings.OnLanguageChanged("ja");
            Assert.AreEqual(1, spy.languageChanges, "no event without a change");

            Assert.IsTrue(strings._SetLanguage("de"), "a draft can be picked by hand");
            Assert.AreEqual("de", strings.Language);
            Assert.IsTrue(strings.LanguageIsManual);
            Assert.AreEqual("hello de", strings._Get(HELLO));
            Assert.AreEqual(2, spy.languageChanges);

            strings.OnLanguageChanged("pt-BR");
            Assert.AreEqual("de", strings.Language);
            Assert.AreEqual(2, spy.languageChanges);

            Assert.IsFalse(strings._SetLanguage("xx"));
            Assert.IsFalse(strings._SetLanguage("DE"), "a pick names a baked code exactly");
            Assert.AreEqual("de", strings.Language);

            system = "pt-BR";
            Assert.IsTrue(strings._SetLanguage(""));
            Assert.IsFalse(strings.LanguageIsManual);
            Assert.AreEqual("pt-BR", strings.Language);
            Assert.AreEqual(3, spy.languageChanges);
            strings.OnLanguageChanged("ja");
            Assert.AreEqual("ja", strings.Language);
        }

        [Test]
        public void TheFirstReadRaisesNoEvent()
        {
            system = "ja";
            Assert.AreEqual("hello ja", strings._Get(HELLO));
            Assert.AreEqual(0, spy.languageChanges);
        }

        [Test]
        public void APickMadeBeforeTheRestoreIsKept()
        {
            AsoPrefs prefs = host.AddComponent<AsoPrefs>();
            strings.prefs = prefs;
            Assert.IsTrue(strings._SetLanguage("ja"));
            Assert.AreEqual("ja", prefs._GetString(AsoPrefs.KEY_LANG, ""));
            strings._OnAsoPrefsRestored();
            Assert.AreEqual("ja", strings.Language, "an event that arrives while the prefs are not restored changes nothing");
            Assert.IsTrue(strings.LanguageIsManual);
        }

        [TestCase("de", 2)]
        [TestCase("de-AT", 2)]
        [TestCase("en", -1)]
        [TestCase("en-GB", -1)]
        [TestCase("ja", -1)]
        [TestCase("ko", -1)]
        [TestCase(null, -1)]
        public void ADraftInTheSystemLanguageIsOffered(string systemLanguage, int expected)
        {
            system = systemLanguage;
            Assert.AreEqual(expected, strings.OfferedLanguage);
        }

        [TestCase("en", false)]
        [TestCase("ja-JP", false)]
        [TestCase("de", true)]
        [TestCase("ko", true)]
        public void EnglishForAnotherLanguageIsAFallback(string systemLanguage, bool expected)
        {
            system = systemLanguage;
            Assert.AreEqual(expected, strings.LanguageIsFallback);
            strings._SetLanguage("en");
            Assert.IsFalse(strings.LanguageIsFallback, "chosen by hand");
        }

        [TestCase("de")]
        [TestCase("en")]
        [TestCase("")]
        public void TheOfferEndsWithAnyChoice(string choice)
        {
            strings.OnLanguageChanged("de");
            Assert.AreEqual(2, strings.OfferedLanguage);
            Assert.AreEqual(1, spy.languageChanges, "the panels have to show the offer");
            system = "de";
            Assert.IsTrue(strings._SetLanguage(choice));
            Assert.AreEqual(-1, strings.OfferedLanguage);
            Assert.AreEqual(2, spy.languageChanges, "and to remove it");
        }

        [Test]
        public void TheOfferWaitsForTheStoredChoice()
        {
            system = "de";
            strings.prefs = host.AddComponent<AsoPrefs>();
            Assert.AreEqual(-1, strings.OfferedLanguage);
        }
    }
}
