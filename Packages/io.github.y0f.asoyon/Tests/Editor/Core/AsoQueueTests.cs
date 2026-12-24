using System.Text;
using Asoyon.Core;
using NUnit.Framework;
using VRC.SDKBase;

namespace Asoyon.Tests
{
    internal static class QueueBag
    {
        public const int Me = 7;

        public static object[] New()
        {
            object[] bag = new object[AsoK.BAG_COUNT];
            bag[AsoK.BAG_I] = new int[512];
            bag[AsoK.BAG_D] = new double[160];
            bag[AsoK.BAG_S] = new[] { "", "", "", "" };
            bag[AsoK.BAG_U] = new[] { VRCUrl.Empty, VRCUrl.Empty };
            bag[AsoK.BAG_SUB_URL] = new VRCUrl[0];
            bag[AsoK.BAG_SUB_LANG] = new string[0];
            bag[AsoK.BAG_SUB_BY] = new int[0];
            bag[AsoK.BAG_GRANTS] = new int[0];
            foreach (int store in new[] { AsoK.BAG_Q_ID, AsoK.BAG_H_ID })
            {
                bag[store + AsoK.E_ID] = new int[0];
                bag[store + AsoK.E_MAIN] = new VRCUrl[0];
                bag[store + AsoK.E_ALT] = new VRCUrl[0];
                bag[store + AsoK.E_TITLE] = new string[0];
                bag[store + AsoK.E_BY] = new int[0];
                bag[store + AsoK.E_FLAGS] = new byte[0];
                bag[store + AsoK.E_SUB] = new VRCUrl[0];
                bag[store + AsoK.E_SUBLANG] = new string[0];
            }
            bag[AsoK.BAG_RX_I] = new int[32];
            bag[AsoK.BAG_RX_D] = new double[8];
            bag[AsoK.BAG_RX_S] = new string[1];
            bag[AsoK.BAG_RX_U] = new VRCUrl[2];
            bag[AsoK.BAG_RX_ARR] = new object[20];
            int[] cfgI = new int[AsoK.CI_COUNT];
            cfgI[AsoK.CI_QUEUE_CAP] = 24;
            cfgI[AsoK.CI_HISTORY_CAP] = 8;
            cfgI[AsoK.CI_QUEUE_BYTES] = 6000;
            cfgI[AsoK.CI_HISTORY_BYTES] = 2000;
            bag[AsoK.BAG_CFG_I] = cfgI;
            bag[AsoK.BAG_CFG_D] = new double[AsoK.CD_COUNT];
            bag[AsoK.BAG_CFG_NAMES] = new string[0];
            bag[AsoK.BAG_CFG_DOMAINS] = new string[0];
            bag[AsoK.BAG_CFG_TIERS] = new int[2 * AsoK.ACT_COUNT];
            bag[AsoK.BAG_CFG_URL] = new[] { VRCUrl.Empty, VRCUrl.Empty };
            bag[AsoK.BAG_CFG_HOSTS] = new string[0];
            bag[AsoK.BAG_CONTENT] = new object[0];
            bag[AsoK.BAG_ROSTER_I] = new int[AsoK.ROSTER_CAP * 32];
            bag[AsoK.BAG_ROSTER_D] = new double[AsoK.ROSTER_CAP * 4];
            bag[AsoK.BAG_PEND_I] = new int[AsoK.PENDING_CAP * 16];
            bag[AsoK.BAG_PEND_D] = new double[AsoK.PENDING_CAP * 8];
            bag[AsoK.BAG_PEND_O] = new object[AsoK.PENDING_CAP * 6];
            bag[AsoK.BAG_STAGE_I] = new int[AsoK.STAGE_CAP * 12];
            bag[AsoK.BAG_STAGE_D] = new double[AsoK.STAGE_CAP * 4];
            bag[AsoK.BAG_STAGE_O] = new object[AsoK.STAGE_CAP * 6];
            bag[AsoK.BAG_INBOX_I] = new int[AsoK.INBOX_CAP * 9];
            bag[AsoK.BAG_INBOX_D] = new double[AsoK.INBOX_CAP * 4];
            bag[AsoK.BAG_INBOX_O] = new object[AsoK.INBOX_CAP * 6];
            bag[AsoK.BAG_DEAD_I] = new int[8];
            bag[AsoK.BAG_DEAD_D] = new double[8];
            bag[AsoK.BAG_CMD_I] = new int[AsoK.CMD_CAP * 4];
            bag[AsoK.BAG_CMD_D] = new double[AsoK.CMD_CAP];
            bag[AsoK.BAG_CMD_O] = new object[AsoK.CMD_CAP];
            I(bag)[AsoK.I_LOCAL_ID] = Me;
            I(bag)[AsoK.I_HIST_CURSOR] = -1;
            I(bag)[AsoK.I_LIST_INDEX] = -1;
            I(bag)[AsoK.I_TRACK_INDEX] = -1;
            return bag;
        }

        public static int[] I(object[] bag) { return (int[])bag[AsoK.BAG_I]; }
        public static int[] Cfg(object[] bag) { return (int[])bag[AsoK.BAG_CFG_I]; }
        public static int[] Ids(object[] bag) { return (int[])bag[AsoK.BAG_Q_ID]; }
        public static int[] HistoryIds(object[] bag) { return (int[])bag[AsoK.BAG_H_ID]; }
        public static VRCUrl Url(int id) { return new VRCUrl("https://example.com/v/" + id); }

        public static int Add(object[] bag, int id)
        {
            return AsoQueue.Enqueue(bag, id, Url(id), VRCUrl.Empty, "title " + id, Me, 0, VRCUrl.Empty, "");
        }

        public static object[] With(params int[] ids)
        {
            object[] bag = New();
            foreach (int id in ids) Assert.AreEqual(AsoK.RES_OK, Add(bag, id));
            return bag;
        }

        public static void Play(object[] bag, int mediaId, int entryId, int phase)
        {
            int[] bagI = I(bag);
            bagI[AsoK.I_MEDIA_ID] = mediaId;
            bagI[AsoK.I_ENTRY_ID] = entryId;
            bagI[AsoK.I_PHASE] = phase;
            bagI[AsoK.I_ADDED_BY] = Me;
            ((VRCUrl[])bag[AsoK.BAG_U])[AsoK.U_MAIN] = Url(entryId);
            ((string[])bag[AsoK.BAG_S])[AsoK.S_TITLE] = "title " + entryId;
        }

        public static void Mark(object[] bag, int id)
        {
            I(bag)[AsoK.I_QPLAYING_ID] = id;
        }

