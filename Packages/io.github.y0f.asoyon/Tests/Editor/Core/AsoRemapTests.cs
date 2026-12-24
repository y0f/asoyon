using Asoyon.Core;
using NUnit.Framework;

namespace Asoyon.Tests
{
    public class AsoRemapTests
    {
        const int PC = AsoK.PLATFORM_PC;
        const int Android = AsoK.PLATFORM_ANDROID;
        const int IOS = AsoK.PLATFORM_IOS;
        const int Unity = AsoK.BACKEND_UNITY;
        const int AVPro = AsoK.BACKEND_AVPRO;

        const int OnPC = 1 << PC;
        const int OnAndroid = 1 << Android;
        const int OnIOS = 1 << IOS;
        const int OnMobile = OnAndroid | OnIOS;
        const int ForUnity = Unity << AsoRemap.VR_BACKEND_SHIFT;
        const int ForAVPro = AVPro << AsoRemap.VR_BACKEND_SHIFT;
        const int R144 = 1 << AsoRemap.VR_RES_SHIFT;
        const int R720 = 5 << AsoRemap.VR_RES_SHIFT;
        const int R1080 = 6 << AsoRemap.VR_RES_SHIFT;
        const int R2160 = 8 << AsoRemap.VR_RES_SHIFT;
        const int R4320 = 9 << AsoRemap.VR_RES_SHIFT;
        const int Low = AsoRemap.VR_LOW_LATENCY;

        [TestCase(AsoK.URL_AUTO, PC, false, 0)]
        [TestCase(AsoK.URL_AUTO, PC, true, 0)]
        [TestCase(AsoK.URL_AUTO, Android, false, 0)]
        [TestCase(AsoK.URL_AUTO, Android, true, 1)]
        [TestCase(AsoK.URL_AUTO, IOS, false, 0)]
        [TestCase(AsoK.URL_AUTO, IOS, true, 1)]
        [TestCase(AsoK.URL_MAIN, PC, false, 0)]
        [TestCase(AsoK.URL_MAIN, PC, true, 0)]
        [TestCase(AsoK.URL_MAIN, Android, false, 0)]
        [TestCase(AsoK.URL_MAIN, Android, true, 0)]
        [TestCase(AsoK.URL_MAIN, IOS, true, 0)]
        [TestCase(AsoK.URL_ALT, PC, false, 0)]
        [TestCase(AsoK.URL_ALT, PC, true, 1)]
        [TestCase(AsoK.URL_ALT, Android, false, 0)]
        [TestCase(AsoK.URL_ALT, Android, true, 1)]
        [TestCase(AsoK.URL_ALT, IOS, false, 0)]
        [TestCase(AsoK.URL_ALT, IOS, true, 1)]
        [TestCase(3, PC, true, 0)]
        [TestCase(-1, Android, true, 1)]
        [TestCase(AsoK.URL_AUTO, 3, true, 0)]
        [TestCase(AsoK.URL_AUTO, -1, true, 0)]
        public void PickUrl(int urlChoice, int platform, bool hasAlt, int expected)
        {
            Assert.AreEqual(expected, AsoRemap.PickUrl(urlChoice, platform, hasAlt));
        }

        [Test]
        public void MobileWithoutAnAlternatePlaysTheMainUrl()
        {
            int[] choices = { AsoK.URL_AUTO, AsoK.URL_MAIN, AsoK.URL_ALT };
            foreach (int choice in choices)
            {
                Assert.AreEqual(0, AsoRemap.PickUrl(choice, Android, false));
                Assert.AreEqual(0, AsoRemap.PickUrl(choice, IOS, false));
            }
        }

        [Test]
        public void RuleLayoutIsPlatformBackendResolutionLowLatency()
        {
            Assert.AreEqual(0x7, AsoRemap.VR_PLATFORM_MASK);
            Assert.AreEqual(0x18, AsoRemap.VR_BACKEND_MASK);
            Assert.AreEqual(0x1E0, AsoRemap.VR_RES_MASK);
            Assert.AreEqual(0x200, AsoRemap.VR_LOW_LATENCY);
            Assert.AreEqual(AsoRemap.VR_BACKEND_MASK, 3 << AsoRemap.VR_BACKEND_SHIFT);
            Assert.AreEqual(AsoRemap.VR_RES_MASK, 15 << AsoRemap.VR_RES_SHIFT);
            Assert.AreEqual(0x3FF, AsoRemap.VR_PLATFORM_MASK | AsoRemap.VR_BACKEND_MASK | AsoRemap.VR_RES_MASK | AsoRemap.VR_LOW_LATENCY);
        }

        static int Pick(int[] rules, int platform, int backend, int maxResolution, bool lowLatency)
        {
            return AsoRemap.PickVariant(rules, 0, rules.Length, platform, backend, maxResolution, lowLatency);
        }

        [Test]
        public void NoVariantsGivesMinusOne()
        {
            Assert.AreEqual(-1, AsoRemap.PickVariant(null, 0, 0, PC, AVPro, 1080, false));
            Assert.AreEqual(-1, AsoRemap.PickVariant(new int[0], 0, 0, PC, AVPro, 1080, false));
            Assert.AreEqual(-1, AsoRemap.PickVariant(new int[] { 0, 0 }, 1, 1, PC, AVPro, 1080, false));
            Assert.AreEqual(-1, AsoRemap.PickVariant(new int[] { 0, 0 }, 2, 1, PC, AVPro, 1080, false));
        }

