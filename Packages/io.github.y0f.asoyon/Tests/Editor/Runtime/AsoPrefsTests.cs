using NUnit.Framework;
using UnityEngine;

namespace Asoyon.Tests
{
    // Outside play mode PlayerData has no backend and throws when called, so these tests also prove that nothing reaches it
    // before the restore. AsoRuntimePlayTests covers the restored path in the compiled program.
    public class AsoPrefsTests
    {
        private GameObject host;
        private AsoPrefs prefs;

        [SetUp]
        public void SetUp()
        {
            host = new GameObject("AsoPrefsTests");
            prefs = host.AddComponent<AsoPrefs>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(host);
        }

        [Test]
        public void BeforeTheRestoreDefaultsApply()
        {
            Assert.IsFalse(prefs.Restored);
            Assert.AreEqual(0.5f, prefs._GetFloat(AsoPrefs.KEY_VOLUME, 0.5f));
            Assert.IsTrue(prefs._GetBool(AsoPrefs.KEY_SPATIAL, true));
            Assert.AreEqual(1080, prefs._GetInt(AsoPrefs.KEY_RESOLUTION, 1080));
            Assert.AreEqual("", prefs._GetString(AsoPrefs.KEY_LANG, ""));
        }

        [Test]
        public void BeforeTheRestoreAChangeIsHeldAndNotWritten()
        {
            prefs._SetFloat(AsoPrefs.KEY_VOLUME, 0.25f);
            prefs._SetBool(AsoPrefs.KEY_MUTE, true);
            prefs._SetInt(AsoPrefs.KEY_RESOLUTION, 720);
            prefs._SetString(AsoPrefs.KEY_SUB_LANG, "ja");
            prefs._SetString(AsoPrefs.KEY_LANG, null);
            prefs._T_Write();

            Assert.IsFalse(prefs.Restored);
            Assert.AreEqual(0.25f, prefs._GetFloat(AsoPrefs.KEY_VOLUME, 0.5f));
            Assert.IsTrue(prefs._GetBool(AsoPrefs.KEY_MUTE, false));
            Assert.AreEqual(720, prefs._GetInt(AsoPrefs.KEY_RESOLUTION, 1080));
            Assert.AreEqual("ja", prefs._GetString(AsoPrefs.KEY_SUB_LANG, ""));
            Assert.AreEqual("", prefs._GetString(AsoPrefs.KEY_LANG, "x"));
        }

        [Test]
        public void AValueIsReadOnlyAsTheTypeItWasSetAs()
        {
            prefs._SetInt("k", 3);
            Assert.AreEqual(1.5f, prefs._GetFloat("k", 1.5f));
            Assert.AreEqual("x", prefs._GetString("k", "x"));
            Assert.IsTrue(prefs._GetBool("k", true));
            prefs._SetFloat("k", 2f);
            Assert.AreEqual(2f, prefs._GetFloat("k", 1.5f));
            Assert.AreEqual(7, prefs._GetInt("k", 7));
        }

        [Test]
        public void ANumberThatIsNotFiniteIsNotStored()
        {
            prefs._SetFloat(AsoPrefs.KEY_VOLUME, 0.25f);
            prefs._SetFloat(AsoPrefs.KEY_VOLUME, float.NaN);
            prefs._SetFloat(AsoPrefs.KEY_VOLUME, float.PositiveInfinity);
            prefs._SetFloat(AsoPrefs.KEY_OFFSET, float.NegativeInfinity);
            Assert.AreEqual(0.25f, prefs._GetFloat(AsoPrefs.KEY_VOLUME, 0.5f));
            Assert.AreEqual(0f, prefs._GetFloat(AsoPrefs.KEY_OFFSET, 0f));
        }
    }
}