        public static void AssertAligned(object[] bag, int store)
        {
            int[] ids = (int[])bag[store + AsoK.E_ID];
            Assert.AreEqual(ids.Length, ((VRCUrl[])bag[store + AsoK.E_MAIN]).Length);
            Assert.AreEqual(ids.Length, ((VRCUrl[])bag[store + AsoK.E_ALT]).Length);
            Assert.AreEqual(ids.Length, ((string[])bag[store + AsoK.E_TITLE]).Length);
            Assert.AreEqual(ids.Length, ((int[])bag[store + AsoK.E_BY]).Length);
            Assert.AreEqual(ids.Length, ((byte[])bag[store + AsoK.E_FLAGS]).Length);
            Assert.AreEqual(ids.Length, ((VRCUrl[])bag[store + AsoK.E_SUB]).Length);
            Assert.AreEqual(ids.Length, ((string[])bag[store + AsoK.E_SUBLANG]).Length);
            for (int i = 0; i < ids.Length; i++)
            {
                Assert.IsNotNull(((VRCUrl[])bag[store + AsoK.E_MAIN])[i]);
                Assert.IsNotNull(((VRCUrl[])bag[store + AsoK.E_ALT])[i]);
                Assert.IsNotNull(((string[])bag[store + AsoK.E_TITLE])[i]);
                Assert.IsNotNull(((VRCUrl[])bag[store + AsoK.E_SUB])[i]);
                Assert.IsNotNull(((string[])bag[store + AsoK.E_SUBLANG])[i]);
                if (ids[i] != 0 && store == AsoK.BAG_Q_ID) Assert.AreEqual(Url(ids[i]), ((VRCUrl[])bag[store + AsoK.E_MAIN])[i], "entry " + ids[i] + " lost its URL");
            }
        }
    }

    public class AsoQueueTests
    {
        private static readonly VRCUrl None = VRCUrl.Empty;

        [Test]
        public void EnqueueAppendsEveryField()
        {
            object[] bag = QueueBag.With(11);
            VRCUrl main = new VRCUrl("https://a.example/1");
            VRCUrl alt = new VRCUrl("https://a.example/1m");
            VRCUrl sub = new VRCUrl("https://a.example/1.srt");
            int flags = AsoK.EF_LIVE | (AsoK.BACKEND_AVPRO << AsoK.EF_BACKEND_SHIFT);
            Assert.AreEqual(AsoK.RES_OK, AsoQueue.Enqueue(bag, 12, main, alt, "A title", 31, flags, sub, "ja"));

            CollectionAssert.AreEqual(new[] { 11, 12 }, QueueBag.Ids(bag));
            Assert.AreSame(main, ((VRCUrl[])bag[AsoK.BAG_Q_MAIN])[1]);
            Assert.AreSame(alt, ((VRCUrl[])bag[AsoK.BAG_Q_ALT])[1]);
            Assert.AreEqual("A title", ((string[])bag[AsoK.BAG_Q_TITLE])[1]);
            Assert.AreEqual(31, ((int[])bag[AsoK.BAG_Q_BY])[1]);
            Assert.AreEqual(flags, ((byte[])bag[AsoK.BAG_Q_FLAGS])[1]);
            Assert.AreSame(sub, ((VRCUrl[])bag[AsoK.BAG_Q_SUB])[1]);
            Assert.AreEqual("ja", ((string[])bag[AsoK.BAG_Q_SUBLANG])[1]);
            Assert.AreEqual("title 11", ((string[])bag[AsoK.BAG_Q_TITLE])[0]);
        }

        [Test]
        public void EnqueueStoresNoNullInASyncedArray()
        {
            object[] bag = QueueBag.New();
            Assert.AreEqual(AsoK.RES_OK, AsoQueue.Enqueue(bag, 5, QueueBag.Url(5), null, null, 1, 0, null, null));
            Assert.AreSame(VRCUrl.Empty, ((VRCUrl[])bag[AsoK.BAG_Q_ALT])[0]);
            Assert.AreSame(VRCUrl.Empty, ((VRCUrl[])bag[AsoK.BAG_Q_SUB])[0]);
            Assert.AreEqual("", ((string[])bag[AsoK.BAG_Q_TITLE])[0]);
            Assert.AreEqual("", ((string[])bag[AsoK.BAG_Q_SUBLANG])[0]);
        }

        [TestCase(0xFF, 31)]
        [TestCase(AsoK.EF_FAILED, 0)]
        [TestCase(0x60, 0)]
        [TestCase(0x7FFFFF00 | AsoK.EF_PLAYLIST, AsoK.EF_PLAYLIST)]
        [TestCase(-1, 31)]
        [TestCase(AsoK.EF_BAKED_SUBS | AsoK.EF_LIVE, AsoK.EF_BAKED_SUBS | AsoK.EF_LIVE)]
        public void EnqueueKeepsOnlyTheEntryFlagBits(int flags, int stored)
        {
            object[] bag = QueueBag.New();
            Assert.AreEqual(AsoK.RES_OK, AsoQueue.Enqueue(bag, 5, QueueBag.Url(5), None, "", 1, flags, None, ""));
            Assert.AreEqual(stored, ((byte[])bag[AsoK.BAG_Q_FLAGS])[0]);
        }

        [Test]
        public void EnqueueClipsTitleAndLanguage()
        {
            object[] bag = QueueBag.New();
            Assert.AreEqual(AsoK.RES_OK, AsoQueue.Enqueue(bag, 5, QueueBag.Url(5), None, new string('t', 200), 1, 0, None, new string('l', 40)));
            Assert.AreEqual(new string('t', AsoK.TITLE_MAX), ((string[])bag[AsoK.BAG_Q_TITLE])[0]);
            Assert.AreEqual(new string('l', AsoK.LANG_MAX), ((string[])bag[AsoK.BAG_Q_SUBLANG])[0]);
        }

        [Test]
        public void EnqueueRefusesAnEntryWithoutIdOrUrl()
        {
            object[] bag = QueueBag.New();
            Assert.AreEqual(AsoK.RES_INVALID, AsoQueue.Enqueue(bag, 0, QueueBag.Url(1), None, "", 1, 0, None, ""));
            Assert.AreEqual(AsoK.RES_INVALID, AsoQueue.Enqueue(bag, 5, null, None, "", 1, 0, None, ""));
            Assert.AreEqual(AsoK.RES_INVALID, AsoQueue.Enqueue(bag, 5, VRCUrl.Empty, None, "", 1, 0, None, ""));
            Assert.AreEqual(AsoK.RES_INVALID, AsoQueue.Enqueue(bag, 5, new VRCUrl(null), None, "", 1, 0, None, ""));
            Assert.AreEqual(0, QueueBag.Ids(bag).Length);
        }

        [Test]
        public void EnqueueRefusesAnIdThatIsQueued()
        {
            object[] bag = QueueBag.With(1, 2);
            Assert.AreEqual(AsoK.RES_DUPLICATE, QueueBag.Add(bag, 2));
            CollectionAssert.AreEqual(new[] { 1, 2 }, QueueBag.Ids(bag));
        }

        [Test]
        public void ARepeatedIdWithAnotherUrlIsNotMistakenForAQueuedEntry()
        {
            object[] bag = QueueBag.With(1, 2);
            Assert.AreEqual(AsoK.RES_INVALID, AsoQueue.Enqueue(bag, 1, new VRCUrl("https://other.example/"), None, "", 9, 0, None, ""));
            CollectionAssert.AreEqual(new[] { 1, 2 }, QueueBag.Ids(bag));
        }

        [TestCase(AsoK.PHASE_PLAYING)]
        [TestCase(AsoK.PHASE_ENDED)]
        public void ARepeatedIdWithAnotherUrlIsNotMistakenForTheCurrentEntry(int phase)
        {
            object[] bag = QueueBag.With(1);
            QueueBag.Play(bag, 900, 4, phase);
            Assert.AreEqual(AsoK.RES_INVALID, AsoQueue.Enqueue(bag, 4, new VRCUrl("https://other.example/"), None, "", 9, 0, None, ""));
            CollectionAssert.AreEqual(new[] { 1 }, QueueBag.Ids(bag));
        }