        [Test]
        public void OnlyTheRangeOfTheTrackIsSearched()
        {
            int[] rules = { OnPC, OnAndroid, OnPC, OnAndroid, OnPC };
            Assert.AreEqual(0, AsoRemap.PickVariant(rules, 0, 5, PC, AVPro, 1080, false));
            Assert.AreEqual(2, AsoRemap.PickVariant(rules, 1, 4, PC, AVPro, 1080, false));
            Assert.AreEqual(1, AsoRemap.PickVariant(rules, 1, 4, Android, AVPro, 1080, false));
            Assert.AreEqual(-1, AsoRemap.PickVariant(rules, 1, 2, PC, AVPro, 1080, false));
            Assert.AreEqual(4, AsoRemap.PickVariant(rules, 3, 99, PC, AVPro, 1080, false));
            Assert.AreEqual(0, AsoRemap.PickVariant(rules, -5, 1, PC, AVPro, 1080, false));
        }

        [TestCase(PC, 0)]
        [TestCase(Android, 1)]
        [TestCase(IOS, 2)]
        [TestCase(3, -1)]
        [TestCase(-1, -1)]
        [TestCase(40, -1)]
        public void PlatformMask(int platform, int expected)
        {
            Assert.AreEqual(expected, Pick(new int[] { OnPC, OnAndroid, OnIOS }, platform, AVPro, 1080, false));
        }

        [Test]
        public void PlatformMaskWithSeveralBits()
        {
            int[] rules = { OnMobile };
            Assert.AreEqual(-1, Pick(rules, PC, AVPro, 1080, false));
            Assert.AreEqual(0, Pick(rules, Android, AVPro, 1080, false));
            Assert.AreEqual(0, Pick(rules, IOS, AVPro, 1080, false));
        }

        [Test]
        public void BackendCondition()
        {
            int[] rules = { ForUnity, ForAVPro };
            Assert.AreEqual(0, Pick(rules, PC, Unity, 1080, false));
            Assert.AreEqual(1, Pick(rules, PC, AVPro, 1080, false));
            Assert.AreEqual(-1, Pick(rules, PC, AsoK.BACKEND_SIM, 1080, false));
            Assert.AreEqual(-1, Pick(rules, PC, AsoK.BACKEND_AUTO, 1080, false));
        }

        [TestCase(4320, 4)]
        [TestCase(2160, 3)]
        [TestCase(2159, 2)]
        [TestCase(1440, 2)]
        [TestCase(1080, 2)]
        [TestCase(1079, 1)]
        [TestCase(720, 1)]
        [TestCase(719, 0)]
        [TestCase(144, 0)]
        [TestCase(143, -1)]
        [TestCase(1, -1)]
        public void HighestResolutionThatFits(int maxResolution, int expected)
        {
            Assert.AreEqual(expected, Pick(new int[] { R144, R720, R1080, R2160, R4320 }, PC, AVPro, maxResolution, false));
            Assert.AreEqual(expected < 0 ? -1 : 4 - expected, Pick(new int[] { R4320, R2160, R1080, R720, R144 }, PC, AVPro, maxResolution, false));
        }

        [Test]
        public void ResolutionEdges()
        {
            Assert.AreEqual(1, Pick(new int[] { R720, R4320 }, PC, AVPro, 0, false), "no limit set");
            Assert.AreEqual(-1, Pick(new int[] { 10 << AsoRemap.VR_RES_SHIFT, 15 << AsoRemap.VR_RES_SHIFT }, PC, AVPro, 4320, false), "undefined tiers");
            Assert.AreEqual(1, Pick(new int[] { R1080, R1080 | 0x400 }, PC, AVPro, 720, false) < 0 ? 1 : 0, "bits above the layout do not make a match");
        }

        [Test]
        public void LowLatencyVariantNeedsTheViewerSetting()
        {
            int[] rules = { 0, Low };
            Assert.AreEqual(0, Pick(rules, PC, AVPro, 1080, false));
            Assert.AreEqual(1, Pick(rules, PC, AVPro, 1080, true));
            Assert.AreEqual(-1, Pick(new int[] { Low }, PC, AVPro, 1080, false));
        }

        [Test]
        public void MostSpecificVariantWins()
        {
            int[] rules = { 0, OnAndroid, OnAndroid | ForAVPro, OnAndroid | ForAVPro | R720, OnAndroid | ForAVPro | R720 | Low };
            Assert.AreEqual(0, Pick(rules, PC, AVPro, 1080, true));
            Assert.AreEqual(4, Pick(rules, Android, AVPro, 1080, true));
            Assert.AreEqual(3, Pick(rules, Android, AVPro, 1080, false));
            Assert.AreEqual(2, Pick(rules, Android, AVPro, 480, true));
            Assert.AreEqual(1, Pick(rules, Android, Unity, 1080, true));
        }

        [Test]
        public void TiesGoToTheHigherResolutionThenToTheFirst()
        {
            Assert.AreEqual(1, Pick(new int[] { OnPC, R1080 }, PC, AVPro, 1080, false), "one condition each: resolution decides");
            Assert.AreEqual(0, Pick(new int[] { OnPC, ForAVPro, Low }, PC, AVPro, 1080, true), "one condition each, no resolution: first");
            Assert.AreEqual(0, Pick(new int[] { R1080, R1080 }, PC, AVPro, 1080, false));
            Assert.AreEqual(0, Pick(new int[] { OnPC | ForAVPro, R4320 }, PC, AVPro, 4320, false), "two conditions beat one high resolution");
            Assert.AreEqual(0, Pick(new int[] { 0, 0 }, PC, AVPro, 1080, false));
        }
    }
}