        [Test]
        public void EnqueueDoesNotSplitASurrogatePairWhenItClips()
        {
            object[] bag = QueueBag.New();
            string cut = new string('t', AsoK.TITLE_MAX - 1);
            string lang = new string('l', AsoK.LANG_MAX - 1);
            Assert.AreEqual(AsoK.RES_OK, AsoQueue.Enqueue(bag, 5, QueueBag.Url(5), None, cut + "\uD83D\uDE00", 1, 0, None, lang + "\uD83D\uDE00"));
            Assert.AreEqual(cut, ((string[])bag[AsoK.BAG_Q_TITLE])[0]);
            Assert.AreEqual(lang, ((string[])bag[AsoK.BAG_Q_SUBLANG])[0]);
            Assert.AreEqual(AsoK.RES_OK, AsoQueue.Enqueue(bag, 6, QueueBag.Url(6), None, new string('t', AsoK.TITLE_MAX - 2) + "\uD83D\uDE00", 1, 0, None, ""));
            Assert.AreEqual(AsoK.TITLE_MAX, ((string[])bag[AsoK.BAG_Q_TITLE])[1].Length, "a pair that fits is kept");
        }

        [Test]
        public void PushHistoryDoesNotSplitASurrogatePairWhenItClips()
        {
            object[] bag = QueueBag.New();
            QueueBag.Play(bag, 900, 4, AsoK.PHASE_PLAYING);
            string cut = new string('t', AsoK.TITLE_MAX - 1);
            ((string[])bag[AsoK.BAG_S])[AsoK.S_TITLE] = cut + "\uD83D\uDE00";
            AsoQueue.PushHistory(bag, false);
            Assert.AreEqual(cut, ((string[])bag[AsoK.BAG_H_TITLE])[0]);
        }

        [TestCase(AsoK.PHASE_LOADING)]
        [TestCase(AsoK.PHASE_PLAYING)]
        [TestCase(AsoK.PHASE_ENDED)]
        [TestCase(AsoK.PHASE_FAILED)]
        public void EnqueueRefusesTheCurrentEntry(int phase)
        {
            object[] bag = QueueBag.With(1);
            QueueBag.Play(bag, 900, 4, phase);
            Assert.AreEqual(AsoK.RES_DUPLICATE, QueueBag.Add(bag, 4));
            CollectionAssert.AreEqual(new[] { 1 }, QueueBag.Ids(bag));
        }

        [Test]
        public void EnqueueRefusesAnIdTheHistoryHoldsWithTheSameUrl()
        {
            object[] bag = QueueBag.New();
            QueueBag.Play(bag, 900, 4, AsoK.PHASE_PLAYING);
            AsoQueue.PushHistory(bag, false);
            QueueBag.Play(bag, 901, 0, AsoK.PHASE_IDLE);
            Assert.AreEqual(AsoK.RES_DUPLICATE, QueueBag.Add(bag, 4));
            Assert.AreEqual(0, QueueBag.Ids(bag).Length);
        }

        [Test]
        public void ARepeatedIdWithAnotherUrlIsNotMergedWithTheHistory()
        {
            object[] bag = QueueBag.New();
            QueueBag.Play(bag, 900, 4, AsoK.PHASE_PLAYING);
            AsoQueue.PushHistory(bag, false);
            QueueBag.Play(bag, 901, 0, AsoK.PHASE_IDLE);
            Assert.AreEqual(AsoK.RES_OK, AsoQueue.Enqueue(bag, 4, new VRCUrl("https://other.example/"), None, "", 9, 0, None, ""));
            CollectionAssert.AreEqual(new[] { 4 }, QueueBag.Ids(bag));
        }

        [Test]
        public void ARetriedEnqueueIsADuplicateEvenWhenTheQueueIsFull()
        {
            object[] bag = QueueBag.New();
            QueueBag.Cfg(bag)[AsoK.CI_QUEUE_CAP] = 2;
            QueueBag.Add(bag, 1);
            QueueBag.Add(bag, 2);
            Assert.AreEqual(AsoK.RES_DUPLICATE, QueueBag.Add(bag, 2));
            Assert.AreEqual(AsoK.RES_QUEUE_FULL, QueueBag.Add(bag, 3));
        }

        [Test]
        public void EnqueueRefusesAtTheCap()
        {
            object[] bag = QueueBag.New();
            QueueBag.Cfg(bag)[AsoK.CI_QUEUE_CAP] = 3;
            for (int id = 1; id <= 3; id++) Assert.AreEqual(AsoK.RES_OK, QueueBag.Add(bag, id));
            Assert.AreEqual(AsoK.RES_QUEUE_FULL, QueueBag.Add(bag, 4));
            Assert.AreEqual(3, QueueBag.Ids(bag).Length);
        }

        [Test]
        public void TheCapCountsWaitingEntriesOnly()
        {
            object[] bag = QueueBag.New();
            QueueBag.Cfg(bag)[AsoK.CI_QUEUE_CAP] = 2;
            QueueBag.Add(bag, 1);
            QueueBag.Add(bag, 2);
            QueueBag.Mark(bag, 1);
            QueueBag.Play(bag, 900, 1, AsoK.PHASE_PLAYING);
            Assert.AreEqual(AsoK.RES_OK, QueueBag.Add(bag, 3));
            Assert.AreEqual(AsoK.RES_QUEUE_FULL, QueueBag.Add(bag, 4));
        }

        [TestCase(0)]
        [TestCase(-5)]
        public void ACapOfNothingRefusesEverything(int cap)
        {
            object[] bag = QueueBag.New();
            QueueBag.Cfg(bag)[AsoK.CI_QUEUE_CAP] = cap;
            Assert.AreEqual(AsoK.RES_QUEUE_FULL, QueueBag.Add(bag, 1));
        }

        [Test]
        public void TheCapNeverExceedsItsMaximum()
        {
            object[] bag = QueueBag.New();
            QueueBag.Cfg(bag)[AsoK.CI_QUEUE_CAP] = 1000;
            QueueBag.Cfg(bag)[AsoK.CI_QUEUE_BYTES] = 1000000;
            for (int id = 1; id <= AsoK.QUEUE_CAP_MAX; id++) Assert.AreEqual(AsoK.RES_OK, QueueBag.Add(bag, id));
            Assert.AreEqual(AsoK.RES_QUEUE_FULL, QueueBag.Add(bag, 999));
        }

        [Test]
        public void ThePerPlayerLimitCountsThatPlayersWaitingEntries()
        {
            object[] bag = QueueBag.New();
            QueueBag.Cfg(bag)[AsoK.CI_QUEUE_PER_PLAYER] = 2;
            Assert.AreEqual(AsoK.RES_OK, AsoQueue.Enqueue(bag, 1, QueueBag.Url(1), None, "", 50, 0, None, ""));
            Assert.AreEqual(AsoK.RES_OK, AsoQueue.Enqueue(bag, 2, QueueBag.Url(2), None, "", 50, 0, None, ""));
            Assert.AreEqual(AsoK.RES_QUEUE_FULL, AsoQueue.Enqueue(bag, 3, QueueBag.Url(3), None, "", 50, 0, None, ""));
            Assert.AreEqual(AsoK.RES_OK, AsoQueue.Enqueue(bag, 4, QueueBag.Url(4), None, "", 51, 0, None, ""));

            QueueBag.Mark(bag, 1);
            QueueBag.Play(bag, 900, 1, AsoK.PHASE_PLAYING);
            Assert.AreEqual(AsoK.RES_OK, AsoQueue.Enqueue(bag, 3, QueueBag.Url(3), None, "", 50, 0, None, ""));
        }

        [Test]
        public void NoPerPlayerLimitByDefault()
        {
            object[] bag = QueueBag.New();
            for (int id = 1; id <= 24; id++) Assert.AreEqual(AsoK.RES_OK, QueueBag.Add(bag, id));
        }

        [Test]
        public void EnqueueRefusesBeyondTheByteBudget()
        {
            object[] bag = QueueBag.New();
            int one = AsoQueue.EntryBytes(QueueBag.Url(1), None, "title 1", None, "");
            QueueBag.Cfg(bag)[AsoK.CI_QUEUE_BYTES] = 4 * one;
            for (int id = 1; id <= 4; id++) Assert.AreEqual(AsoK.RES_OK, QueueBag.Add(bag, id), "entry " + id);
            Assert.AreEqual(4 * one, AsoQueue.Bytes(bag));
            Assert.AreEqual(AsoK.RES_QUEUE_BYTES, QueueBag.Add(bag, 5));
            Assert.AreEqual(4, QueueBag.Ids(bag).Length);
        }

        [Test]
        public void ASingleEntryMayNotExceedAQuarterOfTheBudget()
        {
            object[] bag = QueueBag.New();
            int one = AsoQueue.EntryBytes(QueueBag.Url(1), None, "title 1", None, "");
            QueueBag.Cfg(bag)[AsoK.CI_QUEUE_BYTES] = 4 * one - 1;
            Assert.AreEqual(AsoK.RES_QUEUE_BYTES, QueueBag.Add(bag, 1));
            QueueBag.Cfg(bag)[AsoK.CI_QUEUE_BYTES] = 4 * one;
            Assert.AreEqual(AsoK.RES_OK, QueueBag.Add(bag, 1));
        }

        [Test]
        public void TheQueueStaysWithinItsBudgetPlusThePlayingEntry()
        {
            object[] bag = QueueBag.New();
            int budget = QueueBag.Cfg(bag)[AsoK.CI_QUEUE_BYTES];
            QueueBag.Cfg(bag)[AsoK.CI_QUEUE_CAP] = AsoK.QUEUE_CAP_MAX;
            VRCUrl big = new VRCUrl("https://example.com/" + new string('x', 500));
            Assert.AreEqual(AsoK.RES_OK, AsoQueue.Enqueue(bag, 1, big, None, "", 1, 0, None, ""));
            QueueBag.Mark(bag, 1);
            QueueBag.Play(bag, 900, 1, AsoK.PHASE_PLAYING);
            int playing = AsoQueue.Bytes(bag);

            int accepted = 0;
            for (int id = 2; id < 80; id++)
            {
                int result = AsoQueue.Enqueue(bag, id, big, None, "", 1, 0, None, "");
                if (result == AsoK.RES_OK) accepted++;
                else Assert.AreEqual(AsoK.RES_QUEUE_BYTES, result);
            }
            Assert.AreEqual(budget / playing, accepted);
            Assert.LessOrEqual(AsoQueue.Bytes(bag), budget + playing);
            Assert.Greater(AsoQueue.Bytes(bag), budget);
        }

        [Test]
        public void EnqueueMeasuresTheClippedTitle()
        {
            object[] bag = QueueBag.New();
            Assert.AreEqual(AsoK.RES_OK, AsoQueue.Enqueue(bag, 1, QueueBag.Url(1), None, new string('t', 5000), 1, 0, None, ""));
            Assert.AreEqual(AsoQueue.EntryBytes(QueueBag.Url(1), None, new string('t', AsoK.TITLE_MAX), None, ""), AsoQueue.Bytes(bag));
        }

        [Test]
        public void RemoveTakesOneEntryOutAndKeepsTheRest()
        {
            object[] bag = QueueBag.With(1, 2, 3, 4);
            Assert.AreEqual(AsoK.RES_OK, AsoQueue.Remove(bag, 3));
            CollectionAssert.AreEqual(new[] { 1, 2, 4 }, QueueBag.Ids(bag));
            QueueBag.AssertAligned(bag, AsoK.BAG_Q_ID);
            Assert.AreEqual(AsoK.RES_OK, AsoQueue.Remove(bag, 1));
            Assert.AreEqual(AsoK.RES_OK, AsoQueue.Remove(bag, 4));
            Assert.AreEqual(AsoK.RES_OK, AsoQueue.Remove(bag, 2));
            Assert.AreEqual(0, QueueBag.Ids(bag).Length);
            QueueBag.AssertAligned(bag, AsoK.BAG_Q_ID);
        }

        [TestCase(9)]
        [TestCase(0)]
        public void RemoveOfAnAbsentEntryIsStale(int id)
        {
            object[] bag = QueueBag.With(1, 2);
            Assert.AreEqual(AsoK.RES_STALE, AsoQueue.Remove(bag, id));
            Assert.AreEqual(AsoK.RES_STALE, AsoQueue.Remove(QueueBag.New(), id));
            CollectionAssert.AreEqual(new[] { 1, 2 }, QueueBag.Ids(bag));
        }

        [Test]
        public void ARetriedRemoveIsStale()
        {
            object[] bag = QueueBag.With(1, 2);
            Assert.AreEqual(AsoK.RES_OK, AsoQueue.Remove(bag, 1));
            Assert.AreEqual(AsoK.RES_STALE, AsoQueue.Remove(bag, 1));
        }

        [Test]
        public void RemoveRefusesTheEntryThatIsPlaying()
        {
            object[] bag = QueueBag.With(1, 2);
            QueueBag.Mark(bag, 1);
            QueueBag.Play(bag, 900, 1, AsoK.PHASE_PLAYING);
            Assert.AreEqual(AsoK.RES_STALE, AsoQueue.Remove(bag, 1));
            CollectionAssert.AreEqual(new[] { 1, 2 }, QueueBag.Ids(bag));
            Assert.AreEqual(1, QueueBag.I(bag)[AsoK.I_QPLAYING_ID]);
        }

        [Test]
        public void RemoveOfAMarkedEntryTheCoreDoesNotPlayClearsTheMark()
        {
            object[] bag = QueueBag.With(1, 2);
            QueueBag.Mark(bag, 2);
            QueueBag.Play(bag, 900, 77, AsoK.PHASE_PLAYING);
            Assert.AreEqual(AsoK.RES_OK, AsoQueue.Remove(bag, 2));
            CollectionAssert.AreEqual(new[] { 1 }, QueueBag.Ids(bag));
            Assert.AreEqual(0, QueueBag.I(bag)[AsoK.I_QPLAYING_ID]);
        }

        [Test]
        public void RemoveOfAWaitingEntryKeepsTheMark()
        {
            object[] bag = QueueBag.With(1, 2, 3);
            QueueBag.Mark(bag, 1);
            QueueBag.Play(bag, 900, 1, AsoK.PHASE_PLAYING);
            Assert.AreEqual(AsoK.RES_OK, AsoQueue.Remove(bag, 3));
            Assert.AreEqual(1, QueueBag.I(bag)[AsoK.I_QPLAYING_ID]);
        }

        [Test]
        public void RemoveMarkedReleasesThePlayingEntry()
        {
            object[] bag = QueueBag.With(1, 2, 3);
            QueueBag.Mark(bag, 2);
            QueueBag.Play(bag, 900, 2, AsoK.PHASE_PLAYING);
            Assert.AreEqual(AsoK.RES_OK, AsoQueue.RemoveMarked(bag));
            CollectionAssert.AreEqual(new[] { 1, 3 }, QueueBag.Ids(bag));
            Assert.AreEqual(0, QueueBag.I(bag)[AsoK.I_QPLAYING_ID]);
            QueueBag.AssertAligned(bag, AsoK.BAG_Q_ID);
        }

        [TestCase(0)]
        [TestCase(9)]
        public void RemoveMarkedWithoutAQueuedMarkIsStaleAndClearsIt(int mark)
        {
            object[] bag = QueueBag.With(1, 2);
            QueueBag.Mark(bag, mark);
            Assert.AreEqual(AsoK.RES_STALE, AsoQueue.RemoveMarked(bag));
            CollectionAssert.AreEqual(new[] { 1, 2 }, QueueBag.Ids(bag));
            Assert.AreEqual(0, QueueBag.I(bag)[AsoK.I_QPLAYING_ID]);
        }

        [TestCase(1, 0, new[] { 2, 3, 4, 1 })]
        [TestCase(4, 0, new[] { 1, 2, 3, 4 })]
        [TestCase(2, 0, new[] { 1, 3, 4, 2 })]
        [TestCase(4, 1, new[] { 4, 1, 2, 3 })]
        [TestCase(3, 2, new[] { 1, 3, 2, 4 })]
        [TestCase(1, 4, new[] { 2, 3, 1, 4 })]
        [TestCase(1, 3, new[] { 2, 1, 3, 4 })]
        [TestCase(1, 2, new[] { 1, 2, 3, 4 })]
        [TestCase(2, 2, new[] { 1, 2, 3, 4 })]
        [TestCase(3, 4, new[] { 1, 2, 3, 4 })]
        [TestCase(2, 4, new[] { 1, 3, 2, 4 })]
        public void MovePutsAnEntryBeforeAnother(int id, int beforeId, int[] expected)
        {
            object[] bag = QueueBag.With(1, 2, 3, 4);
            Assert.AreEqual(AsoK.RES_OK, AsoQueue.Move(bag, id, beforeId));
            CollectionAssert.AreEqual(expected, QueueBag.Ids(bag));
            QueueBag.AssertAligned(bag, AsoK.BAG_Q_ID);
        }

        [TestCase(9, 0)]
        [TestCase(0, 1)]
        [TestCase(1, 9)]
        [TestCase(9, 9)]
        public void MoveWithAnAbsentEntryIsStale(int id, int beforeId)
        {
            object[] bag = QueueBag.With(1, 2, 3);
            Assert.AreEqual(AsoK.RES_STALE, AsoQueue.Move(bag, id, beforeId));
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, QueueBag.Ids(bag));
        }

        [Test]
        public void MoveInAQueueOfOneChangesNothing()
        {
            object[] bag = QueueBag.With(1);
            Assert.AreEqual(AsoK.RES_OK, AsoQueue.Move(bag, 1, 0));
            CollectionAssert.AreEqual(new[] { 1 }, QueueBag.Ids(bag));
        }

        [Test]
        public void MoveRefusesTheEntryThatIsPlayingButMovesAroundIt()
        {
            object[] bag = QueueBag.With(1, 2, 3);
            QueueBag.Mark(bag, 1);
            QueueBag.Play(bag, 900, 1, AsoK.PHASE_PLAYING);
            Assert.AreEqual(AsoK.RES_STALE, AsoQueue.Move(bag, 1, 0));
            Assert.AreEqual(AsoK.RES_OK, AsoQueue.Move(bag, 3, 2));
            CollectionAssert.AreEqual(new[] { 1, 3, 2 }, QueueBag.Ids(bag));
            Assert.AreEqual(1, QueueBag.I(bag)[AsoK.I_QPLAYING_ID]);
        }

        [Test]
        public void MoveKeepsAMarkOnAnEntryTheCoreDoesNotPlay()
        {
            object[] bag = QueueBag.With(1, 2, 3);
            QueueBag.Mark(bag, 2);
            Assert.AreEqual(AsoK.RES_OK, AsoQueue.Move(bag, 2, 0));
            CollectionAssert.AreEqual(new[] { 1, 3, 2 }, QueueBag.Ids(bag));
            Assert.AreEqual(2, QueueBag.I(bag)[AsoK.I_QPLAYING_ID]);
        }

        [Test]
        public void ClearEmptiesAQueueInWhichNothingPlays()
        {
            object[] bag = QueueBag.With(1, 2, 3);
            Assert.AreEqual(AsoK.RES_OK, AsoQueue.Clear(bag));
            Assert.AreEqual(0, QueueBag.Ids(bag).Length);
            QueueBag.AssertAligned(bag, AsoK.BAG_Q_ID);
            Assert.AreEqual(AsoK.RES_OK, AsoQueue.Clear(bag));
        }

        [Test]
        public void ClearKeepsTheEntryThatIsPlaying()
        {
            object[] bag = QueueBag.With(1, 2, 3);
            QueueBag.Mark(bag, 2);
            QueueBag.Play(bag, 900, 2, AsoK.PHASE_PLAYING);
            Assert.AreEqual(AsoK.RES_OK, AsoQueue.Clear(bag));
            CollectionAssert.AreEqual(new[] { 2 }, QueueBag.Ids(bag));
            Assert.AreEqual(2, QueueBag.I(bag)[AsoK.I_QPLAYING_ID]);
            QueueBag.AssertAligned(bag, AsoK.BAG_Q_ID);
        }

        [Test]
        public void ClearRemovesAMarkedEntryTheCoreDoesNotPlayWithItsMark()
        {
            object[] bag = QueueBag.With(1, 2, 3);
            QueueBag.Mark(bag, 2);
            QueueBag.Play(bag, 900, 77, AsoK.PHASE_PLAYING);
            Assert.AreEqual(AsoK.RES_OK, AsoQueue.Clear(bag));
            Assert.AreEqual(0, QueueBag.Ids(bag).Length);
            Assert.AreEqual(0, QueueBag.I(bag)[AsoK.I_QPLAYING_ID]);
        }

        [TestCase(new int[0], 0, -1)]
        [TestCase(new[] { 1, 2 }, 0, 0)]
        [TestCase(new[] { 1, 2 }, 1, 1)]
        [TestCase(new[] { 1, 2 }, 2, 0)]
        [TestCase(new[] { 1 }, 1, -1)]
        [TestCase(new[] { 1, 2 }, 9, 0)]
        public void FirstWaitingSkipsTheMarkedEntry(int[] ids, int mark, int expected)
        {
            object[] bag = QueueBag.With(ids);
            QueueBag.Mark(bag, mark);
            Assert.AreEqual(expected, AsoQueue.FirstWaiting(bag));
        }

        [Test]
        public void FirstWaitingSkipsAMarkTheCoreDoesNotPlay()
        {
            object[] bag = QueueBag.With(1, 2);
            QueueBag.Mark(bag, 1);
            QueueBag.Play(bag, 900, 77, AsoK.PHASE_PLAYING);
            Assert.AreEqual(1, AsoQueue.FirstWaiting(bag));
        }

        [Test]
        public void LookupsFindEntriesByIdAndNeverTheZeroId()
        {
            object[] bag = QueueBag.With(5, 6);
            Assert.AreEqual(0, AsoQueue.IndexOf(bag, 5));
            Assert.AreEqual(1, AsoQueue.IndexOf(bag, 6));
            Assert.AreEqual(-1, AsoQueue.IndexOf(bag, 7));
            Assert.AreEqual(-1, AsoQueue.IndexOf(bag, 0));
            Assert.IsTrue(AsoQueue.Contains(bag, 6));
            Assert.IsFalse(AsoQueue.Contains(bag, 7));
            Assert.IsFalse(AsoQueue.Contains(bag, 0));
            Assert.IsFalse(AsoQueue.HistoryContains(bag, 5));

            QueueBag.Play(bag, 900, 0, AsoK.PHASE_PLAYING);
            AsoQueue.PushHistory(bag, false);
            QueueBag.Play(bag, 901, 8, AsoK.PHASE_PLAYING);
            AsoQueue.PushHistory(bag, false);
            Assert.IsTrue(AsoQueue.HistoryContains(bag, 8));
            Assert.IsFalse(AsoQueue.HistoryContains(bag, 5));
            Assert.IsFalse(AsoQueue.HistoryContains(bag, 0));
            Assert.IsFalse(AsoQueue.Contains(bag, 8));
        }

        // "Play now" media has no entry id, and a row without one cannot be played again.
        [Test]
        public void PushHistoryGivesMediaWithoutAnEntryAnIdOfItsOwn()
        {
            object[] bag = QueueBag.New();
            QueueBag.Play(bag, 900, 0, AsoK.PHASE_PLAYING);
            AsoQueue.PushHistory(bag, false);
            QueueBag.Play(bag, 901, 0, AsoK.PHASE_PLAYING);
            AsoQueue.PushHistory(bag, false);
            int[] ids = (int[])bag[AsoK.BAG_H_ID];
            Assert.AreNotEqual(0, ids[0]);
            Assert.AreNotEqual(0, ids[1]);
            Assert.AreNotEqual(ids[0], ids[1]);
        }

        [Test]
        public void PushHistoryInsertsTheCurrentMediaAtTheFront()
        {
            object[] bag = QueueBag.New();
            VRCUrl alt = new VRCUrl("https://example.com/alt");
            QueueBag.Play(bag, 900, 4, AsoK.PHASE_PLAYING);
            ((VRCUrl[])bag[AsoK.BAG_U])[AsoK.U_ALT] = alt;
            QueueBag.I(bag)[AsoK.I_ADDED_BY] = 33;
            AsoQueue.PushHistory(bag, false);
            QueueBag.Play(bag, 901, 5, AsoK.PHASE_LOADING);
            AsoQueue.PushHistory(bag, false);

            CollectionAssert.AreEqual(new[] { 5, 4 }, QueueBag.HistoryIds(bag));
            Assert.AreEqual(QueueBag.Url(4), ((VRCUrl[])bag[AsoK.BAG_H_MAIN])[1]);
            Assert.AreSame(alt, ((VRCUrl[])bag[AsoK.BAG_H_ALT])[1]);
            Assert.AreEqual("title 4", ((string[])bag[AsoK.BAG_H_TITLE])[1]);
            Assert.AreEqual(33, ((int[])bag[AsoK.BAG_H_BY])[1]);
            Assert.AreEqual(0, ((byte[])bag[AsoK.BAG_H_FLAGS])[1]);
            Assert.AreSame(VRCUrl.Empty, ((VRCUrl[])bag[AsoK.BAG_H_SUB])[1]);
            Assert.AreEqual("", ((string[])bag[AsoK.BAG_H_SUBLANG])[1]);
            QueueBag.AssertAligned(bag, AsoK.BAG_H_ID);
        }

        [Test]
        public void PushHistoryRecordsWhichMediaItHolds()
        {
            object[] bag = QueueBag.New();
            QueueBag.Play(bag, 900, 4, AsoK.PHASE_PLAYING);
            AsoQueue.PushHistory(bag, false);
            Assert.AreEqual(900, QueueBag.I(bag)[AsoK.I_HLAST_MEDIA_ID]);
        }

        [Test]
        public void PushHistoryMarksAFailedEntry()
        {
            object[] bag = QueueBag.New();
            QueueBag.Play(bag, 900, 4, AsoK.PHASE_LOADING);
            AsoQueue.PushHistory(bag, true);
            Assert.AreEqual(AsoK.EF_FAILED, ((byte[])bag[AsoK.BAG_H_FLAGS])[0]);
        }

        [Test]
        public void PushHistoryCarriesTheSubtitleAndFlagsOfTheQueueEntry()
        {
            object[] bag = QueueBag.New();
            VRCUrl sub = new VRCUrl("https://example.com/4.vtt");
            int flags = AsoK.EF_LIVE | (AsoK.BACKEND_UNITY << AsoK.EF_BACKEND_SHIFT);
            AsoQueue.Enqueue(bag, 4, QueueBag.Url(4), None, "queued title", 9, flags, sub, "en");
            QueueBag.Mark(bag, 4);
            QueueBag.Play(bag, 900, 4, AsoK.PHASE_PLAYING);
            ((string[])bag[AsoK.BAG_S])[AsoK.S_TITLE] = "renamed";
            AsoQueue.PushHistory(bag, true);

            Assert.AreSame(sub, ((VRCUrl[])bag[AsoK.BAG_H_SUB])[0]);
            Assert.AreEqual("en", ((string[])bag[AsoK.BAG_H_SUBLANG])[0]);
            Assert.AreEqual(flags | AsoK.EF_FAILED, ((byte[])bag[AsoK.BAG_H_FLAGS])[0]);
            Assert.AreEqual("renamed", ((string[])bag[AsoK.BAG_H_TITLE])[0]);
            CollectionAssert.AreEqual(new[] { 4 }, QueueBag.Ids(bag), "the push must not release the queue entry");
            Assert.AreEqual(4, QueueBag.I(bag)[AsoK.I_QPLAYING_ID]);
        }

        [Test]
        public void PushHistoryKeepsTheSubtitleOfAnEntryReplayedFromTheHistory()
        {
            object[] bag = QueueBag.New();
            VRCUrl sub = new VRCUrl("https://example.com/4.vtt");
            int flags = AsoK.EF_BAKED_SUBS | (AsoK.BACKEND_UNITY << AsoK.EF_BACKEND_SHIFT);
            AsoQueue.Enqueue(bag, 4, QueueBag.Url(4), None, "queued title", 9, flags, sub, "en");
            QueueBag.Mark(bag, 4);
            QueueBag.Play(bag, 900, 4, AsoK.PHASE_PLAYING);
            AsoQueue.PushHistory(bag, true);
            AsoQueue.RemoveMarked(bag);

            QueueBag.Play(bag, 901, 4, AsoK.PHASE_PLAYING);
            AsoQueue.PushHistory(bag, false);
            QueueBag.Play(bag, 902, 4, AsoK.PHASE_PLAYING);
            AsoQueue.PushHistory(bag, false);

            CollectionAssert.AreEqual(new[] { 4, 4, 4 }, QueueBag.HistoryIds(bag));
            for (int i = 0; i < 2; i++)
            {
                Assert.AreSame(sub, ((VRCUrl[])bag[AsoK.BAG_H_SUB])[i]);
                Assert.AreEqual("en", ((string[])bag[AsoK.BAG_H_SUBLANG])[i]);
                Assert.AreEqual(flags, ((byte[])bag[AsoK.BAG_H_FLAGS])[i], "the failure of an earlier play is not inherited");
            }
        }

        [Test]
        public void PushHistoryTakesNoSubtitleFromAnotherEntryWithTheSameId()
        {
            object[] bag = QueueBag.New();
            AsoQueue.Enqueue(bag, 4, QueueBag.Url(4), None, "", 9, 0, new VRCUrl("https://example.com/4.vtt"), "en");
            QueueBag.Mark(bag, 4);
            QueueBag.Play(bag, 900, 4, AsoK.PHASE_PLAYING);
            AsoQueue.PushHistory(bag, false);
            AsoQueue.RemoveMarked(bag);

            QueueBag.Play(bag, 901, 4, AsoK.PHASE_PLAYING);
            ((VRCUrl[])bag[AsoK.BAG_U])[AsoK.U_MAIN] = new VRCUrl("https://other.example/");
            AsoQueue.PushHistory(bag, false);
            Assert.AreSame(VRCUrl.Empty, ((VRCUrl[])bag[AsoK.BAG_H_SUB])[0]);
            Assert.AreEqual("", ((string[])bag[AsoK.BAG_H_SUBLANG])[0]);
        }

        [TestCase(AsoK.F_LIVE_HINT, 0, AsoK.EF_LIVE)]
        [TestCase(AsoK.BACKEND_AVPRO << AsoK.F_BACKEND_HINT_SHIFT, 0, AsoK.BACKEND_AVPRO << AsoK.EF_BACKEND_SHIFT)]
        [TestCase(AsoK.BACKEND_UNITY << AsoK.F_BACKEND_HINT_SHIFT, 0, AsoK.BACKEND_UNITY << AsoK.EF_BACKEND_SHIFT)]
        [TestCase(0, AsoK.ENTRY_PLAYLIST_BIT | 3, AsoK.EF_PLAYLIST)]
        [TestCase(AsoK.F_LOCKED | AsoK.F_PAUSED | AsoK.F_SHUFFLE | AsoK.F_BOOTED | AsoK.F_STEREO_MASK | AsoK.F_PROJECTION_MASK, 12, 0)]
        [TestCase(-1, AsoK.ENTRY_PLAYLIST_BIT, AsoK.EF_LIVE | AsoK.EF_BACKEND_MASK | AsoK.EF_PLAYLIST)]
        public void PushHistoryDerivesTheFlagsOfUnqueuedMediaFromTheCore(int coreFlags, int entryId, int expected)
        {
            object[] bag = QueueBag.New();
            QueueBag.Play(bag, 900, entryId, AsoK.PHASE_PLAYING);
            QueueBag.I(bag)[AsoK.I_FLAGS] = coreFlags;
            AsoQueue.PushHistory(bag, false);
            Assert.AreEqual(expected, ((byte[])bag[AsoK.BAG_H_FLAGS])[0]);
        }

        [Test]
        public void PushHistoryEvictsTheOldestBeyondTheCap()
        {
            object[] bag = QueueBag.New();
            QueueBag.Cfg(bag)[AsoK.CI_HISTORY_CAP] = 3;
            for (int id = 1; id <= 5; id++)
            {
                QueueBag.Play(bag, 900 + id, id, AsoK.PHASE_PLAYING);
                AsoQueue.PushHistory(bag, false);
            }
            CollectionAssert.AreEqual(new[] { 5, 4, 3 }, QueueBag.HistoryIds(bag));
            QueueBag.AssertAligned(bag, AsoK.BAG_H_ID);
        }

        [Test]
        public void PushHistoryEvictsTheOldestBeyondTheByteBudget()
        {
            object[] bag = QueueBag.New();
            int one = AsoQueue.EntryBytes(QueueBag.Url(1), None, "title 1", None, "");
            QueueBag.Cfg(bag)[AsoK.CI_HISTORY_BYTES] = 3 * one + one / 2;
            for (int id = 1; id <= 6; id++)
            {
                QueueBag.Play(bag, 900 + id, id, AsoK.PHASE_PLAYING);
                AsoQueue.PushHistory(bag, false);
                Assert.LessOrEqual(AsoQueue.HistoryBytes(bag), 3 * one + one / 2);
            }
            CollectionAssert.AreEqual(new[] { 6, 5, 4 }, QueueBag.HistoryIds(bag));
        }

        [Test]
        public void AnEntryLargerThanTheHistoryBudgetIsNotKept()
        {
            object[] bag = QueueBag.New();
            QueueBag.Play(bag, 900, 1, AsoK.PHASE_PLAYING);
            AsoQueue.PushHistory(bag, false);
            QueueBag.Cfg(bag)[AsoK.CI_HISTORY_BYTES] = 10;
            QueueBag.Play(bag, 901, 2, AsoK.PHASE_PLAYING);
            AsoQueue.PushHistory(bag, false);
            Assert.AreEqual(0, QueueBag.HistoryIds(bag).Length);
            Assert.AreEqual(901, QueueBag.I(bag)[AsoK.I_HLAST_MEDIA_ID]);
            QueueBag.AssertAligned(bag, AsoK.BAG_H_ID);
        }

        [TestCase(0)]
        [TestCase(-1)]
        public void AHistoryCapOfNothingKeepsNothing(int cap)
        {
            object[] bag = QueueBag.New();
            QueueBag.Cfg(bag)[AsoK.CI_HISTORY_CAP] = cap;
            QueueBag.Play(bag, 900, 1, AsoK.PHASE_PLAYING);
            AsoQueue.PushHistory(bag, false);
            Assert.AreEqual(0, QueueBag.HistoryIds(bag).Length);
        }

        [Test]
        public void TheHistoryCapNeverExceedsItsMaximum()
        {
            object[] bag = QueueBag.New();
            QueueBag.Cfg(bag)[AsoK.CI_HISTORY_CAP] = 500;
            QueueBag.Cfg(bag)[AsoK.CI_HISTORY_BYTES] = 1000000;
            for (int id = 1; id <= 40; id++)
            {
                QueueBag.Play(bag, 900 + id, id, AsoK.PHASE_PLAYING);
                AsoQueue.PushHistory(bag, false);
            }
            Assert.AreEqual(AsoK.HISTORY_CAP_MAX, QueueBag.HistoryIds(bag).Length);
            Assert.AreEqual(40, QueueBag.HistoryIds(bag)[0]);
        }

        [Test]
        public void NewEntryIdCountsFromOneInThePlayersIdSpace()
        {
            object[] bag = QueueBag.New();
            Assert.AreEqual((QueueBag.Me << 16) | 1, AsoQueue.NewEntryId(bag));
            Assert.AreEqual((QueueBag.Me << 16) | 2, AsoQueue.NewEntryId(bag));
            Assert.AreEqual(2, QueueBag.I(bag)[AsoK.I_ENTRY_SEQ]);
        }

        [Test]
        public void NewEntryIdSkipsZeroWhenTheCounterWraps()
        {
            object[] bag = QueueBag.New();
            QueueBag.I(bag)[AsoK.I_ENTRY_SEQ] = 0xFFFE;
            Assert.AreEqual((QueueBag.Me << 16) | 0xFFFF, AsoQueue.NewEntryId(bag));
            Assert.AreEqual((QueueBag.Me << 16) | 1, AsoQueue.NewEntryId(bag));
        }

        [TestCase(1, 1 << 16)]
        [TestCase(0x3FFF, 0x3FFF << 16)]
        [TestCase(0x4000, 0)]
        [TestCase(0x4005, 5 << 16)]
        [TestCase(-1, 0x3FFF << 16)]
        [TestCase(int.MaxValue, 0x3FFF << 16)]
        public void NewEntryIdIsNeverZeroAndNeverAPlaylistId(int playerId, int high)
        {
            object[] bag = QueueBag.New();
            QueueBag.I(bag)[AsoK.I_LOCAL_ID] = playerId;
            for (int i = 0; i < 3; i++)
            {
                int id = AsoQueue.NewEntryId(bag);
                Assert.AreEqual(high | (i + 1), id);
                Assert.AreNotEqual(0, id);
                Assert.AreEqual(0, id & AsoK.ENTRY_PLAYLIST_BIT);
                Assert.Greater(id, 0);
            }
        }

        [TestCase(0, 0, 0x40000000)]
        [TestCase(1, 0, 0x40100000)]
        [TestCase(0, 1, 0x40000001)]
        [TestCase(1023, 0xFFFFF, 0x7FFFFFFF)]
        [TestCase(1024, 0, 0x40000000)]
        [TestCase(3, 0x100005, 0x40300005)]
        [TestCase(-1, -1, 0x7FFFFFFF)]
        public void PlaylistEntryIdPacksListAndTrack(int list, int track, int expected)
        {
            int id = AsoQueue.PlaylistEntryId(list, track);
            Assert.AreEqual(expected, id);
            Assert.AreNotEqual(0, id & AsoK.ENTRY_PLAYLIST_BIT);
            Assert.Greater(id, 0);
        }

        [TestCase(null, 0)]
        [TestCase("", 0)]
        [TestCase("a", 2)]
        [TestCase("https://www.youtube.com/watch?v=dQw4w9WgXcQ", 86)]
        [TestCase("\u65E5\u672C\u8A9E", 6)]
        public void SyncBytesIsTwoPerCharacter(string text, int expected)
        {
            Assert.AreEqual(expected, AsoQueue.SyncBytes(text));
        }

        [Test]
        public void EventBytesIsTheUtf8Length()
        {
            string[] texts =
            {
                "", "plain ascii", "\u007F\u0080", "\u07FF\u0800", "caf\u00E9 \u00FC", "\u65E5\u672C\u8A9E", "\uFFFF\uD7FF\uE000", "\uD83D\uDE00",
                "a\uD83D\uDE00b\uD83C\uDFB5", "\uD83D", "\uDE00", "\uDE00\uD83D", "\uD83D\uD83D\uDE00", "x\uD83Dy", "\uDBFF\uDFFF", "\uD800\uDC00",
            };
            for (int i = 0; i < texts.Length; i++) Assert.AreEqual(Encoding.UTF8.GetByteCount(texts[i]), AsoQueue.EventBytes(texts[i]), "case " + i);
            Assert.AreEqual(1, AsoQueue.EventBytes("a"));
            Assert.AreEqual(2, AsoQueue.EventBytes("\u00E9"));
            Assert.AreEqual(3, AsoQueue.EventBytes("\u65E5"));
            Assert.AreEqual(4, AsoQueue.EventBytes("\uD83D\uDE00"));
            Assert.AreEqual(2, AsoQueue.SyncBytes("\uD83D\uDE00") / 2);
        }

        [Test]
        public void EventBytesOfNothingIsZero()
        {
            Assert.AreEqual(0, AsoQueue.EventBytes(null));
        }

        [Test]
        public void EntryBytesIsTheBasePlusEveryText()
        {
            VRCUrl youtube = new VRCUrl("https://www.youtube.com/watch?v=dQw4w9WgXcQ");
            Assert.AreEqual(190, AsoQueue.EntryBytes(youtube, VRCUrl.Empty, new string('t', 40), VRCUrl.Empty, ""));
            Assert.AreEqual(AsoK.ENTRY_BASE_BYTES, AsoQueue.EntryBytes(null, null, null, null, null));
            Assert.AreEqual(AsoK.ENTRY_BASE_BYTES, AsoQueue.EntryBytes(VRCUrl.Empty, VRCUrl.Empty, "", VRCUrl.Empty, ""));
            Assert.AreEqual(24 + 2 * (1 + 2 + 3 + 4 + 5), AsoQueue.EntryBytes(new VRCUrl("a"), new VRCUrl("bb"), "ccc", new VRCUrl("dddd"), "eeeee"));
        }

        [Test]
        public void BytesSumTheEntriesOfEachStore()
        {
            object[] bag = QueueBag.New();
            Assert.AreEqual(0, AsoQueue.Bytes(bag));
            Assert.AreEqual(0, AsoQueue.HistoryBytes(bag));
            VRCUrl sub = new VRCUrl("https://example.com/s.srt");
            AsoQueue.Enqueue(bag, 1, QueueBag.Url(1), QueueBag.Url(2), "one", 1, 0, sub, "en");
            AsoQueue.Enqueue(bag, 2, QueueBag.Url(2), None, "", 1, 0, None, "");
            int first = AsoQueue.EntryBytes(QueueBag.Url(1), QueueBag.Url(2), "one", sub, "en");
            int second = AsoQueue.EntryBytes(QueueBag.Url(2), None, "", None, "");
            Assert.AreEqual(first + second, AsoQueue.Bytes(bag));
            Assert.AreEqual(0, AsoQueue.HistoryBytes(bag));

            QueueBag.Mark(bag, 1);
            QueueBag.Play(bag, 900, 1, AsoK.PHASE_PLAYING);
            Assert.AreEqual(first + second, AsoQueue.Bytes(bag), "the playing entry is part of the payload");
            AsoQueue.PushHistory(bag, false);
            Assert.AreEqual(AsoQueue.EntryBytes(QueueBag.Url(1), None, "title 1", sub, "en"), AsoQueue.HistoryBytes(bag));
        }

        [TestCase(512, 256, 4584)]
        [TestCase(1024, 256, 6632)]
        [TestCase(0, 0, 488)]
        [TestCase(-5, -5, 488)]
        [TestCase(1, 0, 492)]
        [TestCase(0, 1, 496)]
        public void CoreWorstCaseHolds(int maxUrl, int maxSubUrl, int expected)
        {
            Assert.AreEqual(expected, AsoQueue.CoreWorstCase(maxUrl, maxSubUrl));
        }

        [Test]
        public void CoreWorstCaseAtTheMaximaFitsTheBudget()
        {
            Assert.LessOrEqual(AsoQueue.CoreWorstCase(1024, 256), AsoK.CORE_BUDGET);
            Assert.Greater(AsoQueue.CoreWorstCase(2048, 256), AsoK.CORE_BUDGET);
        }

        [Test]
        public void CoreWorstCaseSaturates()
        {
            Assert.AreEqual(int.MaxValue, AsoQueue.CoreWorstCase(int.MaxValue, int.MaxValue));
            Assert.AreEqual(int.MaxValue, AsoQueue.CoreWorstCase(int.MaxValue, 0));
        }
    }
}
