using System.Reflection;
using Asoyon.Core;
using NUnit.Framework;
using VRC.SDKBase;

namespace Asoyon.Tests
{
    public class AsoLoadTests
    {
        private const int ANY = int.MinValue;
        private const string MAIN = "https://example.com/video.mp4";
        private const string ALT = "https://example.com/mobile.mp4";
        private const int MEDIA = 0x00500005;
        private const int DISC = 0x00500077;

        private static int[] I(object[] bag)
        {
            return (int[])bag[AsoK.BAG_I];
        }

        private static double[] D(object[] bag)
        {
            return (double[])bag[AsoK.BAG_D];
        }

        private static object[] NewBag()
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
            for (int list = AsoK.BAG_Q_ID; list <= AsoK.BAG_H_ID; list += AsoK.BAG_H_ID - AsoK.BAG_Q_ID)
            {
                bag[list] = new int[0];
                bag[list + 1] = new VRCUrl[0];
                bag[list + 2] = new VRCUrl[0];
                bag[list + 3] = new string[0];
                bag[list + 4] = new int[0];
                bag[list + 5] = new byte[0];
                bag[list + 6] = new VRCUrl[0];
                bag[list + 7] = new string[0];
            }
            bag[AsoK.BAG_RX_I] = new int[32];
            bag[AsoK.BAG_RX_D] = new double[8];
            bag[AsoK.BAG_RX_S] = new[] { "" };
            bag[AsoK.BAG_RX_U] = new[] { VRCUrl.Empty, VRCUrl.Empty };
            bag[AsoK.BAG_RX_ARR] = new object[20];
            int[] cfgI = new int[AsoK.CI_COUNT];
            cfgI[AsoK.CI_OUT_TICKS] = AsoK.DEF_OUT_TICKS;
            cfgI[AsoK.CI_MISS_LIMIT] = AsoK.DEF_MISS_LIMIT;
            cfgI[AsoK.CI_REQ_RETRIES] = AsoK.DEF_REQ_RETRIES;
            cfgI[AsoK.CI_DRIFT_SEEK_MAX] = AsoK.DEF_DRIFT_SEEK_MAX;
            bag[AsoK.BAG_CFG_I] = cfgI;
            double[] cfgD = new double[AsoK.CD_COUNT];
            foreach (FieldInfo field in typeof(AsoK).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (!field.Name.StartsWith("CD_", System.StringComparison.Ordinal) || field.Name == "CD_COUNT") continue;
                FieldInfo def = typeof(AsoK).GetField("DEF_" + field.Name.Substring(3));
                if (def != null && def.FieldType == typeof(double)) cfgD[(int)field.GetRawConstantValue()] = (double)def.GetRawConstantValue();
            }
            cfgD[AsoK.CD_SPEED_MIN] = 0.25;
            cfgD[AsoK.CD_SPEED_MAX] = 2.0;
            cfgD[AsoK.CD_NEAR_RADIUS] = 15.0;
            bag[AsoK.BAG_CFG_D] = cfgD;
            bag[AsoK.BAG_CFG_NAMES] = new string[0];
            bag[AsoK.BAG_CFG_DOMAINS] = new string[0];
            bag[AsoK.BAG_CFG_TIERS] = new int[2 * AsoK.ACT_COUNT];
            bag[AsoK.BAG_CFG_URL] = new[] { VRCUrl.Empty, VRCUrl.Empty };
            bag[AsoK.BAG_CFG_HOSTS] = new string[0];
            bag[AsoK.BAG_CONTENT] = new object[16];
            bag[AsoK.BAG_ROSTER_I] = new int[AsoK.ROSTER_CAP * AsoK.RS_STRIDE];
            bag[AsoK.BAG_ROSTER_D] = new double[AsoK.ROSTER_CAP * AsoK.RD_STRIDE];
            bag[AsoK.BAG_PEND_I] = new int[AsoK.PENDING_CAP * AsoK.P_STRIDE];
            bag[AsoK.BAG_PEND_D] = new double[AsoK.PENDING_CAP * AsoK.PD_STRIDE];
            bag[AsoK.BAG_PEND_O] = new object[AsoK.PENDING_CAP * AsoK.PO_STRIDE];
            bag[AsoK.BAG_STAGE_I] = new int[AsoK.STAGE_CAP * 12];
            bag[AsoK.BAG_STAGE_D] = new double[AsoK.STAGE_CAP * 4];
            bag[AsoK.BAG_STAGE_O] = new object[AsoK.STAGE_CAP * 6];
            bag[AsoK.BAG_INBOX_I] = new int[AsoK.INBOX_CAP * (AsoK.ARG_I + 1)];
            bag[AsoK.BAG_INBOX_D] = new double[AsoK.INBOX_CAP * AsoK.ARG_D];
            bag[AsoK.BAG_INBOX_O] = new object[AsoK.INBOX_CAP * AsoK.ARG_O];
            bag[AsoK.BAG_DEAD_I] = new int[8];
            bag[AsoK.BAG_DEAD_D] = new double[8];
            bag[AsoK.BAG_CMD_I] = new int[AsoK.CMD_CAP * 4];
            bag[AsoK.BAG_CMD_D] = new double[AsoK.CMD_CAP];
            bag[AsoK.BAG_CMD_O] = new object[AsoK.CMD_CAP];

            int[] bagI = I(bag);
            double[] bagD = D(bag);
            bagI[AsoK.I_LOCAL_ID] = 7;
            bagI[AsoK.I_RNG] = 12345;
            bagI[AsoK.I_FOLLOW_SHARED] = 1;
            bagI[AsoK.I_LIST_INDEX] = -1;
            bagI[AsoK.I_TRACK_INDEX] = -1;
            bagI[AsoK.I_HIST_CURSOR] = -1;
            bagI[AsoK.I_ROLE] = AsoK.R_VIEWER;
            bagI[AsoK.I_OWNER_ID] = 2;
            bagI[AsoK.I_KNOWN_AUTH_ID] = 2;
            bagI[AsoK.I_KNOWN_AUTH_SEQ] = 0x00200900;
            bagI[AsoK.I_ATTEMPT] = 1;
            // ApplyCore has run before any load, so AsoSync must not initialise its slots again.
            bagI[AsoK.I_SYNC_INIT] = 1;
            bagD[AsoK.D_SPEED] = 1.0;
            bagD[AsoK.D_NOW_LOCAL] = 100.0;
            bagD[AsoK.D_NOW_SERVER] = 5000.0;
            bagD[AsoK.D_ANCHOR_SERVER] = 5000.0;
            bagD[AsoK.D_TOL] = AsoK.DEF_TOL_AVPRO;
            bagD[AsoK.D_DUR_AT_READY] = AsoK.NO_TIME;
            for (int t = AsoK.D_BUFFER_SINCE; t <= AsoK.D_ENDED_AT; t++) bagD[t] = AsoK.NO_TIME;
            return bag;
        }

        // The state ApplyCore leaves at the load gate.
        private static object[] Applied(string main, string alt, int flags)
        {
            object[] bag = NewBag();
            int[] bagI = I(bag);
            bagI[AsoK.I_MEDIA_ID] = MEDIA;
            bagI[AsoK.I_PHASE] = AsoK.PHASE_PLAYING;
            bagI[AsoK.I_DISC_SEQ] = DISC;
            bagI[AsoK.I_FLAGS] = flags;
            bagI[AsoK.I_AUTH_ID] = 2;
            bagI[AsoK.I_AUTH_SEQ] = 0x00200900;
            ((VRCUrl[])bag[AsoK.BAG_U])[AsoK.U_MAIN] = new VRCUrl(main);
            ((VRCUrl[])bag[AsoK.BAG_U])[AsoK.U_ALT] = alt == null ? VRCUrl.Empty : new VRCUrl(alt);
            Remember(bag);
            return bag;
        }

        private static object[] Applied()
        {
            return Applied(MAIN, null, 0);
        }

        private static void Remember(object[] bag)
        {
            int[] bagI = I(bag);
            string[] bagS = (string[])bag[AsoK.BAG_S];
            VRCUrl[] bagU = (VRCUrl[])bag[AsoK.BAG_U];
            bagS[AsoK.S_APPLIED_MAIN] = bagU[AsoK.U_MAIN].Get();
            bagS[AsoK.S_APPLIED_ALT] = bagU[AsoK.U_ALT].Get();
            bagI[AsoK.I_APPLIED_HINTS] = bagI[AsoK.I_FLAGS] & (AsoK.F_LIVE_HINT | AsoK.F_BACKEND_HINT_MASK);
            bagI[AsoK.I_APPLIED_MEDIA_ID] = bagI[AsoK.I_MEDIA_ID];
            bagI[AsoK.I_APPLIED_DISC_SEQ] = bagI[AsoK.I_DISC_SEQ];
        }

        private static object[] Waiting(string main, string alt, int flags)
        {
            object[] bag = Applied(main, alt, flags);
            AsoLoad.BeginLoad(bag);
            Assert.AreEqual(AsoK.L_WAIT_SLOT, I(bag)[AsoK.I_LOCAL]);
            return bag;
        }

        private static object[] Loading(string main, string alt, int flags)
        {
            object[] bag = Waiting(main, alt, flags);
            Grant(bag);
            Assert.AreEqual(AsoK.L_LOADING, I(bag)[AsoK.I_LOCAL]);
            return bag;
        }

        private static object[] Loading()
        {
            return Loading(MAIN, null, 0);
        }

        private static object[] Held(int local, int flags)
        {
            object[] bag = Loading(MAIN, null, flags);
            Ready(bag, 0.0, 600.0);
            I(bag)[AsoK.I_LOCAL] = local;
            Clear(bag);
            return bag;
        }

        private static void Grant(object[] bag)
        {
            AsoLoad.OnSlotGranted(bag, I(bag)[AsoK.I_ACTIVE_BACKEND]);
        }

        private static void Ready(object[] bag, double pos, double dur)
        {
            D(bag)[AsoK.D_SAMPLE_POS] = pos;
            D(bag)[AsoK.D_SAMPLE_DUR] = dur;
            I(bag)[AsoK.I_SAMPLE_FLAGS] = AsoK.SAMPLE_READY | AsoK.SAMPLE_SETTLED;
            AsoLoad.OnBackendReady(bag, I(bag)[AsoK.I_LOAD_SERIAL], 1920, 1080);
        }

        private static void At(object[] bag, double now)
        {
            D(bag)[AsoK.D_NOW_SERVER] += now - D(bag)[AsoK.D_NOW_LOCAL];
            D(bag)[AsoK.D_NOW_LOCAL] = now;
        }

        private static void Clear(object[] bag)
        {
            I(bag)[AsoK.I_CMD_COUNT] = 0;
        }

        private static int Find(object[] bag, int code, int i0, int i1, int i2, int from)
        {
            int[] cmd = (int[])bag[AsoK.BAG_CMD_I];
            for (int n = from; n < I(bag)[AsoK.I_CMD_COUNT]; n++)
            {
                if (cmd[n * 4] != code) continue;
                if (i0 != ANY && cmd[n * 4 + 1] != i0) continue;
                if (i1 != ANY && cmd[n * 4 + 2] != i1) continue;
                if (i2 != ANY && cmd[n * 4 + 3] != i2) continue;
                return n;
            }
            return -1;
        }

        private static int Count(object[] bag, int code)
        {
            int count = 0;
            for (int n = Find(bag, code, ANY, ANY, ANY, 0); n >= 0; n = Find(bag, code, ANY, ANY, ANY, n + 1)) count++;
            return count;
        }

        private static double Value(object[] bag, int index)
        {
            return ((double[])bag[AsoK.BAG_CMD_D])[index];
        }

        private static int Emitted(object[] bag, int code, int i0 = ANY, int i1 = ANY, int i2 = ANY)
        {
            int index = Find(bag, code, i0, i1, i2, 0);
            Assert.GreaterOrEqual(index, 0, "command " + code + " (" + i0 + ", " + i1 + ", " + i2 + ") was not emitted");
            return index;
        }

        private static void NotEmitted(object[] bag, int code, int i0 = ANY)
        {
            Assert.AreEqual(-1, Find(bag, code, i0, ANY, ANY, 0), "command " + code + " was emitted");
        }

        private static void InOrder(object[] bag, params int[] codes)
        {
            int from = 0;
            foreach (int code in codes)
            {
                int index = Find(bag, code, ANY, ANY, ANY, from);
                Assert.GreaterOrEqual(index, 0, "command " + code + " is missing or out of order");
                from = index + 1;
            }
        }

        private static void AssertReport(object[] bag, int media, int state, int value)
        {
            Assert.AreEqual(state, I(bag)[AsoK.I_REPORT_STATE], "report state");
            Assert.AreEqual(value, I(bag)[AsoK.I_REPORT_VALUE], "report value");
            Assert.AreEqual(media, I(bag)[AsoK.I_REPORT_MEDIA_ID], "report media");
        }

        private static int Repeat(int mode)
        {
            return mode << AsoK.F_REPEAT_SHIFT;
        }

        [Test]
        public void SourceChanged_ZeroedBagWithoutMedia_IsFalse()
        {
            object[] bag = NewBag();
            Assert.IsFalse(AsoLoad.SourceChanged(bag));
            ((string[])bag[AsoK.BAG_S])[AsoK.S_APPLIED_MAIN] = null;
            ((string[])bag[AsoK.BAG_S])[AsoK.S_APPLIED_ALT] = null;
            ((VRCUrl[])bag[AsoK.BAG_U])[AsoK.U_MAIN] = null;
            ((VRCUrl[])bag[AsoK.BAG_U])[AsoK.U_ALT] = new VRCUrl(null);
            Assert.IsFalse(AsoLoad.SourceChanged(bag));
        }

        [TestCase("https://example.com/other.mp4", ALT, 0, true, Description = "main URL text")]
        [TestCase(MAIN, "https://example.com/other.mp4", 0, true, Description = "alternate URL text")]
        [TestCase(MAIN, "", 0, true, Description = "alternate URL removed")]
        [TestCase(MAIN + " ", ALT, 0, true, Description = "texts are compared exactly")]
        [TestCase(MAIN, ALT, AsoK.F_LIVE_HINT, true, Description = "live hint")]
        [TestCase(MAIN, ALT, AsoK.BACKEND_UNITY << AsoK.F_BACKEND_HINT_SHIFT, true, Description = "backend hint")]
        [TestCase(MAIN, ALT, AsoK.BACKEND_AVPRO << AsoK.F_BACKEND_HINT_SHIFT, true, Description = "backend hint")]
        [TestCase(MAIN, ALT, 0, false, Description = "nothing")]
        [TestCase(MAIN, ALT, AsoK.F_PAUSED | AsoK.F_LOCKED | AsoK.F_SHUFFLE | AsoK.F_REPEAT_MASK | AsoK.F_START_PENDING | AsoK.F_BOOTED, false, Description = "flags that are not hints")]
        [TestCase(MAIN, ALT, AsoK.F_STEREO_MASK | AsoK.F_STEREO_FULL | AsoK.F_PROJECTION_MASK, false, Description = "video mode")]
        public void SourceChanged_ComparesUrlTextsAndHints(string main, string alt, int flags, bool expected)
        {
            object[] bag = Applied(MAIN, ALT, 0);
            ((VRCUrl[])bag[AsoK.BAG_U])[AsoK.U_MAIN] = new VRCUrl(main);
            ((VRCUrl[])bag[AsoK.BAG_U])[AsoK.U_ALT] = new VRCUrl(alt);
            I(bag)[AsoK.I_FLAGS] = flags;
            Assert.AreEqual(expected, AsoLoad.SourceChanged(bag));
        }

        [Test]
        public void SourceChanged_B7_D18_NewMediaIdForTheSameSource_IsNoSourceChange()
        {
            object[] bag = Applied(MAIN, ALT, AsoK.F_LIVE_HINT);
            I(bag)[AsoK.I_MEDIA_ID] = MEDIA + 1;
            I(bag)[AsoK.I_DISC_SEQ] = DISC + 1;
            I(bag)[AsoK.I_RELOAD_SEQ] = 99;
            Assert.IsFalse(AsoLoad.SourceChanged(bag));
        }

        [Test]
        public void SourceChanged_B5b_SameMediaIdForAnotherUrl_IsASourceChange()
        {
            object[] bag = Applied(MAIN, null, 0);
            ((VRCUrl[])bag[AsoK.BAG_U])[AsoK.U_MAIN] = new VRCUrl("https://example.com/b.mp4");
            Assert.AreEqual(I(bag)[AsoK.I_APPLIED_MEDIA_ID], I(bag)[AsoK.I_MEDIA_ID]);
            Assert.IsTrue(AsoLoad.SourceChanged(bag));
        }

        [Test]
        public void InvalidateLoad_StopsTheBackendChangesTheSerialAndCancelsTheRequest()
        {
            object[] bag = Loading();
            int serial = I(bag)[AsoK.I_LOAD_SERIAL];
            int backend = I(bag)[AsoK.I_ACTIVE_BACKEND];
            Clear(bag);
            AsoLoad.InvalidateLoad(bag);
            Assert.AreNotEqual(serial, I(bag)[AsoK.I_LOAD_SERIAL]);
            Assert.AreEqual(0, I(bag)[AsoK.I_LOAD_MEDIA_ID]);
            Assert.AreEqual(AsoK.L_LOADING, I(bag)[AsoK.I_LOCAL], "the caller decides the local state");
            Emitted(bag, AsoK.CMD_BACKEND_STOP);
            Emitted(bag, AsoK.CMD_LOAD_CANCEL, backend);
        }

        [TestCase(0, 1)]
        [TestCase(41, 42)]
        [TestCase(-5, -4)]
        [TestCase(-1, 0, Description = "only reachable from a negative serial, which no load produces")]
        [TestCase(int.MaxValue, 1)]
        public void InvalidateLoad_SerialNeverWrapsOntoTheDisarmedSerial(int serial, int expected)
        {
            object[] bag = NewBag();
            I(bag)[AsoK.I_LOAD_SERIAL] = serial;
            AsoLoad.InvalidateLoad(bag);
            Assert.AreEqual(expected, I(bag)[AsoK.I_LOAD_SERIAL]);
        }

        [Test]
        public void BeginLoad_A7_AsksTheSchedulerAndReportsTrying()
        {
            object[] bag = Applied();
            At(bag, 123.0);
            AsoLoad.BeginLoad(bag);
            int[] bagI = I(bag);
            Assert.AreEqual(AsoK.L_WAIT_SLOT, bagI[AsoK.I_LOCAL]);
            Assert.AreEqual(123.0, D(bag)[AsoK.D_WAIT_SLOT_SINCE]);
            Assert.AreEqual(AsoK.PRIO_ACTIVE, bagI[AsoK.I_WAIT_PRIO]);
            Assert.AreEqual(0, bagI[AsoK.I_WAIT_FLAGS]);
            Assert.AreEqual(AsoK.U_MAIN, bagI[AsoK.I_PICKED_URL_SLOT]);
            Assert.AreEqual(bagI[AsoK.I_PICKED_BACKEND], bagI[AsoK.I_ACTIVE_BACKEND]);
            Assert.IsTrue(bagI[AsoK.I_ACTIVE_BACKEND] == AsoK.BACKEND_UNITY || bagI[AsoK.I_ACTIVE_BACKEND] == AsoK.BACKEND_AVPRO);
            Assert.AreEqual(AsoUrl.Hash(MAIN), bagI[AsoK.I_URL_HASH]);
            Assert.AreEqual(0, bagI[AsoK.I_LOAD_MEDIA_ID], "no load was issued yet");
            Assert.AreEqual(AsoK.FAIL_NONE, bagI[AsoK.I_LOCAL_FAIL_CLASS]);
            Assert.AreEqual(AsoK.OUT_LOADING, bagI[AsoK.I_OUT_STATE]);
            AssertReport(bag, MEDIA, AsoK.REP_TRYING, 0);
            Assert.AreEqual(DISC, bagI[AsoK.I_REPORT_DISC]);

            Emitted(bag, AsoK.CMD_BACKEND_SELECT, bagI[AsoK.I_ACTIVE_BACKEND]);
            int request = Emitted(bag, AsoK.CMD_LOAD_REQUEST, AsoK.PRIO_ACTIVE, 0, bagI[AsoK.I_ACTIVE_BACKEND]);
            Assert.AreEqual(0.0, Value(bag, request), "the scheduler debounces; the kernel asks at once");
            Emitted(bag, AsoK.CMD_SEND_REPORT);
            Emitted(bag, AsoK.CMD_OUTPUT_STATE, AsoK.OUT_LOADING, 0);
            Emitted(bag, AsoK.CMD_LOCAL_STATE, AsoK.L_WAIT_SLOT, AsoK.FAIL_NONE);
            Emitted(bag, AsoK.CMD_RAISE, AsoK.RAISE_LOCAL_STATE_CHANGED, AsoK.L_WAIT_SLOT);
            NotEmitted(bag, AsoK.CMD_BACKEND_LOAD);
            Assert.AreEqual(1, Count(bag, AsoK.CMD_LOAD_REQUEST));
        }

        [Test]
        public void BeginLoad_EmptyUrl_StopsWithoutSpendingASlot()
        {
            object[] bag = Applied("", null, 0);
            AsoLoad.BeginLoad(bag);
            Assert.AreEqual(AsoK.L_STOPPED, I(bag)[AsoK.I_LOCAL]);
            Assert.AreEqual(AsoK.FAIL_INVALID, I(bag)[AsoK.I_LOCAL_FAIL_CLASS]);
            Assert.AreEqual(AsoK.OUT_ERROR, I(bag)[AsoK.I_OUT_STATE]);
            AssertReport(bag, MEDIA, AsoK.REP_FAILED, AsoK.FAIL_INVALID);
            NotEmitted(bag, AsoK.CMD_LOAD_REQUEST);
            Emitted(bag, AsoK.CMD_LOCAL_STATE, AsoK.L_STOPPED, AsoK.FAIL_INVALID);
            Emitted(bag, AsoK.CMD_RAISE, AsoK.RAISE_ERROR, AsoK.FAIL_INVALID);
        }

        [Test]
        public void BeginLoad_KnownDeadUrl_ReportsTheFailureAtOnceWithoutALoad()
        {
            object[] bag = Applied();
            AsoRetry.RememberDead(bag, AsoUrl.Hash(MAIN));
            AsoLoad.BeginLoad(bag);
            Assert.AreEqual(AsoK.L_STOPPED, I(bag)[AsoK.I_LOCAL]);
            Assert.AreEqual(AsoK.FAIL_KNOWN_DEAD, I(bag)[AsoK.I_LOCAL_FAIL_CLASS]);
            AssertReport(bag, MEDIA, AsoK.REP_FAILED, AsoK.FAIL_KNOWN_DEAD);
            NotEmitted(bag, AsoK.CMD_LOAD_REQUEST);

            At(bag, 100.0 + AsoRetry.DEAD_SECONDS);
            I(bag)[AsoK.I_LOCAL] = AsoK.L_NONE;
            AsoLoad.BeginLoad(bag);
            Assert.AreEqual(AsoK.L_WAIT_SLOT, I(bag)[AsoK.I_LOCAL], "ten minutes later the URL gets another chance");
        }

        [Test]
        public void BeginLoad_WithoutAlternate_NeverPicksTheAlternateSlot()
        {
            object[] bag = Applied(MAIN, null, 0);
            I(bag)[AsoK.I_URL_CHOICE] = AsoK.URL_ALT;
            I(bag)[AsoK.I_PLATFORM] = AsoK.PLATFORM_ANDROID;
            AsoLoad.BeginLoad(bag);
            Assert.AreEqual(AsoK.U_MAIN, I(bag)[AsoK.I_PICKED_URL_SLOT]);
            Assert.AreEqual(AsoK.U_MAIN, I(bag)[AsoK.I_RETRY_URL_SLOT]);
        }

        [Test]
        public void BeginLoad_ViewerChoosesTheAlternate_LoadsAndHashesIt()
        {
            object[] bag = Applied(MAIN, ALT, 0);
            I(bag)[AsoK.I_URL_CHOICE] = AsoK.URL_ALT;
            AsoLoad.BeginLoad(bag);
            Assert.AreEqual(AsoK.U_ALT, I(bag)[AsoK.I_PICKED_URL_SLOT]);
            Assert.AreEqual(AsoUrl.Hash(ALT), I(bag)[AsoK.I_URL_HASH]);
            Clear(bag);
            Grant(bag);
            Emitted(bag, AsoK.CMD_BACKEND_LOAD, AsoK.U_ALT, I(bag)[AsoK.I_LOAD_SERIAL]);
        }

        [TestCase(0, 1, AsoK.BACKEND_UNITY, Description = "AVPro does not play in the editor")]
        [TestCase(1 << AsoK.BACKEND_UNITY, 0, AsoK.BACKEND_UNITY, Description = "a player without an AVPro backend")]
        [TestCase(1 << AsoK.BACKEND_AVPRO, 0, AsoK.BACKEND_AVPRO, Description = "a player without a Unity backend")]
        public void BeginLoad_PicksABackendThatExistsAndCanPlay(int backendMask, int inEditor, int expected)
        {
            object[] bag = Applied();
            I(bag)[AsoK.I_BACKEND_MASK] = backendMask;
            I(bag)[AsoK.I_IN_EDITOR] = inEditor;
            AsoLoad.BeginLoad(bag);
            Assert.AreEqual(expected, I(bag)[AsoK.I_ACTIVE_BACKEND]);
            Assert.AreEqual(expected, I(bag)[AsoK.I_PICKED_BACKEND]);
        }

        [Test]
        public void BeginLoad_ForgetsTheDurationOfThePreviousMedia()
        {
            object[] bag = Held(AsoK.L_PLAYING, 0);
            Assert.AreEqual(600.0, D(bag)[AsoK.D_LOCAL_DURATION]);
            I(bag)[AsoK.I_LOCAL] = AsoK.L_NONE;
            AsoLoad.BeginLoad(bag);
            Assert.AreEqual(0.0, D(bag)[AsoK.D_LOCAL_DURATION]);
            Assert.AreEqual(AsoK.NO_TIME, D(bag)[AsoK.D_DUR_AT_READY]);
        }

        [TestCase(AsoK.L_NONE)]
        [TestCase(AsoK.L_LOADING)]
        [TestCase(AsoK.L_HOLD)]
        [TestCase(AsoK.L_PLAYING)]
        [TestCase(AsoK.L_ENDED)]
        [TestCase(AsoK.L_RETRY_WAIT)]
        [TestCase(AsoK.L_STOPPED)]
        public void SlotGranted_I6_WhenNoSlotIsAwaited_DeclinesAndIssuesNoLoad(int local)
        {
            object[] bag = Waiting(MAIN, null, 0);
            int[] bagI = I(bag);
            int serial = bagI[AsoK.I_LOAD_SERIAL];
            bagI[AsoK.I_LOCAL] = local;
            Clear(bag);
            Grant(bag);
            Assert.AreEqual(local, bagI[AsoK.I_LOCAL]);
            Assert.AreEqual(serial, bagI[AsoK.I_LOAD_SERIAL]);
            Assert.AreEqual(0, bagI[AsoK.I_LOAD_MEDIA_ID]);
            Emitted(bag, AsoK.CMD_SLOT_RESULT, bagI[AsoK.I_ACTIVE_BACKEND], AsoK.SLOT_DECLINED);
            NotEmitted(bag, AsoK.CMD_BACKEND_LOAD);
            Assert.AreEqual(1, I(bag)[AsoK.I_CMD_COUNT]);
        }

        [Test]
        public void SlotGranted_ForABackendThatIsNoLongerSelected_Declines()
        {
            object[] bag = Waiting(MAIN, null, 0);
            int other = I(bag)[AsoK.I_ACTIVE_BACKEND] == AsoK.BACKEND_UNITY ? AsoK.BACKEND_AVPRO : AsoK.BACKEND_UNITY;
            Clear(bag);
            AsoLoad.OnSlotGranted(bag, other);
            Assert.AreEqual(AsoK.L_WAIT_SLOT, I(bag)[AsoK.I_LOCAL]);
            Emitted(bag, AsoK.CMD_SLOT_RESULT, other, AsoK.SLOT_DECLINED);
            NotEmitted(bag, AsoK.CMD_BACKEND_LOAD);
        }

        [Test]
        public void SlotGranted_V07_SpeedAndLoopFlagReachTheBackendBeforeTheLoad()
        {
            object[] bag = Waiting(MAIN, null, 0);
            int[] bagI = I(bag);
            D(bag)[AsoK.D_SPEED] = 1.5;
            bagI[AsoK.I_VARIANT_PENDING] = 1;
            int serial = bagI[AsoK.I_LOAD_SERIAL];
            At(bag, 105.25);
            Clear(bag);
            Grant(bag);

            Assert.AreEqual(AsoK.L_LOADING, bagI[AsoK.I_LOCAL]);
            Assert.AreNotEqual(serial, bagI[AsoK.I_LOAD_SERIAL]);
            Assert.AreNotEqual(0, bagI[AsoK.I_LOAD_SERIAL]);
            Assert.AreEqual(MEDIA, bagI[AsoK.I_LOAD_MEDIA_ID]);
            Assert.AreEqual(1.5, D(bag)[AsoK.D_LOADED_SPEED]);
            Assert.AreEqual(105.25, D(bag)[AsoK.D_LOAD_ISSUED_AT]);
            Assert.AreEqual(0, bagI[AsoK.I_VARIANT_PENDING], "this load opens with the variant that was waiting");
            Assert.AreEqual(AsoK.OUT_LOADING, bagI[AsoK.I_OUT_STATE]);

            InOrder(bag, AsoK.CMD_BACKEND_SPEED, AsoK.CMD_BACKEND_LOAD);
            InOrder(bag, AsoK.CMD_BACKEND_LOOP, AsoK.CMD_BACKEND_LOAD);
            int speed = Emitted(bag, AsoK.CMD_BACKEND_SPEED);
            Assert.AreEqual(1.5, Value(bag, speed));
            Emitted(bag, AsoK.CMD_BACKEND_LOOP, 0);
            Emitted(bag, AsoK.CMD_BACKEND_LOAD, AsoK.U_MAIN, bagI[AsoK.I_LOAD_SERIAL]);
            Emitted(bag, AsoK.CMD_LOCAL_STATE, AsoK.L_LOADING);
            Emitted(bag, AsoK.CMD_OUTPUT_STATE, AsoK.OUT_LOADING);
            Emitted(bag, AsoK.CMD_RAISE, AsoK.RAISE_LOADING);
            NotEmitted(bag, AsoK.CMD_SLOT_RESULT);
        }

        [TestCase(0, 0.0, 0, 1.5, 1.5)]
        [TestCase(0, 0.0, 0, 0.25, 0.25)]
        [TestCase(0, 0.0, 0, 2.0, 2.0)]
        [TestCase(0, 600.0, 0, 1.5, 1.5)]
        [TestCase(AsoK.F_LIVE_HINT, 0.0, 0, 1.5, 1.0, Description = "live by hint")]
        [TestCase(0, -1.0, 0, 1.5, 1.0, Description = "live by shared duration")]
        [TestCase(0, 0.0, 1, 1.5, 1.0, Description = "live by this client's observation on an earlier load of the source")]
        [TestCase(0, 0.0, 0, 0.0, 1.0, Description = "a core that was never applied has speed 0")]
        [TestCase(0, 0.0, 0, -2.0, 1.0)]
        [TestCase(0, 0.0, 0, double.NaN, 1.0)]
        public void SlotGranted_LoadedSpeed(int flags, double duration, int localLive, double speed, double expected)
        {
            object[] bag = Waiting(MAIN, null, flags);
            D(bag)[AsoK.D_DURATION] = duration;
            D(bag)[AsoK.D_SPEED] = speed;
            I(bag)[AsoK.I_LOCAL_LIVE] = localLive;
            Clear(bag);
            Grant(bag);
            Assert.AreEqual(expected, D(bag)[AsoK.D_LOADED_SPEED]);
            int index = Emitted(bag, AsoK.CMD_BACKEND_SPEED);
            Assert.AreEqual(expected, Value(bag, index));
        }

        [TestCase(AsoK.REPEAT_ONE, 0, 1)]
        [TestCase(AsoK.REPEAT_ONE, AsoK.F_LIVE_HINT, 0)]
        [TestCase(AsoK.REPEAT_ALL, 0, 0)]
        [TestCase(AsoK.REPEAT_NONE, 0, 0)]
        public void SlotGranted_V07_NativeLoopFlagUnlessLiveByHint(int repeat, int flags, int expected)
        {
            object[] bag = Waiting(MAIN, null, flags | Repeat(repeat));
            D(bag)[AsoK.D_DURATION] = flags == 0 ? 600.0 : -1.0;
            Clear(bag);
            Grant(bag);
            Emitted(bag, AsoK.CMD_BACKEND_LOOP, expected);
        }

        [Test]
        public void BackendReady_LatchesTheSampleReportsTheSlotAndAppliesTheAnchor()
        {
            object[] bag = Loading();
            int[] bagI = I(bag);
            double[] bagD = D(bag);
            bagI[AsoK.I_SPEED_RELOAD_PENDING] = 1;
            bagI[AsoK.I_LOCAL_FAIL_CLASS] = AsoK.FAIL_PLAYER;
            bagD[AsoK.D_HEALTHY_SINCE] = 50.0;
            At(bag, 109.0);
            Clear(bag);
            Ready(bag, 0.04, 600.0);

            int local = bagI[AsoK.I_LOCAL];
            Assert.IsTrue(local == AsoK.L_HOLD || local == AsoK.L_PLAYING || local == AsoK.L_ENDED, "local " + local);
            Assert.AreEqual(0.04, bagD[AsoK.D_POS_AT_READY]);
            Assert.AreEqual(600.0, bagD[AsoK.D_DUR_AT_READY]);
            Assert.AreEqual(600.0, bagD[AsoK.D_LOCAL_DURATION]);
            Assert.AreEqual(109.0, bagD[AsoK.D_PLAY_STARTED_AT]);
            Assert.AreEqual(0, bagI[AsoK.I_SPEED_RELOAD_PENDING]);
            Assert.AreEqual(AsoK.FAIL_NONE, bagI[AsoK.I_LOCAL_FAIL_CLASS]);
            Assert.AreEqual(MEDIA, bagI[AsoK.I_LOAD_MEDIA_ID]);
            Assert.AreEqual(local == AsoK.L_PLAYING ? AsoK.OUT_PLAYING : AsoK.OUT_PAUSED, bagI[AsoK.I_OUT_STATE]);

            Emitted(bag, AsoK.CMD_SLOT_RESULT, bagI[AsoK.I_ACTIVE_BACKEND], AsoK.SLOT_READY);
            Emitted(bag, AsoK.CMD_LOCAL_STATE, AsoK.L_HOLD, AsoK.FAIL_NONE);
            Emitted(bag, AsoK.CMD_OUTPUT_STATE, bagI[AsoK.I_OUT_STATE], local == AsoK.L_PLAYING ? 1 : 0);
            InOrder(bag, AsoK.CMD_SLOT_RESULT, AsoK.CMD_OUTPUT_STATE, AsoK.CMD_RAISE);
            Assert.GreaterOrEqual(Find(bag, AsoK.CMD_RAISE, AsoK.RAISE_READY, ANY, ANY, 0), 0);
        }

        [TestCase(0)]
        [TestCase(AsoK.F_PAUSED)]
        public void BackendReady_OfALiveStreamThatWasPaused_IsAtTheLiveEdgeAndIsNotLoadedAgain(int paused)
        {
            object[] bag = Loading("https://example.com/stream", null, AsoK.F_LIVE_HINT | paused);
            int[] bagI = I(bag);
            bagI[AsoK.I_LIVE_PAUSED] = 1;
            int serial = bagI[AsoK.I_LOAD_SERIAL];
            Clear(bag);
            Ready(bag, 0.0, double.PositiveInfinity);

            Assert.AreEqual(serial, bagI[AsoK.I_LOAD_SERIAL], "the load that became ready stands");
            Assert.AreEqual(MEDIA, bagI[AsoK.I_LOAD_MEDIA_ID]);
            int local = bagI[AsoK.I_LOCAL];
            Assert.IsTrue(local == AsoK.L_HOLD || local == AsoK.L_PLAYING, "local " + local);
            Assert.AreEqual(local == AsoK.L_PLAYING ? AsoK.OUT_PLAYING : AsoK.OUT_PAUSED, bagI[AsoK.I_OUT_STATE]);
            if (paused == 0) Assert.AreEqual(0, bagI[AsoK.I_LIVE_PAUSED]);
            Assert.AreEqual(paused == 0 ? AsoK.L_PLAYING : AsoK.L_HOLD, local);
            Assert.AreEqual(paused == 0 ? 0 : 1, bagI[AsoK.I_LIVE_PAUSED], "a pause that still holds is noted again");
            Emitted(bag, AsoK.CMD_RAISE, AsoK.RAISE_READY);
            NotEmitted(bag, AsoK.CMD_LOAD_REQUEST);
            NotEmitted(bag, AsoK.CMD_BACKEND_STOP);
        }

        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        [TestCase(0.0)]
        [TestCase(-1.0)]
        public void BackendReady_V06_WithoutAUsableDuration_LeavesTheLatchOpenForALaterSample(double sampleDur)
        {
            object[] bag = Loading();
            D(bag)[AsoK.D_DUR_AT_READY] = 480.0;
            D(bag)[AsoK.D_LOCAL_DURATION] = 480.0;
            Ready(bag, 0.0, sampleDur);
            Assert.AreEqual(AsoK.NO_TIME, D(bag)[AsoK.D_DUR_AT_READY], "the value of the previous load is gone");
            Assert.AreEqual(0.0, D(bag)[AsoK.D_LOCAL_DURATION]);

            D(bag)[AsoK.D_SAMPLE_DUR] = 300.0;
            AsoLoad.LatchDuration(bag);
            Assert.AreEqual(300.0, D(bag)[AsoK.D_DUR_AT_READY]);
            Assert.AreEqual(300.0, D(bag)[AsoK.D_LOCAL_DURATION]);
        }

        [TestCase(double.NaN)]
        [TestCase(double.NegativeInfinity)]
        public void BackendReady_I23_PositionSampleThatIsNotFinite_IsZero(double samplePos)
        {
            object[] bag = Loading();
            Ready(bag, samplePos, 600.0);
            Assert.AreEqual(0.0, D(bag)[AsoK.D_POS_AT_READY]);
        }

        [TestCase(AsoK.L_NONE)]
        [TestCase(AsoK.L_WAIT_SLOT)]
        [TestCase(AsoK.L_HOLD)]
        [TestCase(AsoK.L_PLAYING)]
        [TestCase(AsoK.L_ENDED)]
        [TestCase(AsoK.L_RETRY_WAIT)]
        [TestCase(AsoK.L_STOPPED)]
        public void BackendReady_B4_OutsideLoading_IsIgnored(int local)
        {
            object[] bag = Loading();
            I(bag)[AsoK.I_LOCAL] = local;
            D(bag)[AsoK.D_POS_AT_READY] = 3.0;
            Clear(bag);
            D(bag)[AsoK.D_SAMPLE_POS] = 9.0;
            D(bag)[AsoK.D_SAMPLE_DUR] = 600.0;
            AsoLoad.OnBackendReady(bag, I(bag)[AsoK.I_LOAD_SERIAL], 16, 9);
            Assert.AreEqual(local, I(bag)[AsoK.I_LOCAL]);
            Assert.AreEqual(3.0, D(bag)[AsoK.D_POS_AT_READY]);
            Assert.AreEqual(0, I(bag)[AsoK.I_CMD_COUNT]);
        }

        [TestCase(-1)]
        [TestCase(1)]
        [TestCase(-1000)]
        public void BackendEvents_B4_I15_WithAnotherSerial_AreIgnored(int offset)
        {
            foreach (int local in new[] { AsoK.L_LOADING, AsoK.L_HOLD, AsoK.L_PLAYING })
            {
                object[] bag = Loading();
                int[] bagI = I(bag);
                if (local != AsoK.L_LOADING)
                {
                    Ready(bag, 0.0, 600.0);
                    bagI[AsoK.I_LOCAL] = local;
                }
                int stale = bagI[AsoK.I_LOAD_SERIAL] + offset;
                int reportState = bagI[AsoK.I_REPORT_STATE];
                Clear(bag);
                AsoLoad.OnBackendReady(bag, stale, 16, 9);
                AsoLoad.OnBackendError(bag, stale, 3);
                AsoLoad.OnBackendEnd(bag, stale);
                AsoLoad.OnBackendReady(bag, 0, 16, 9);
                AsoLoad.OnBackendError(bag, 0, 3);
                AsoLoad.OnBackendEnd(bag, 0);
                Assert.AreEqual(local, bagI[AsoK.I_LOCAL]);
                Assert.AreEqual(stale - offset, bagI[AsoK.I_LOAD_SERIAL]);
                Assert.AreEqual(reportState, bagI[AsoK.I_REPORT_STATE]);
                Assert.AreEqual(1, bagI[AsoK.I_ATTEMPT]);
                Assert.AreEqual(0, bagI[AsoK.I_CMD_COUNT]);
            }
        }

        [Test]
        public void Scenario_B4_I15_MediaChangesWhileALoadIsInFlight_TheOldEventsHaveNoEffect()
        {
            object[] bag = Loading();
            int[] bagI = I(bag);
            int serialA = bagI[AsoK.I_LOAD_SERIAL];

            ((VRCUrl[])bag[AsoK.BAG_U])[AsoK.U_MAIN] = new VRCUrl("https://example.com/b.mp4");
            bagI[AsoK.I_MEDIA_ID] = MEDIA + 1;
            Assert.IsTrue(AsoLoad.SourceChanged(bag));
            AsoLoad.InvalidateLoad(bag);
            bagI[AsoK.I_REPORT_STATE] = AsoK.REP_NONE;
            Remember(bag);
            bagI[AsoK.I_LOCAL] = AsoK.L_NONE;
            AsoLoad.BeginLoad(bag);
            Assert.AreNotEqual(serialA, bagI[AsoK.I_LOAD_SERIAL]);
            int serialB = bagI[AsoK.I_LOAD_SERIAL];
            Clear(bag);

            D(bag)[AsoK.D_SAMPLE_DUR] = 600.0;
            AsoLoad.OnBackendReady(bag, serialA, 16, 9);
            AsoLoad.OnBackendError(bag, serialA, 3);
            AsoLoad.OnBackendEnd(bag, serialA);
            AsoLoad.OnBackendReady(bag, serialB, 16, 9);
            AsoLoad.OnBackendError(bag, serialB, 3);
            AsoLoad.OnBackendEnd(bag, serialB);

            Assert.AreEqual(AsoK.L_WAIT_SLOT, bagI[AsoK.I_LOCAL], "the slot for B is still to come");
            Assert.AreEqual(serialB, bagI[AsoK.I_LOAD_SERIAL]);
            AssertReport(bag, MEDIA + 1, AsoK.REP_TRYING, 0);
            Assert.AreEqual(0, bagI[AsoK.I_CMD_COUNT]);

            Grant(bag);
            Assert.AreEqual(MEDIA + 1, bagI[AsoK.I_LOAD_MEDIA_ID]);
            AsoLoad.OnBackendEnd(bag, serialA);
            Assert.AreEqual(AsoK.L_LOADING, bagI[AsoK.I_LOCAL], "the end of A is not an end of B");
        }

        [TestCase(AsoK.L_LOADING, true)]
        [TestCase(AsoK.L_HOLD, true)]
        [TestCase(AsoK.L_PLAYING, true)]
        [TestCase(AsoK.L_NONE, false)]
        [TestCase(AsoK.L_WAIT_SLOT, false)]
        [TestCase(AsoK.L_RETRY_WAIT, false)]
        [TestCase(AsoK.L_STOPPED, false)]
        public void BackendError_IsAcceptedInLoadingHoldAndPlaying(int local, bool accepted)
        {
            object[] bag = Loading();
            int[] bagI = I(bag);
            bagI[AsoK.I_LOCAL] = local;
            int serial = bagI[AsoK.I_LOAD_SERIAL];
            AsoLoad.OnBackendError(bag, serial, 3);
            Assert.AreEqual(accepted ? AsoK.L_RETRY_WAIT : local, bagI[AsoK.I_LOCAL]);
            Assert.AreEqual(accepted, serial != bagI[AsoK.I_LOAD_SERIAL]);
            Assert.AreEqual(accepted ? AsoK.FAIL_PLAYER : AsoK.FAIL_NONE, bagI[AsoK.I_LOCAL_FAIL_CLASS]);
        }

        [TestCase(AsoK.L_NONE)]
        [TestCase(AsoK.L_WAIT_SLOT)]
        [TestCase(AsoK.L_LOADING)]
        [TestCase(AsoK.L_ENDED)]
        [TestCase(AsoK.L_RETRY_WAIT)]
        [TestCase(AsoK.L_STOPPED)]
        public void BackendEnd_OutsideHoldAndPlaying_IsIgnored(int local)
        {
            object[] bag = Held(local, 0);
            int reportState = I(bag)[AsoK.I_REPORT_STATE];
            AsoLoad.OnBackendEnd(bag, I(bag)[AsoK.I_LOAD_SERIAL]);
            Assert.AreEqual(local, I(bag)[AsoK.I_LOCAL]);
            Assert.AreEqual(reportState, I(bag)[AsoK.I_REPORT_STATE]);
            Assert.AreEqual(0, I(bag)[AsoK.I_CMD_COUNT]);
        }

        [TestCase(AsoK.L_HOLD)]
        [TestCase(AsoK.L_PLAYING)]
        public void BackendEnd_Following_IsAnEndVoteOnTheLastFrame(int local)
        {
            object[] bag = Held(local, 0);
            At(bag, 700.0);
            AsoLoad.OnBackendEnd(bag, I(bag)[AsoK.I_LOAD_SERIAL]);
            Assert.AreEqual(AsoK.L_ENDED, I(bag)[AsoK.I_LOCAL]);
            Assert.AreEqual(700.0, D(bag)[AsoK.D_ENDED_AT]);
            AssertReport(bag, MEDIA, AsoK.REP_ENDED, 600000);
            Assert.AreEqual(DISC, I(bag)[AsoK.I_REPORT_DISC]);
            Emitted(bag, AsoK.CMD_BACKEND_PAUSE);
            Emitted(bag, AsoK.CMD_LOCAL_STATE, AsoK.L_ENDED);
            Emitted(bag, AsoK.CMD_SEND_REPORT);
            NotEmitted(bag, AsoK.CMD_BACKEND_STOP);
        }

        [Test]
        public void BackendEnd_A10_LiveByHint_IsADisconnectNeverAnEnd()
        {
            object[] bag = Held(AsoK.L_PLAYING, AsoK.F_LIVE_HINT);
            int serial = I(bag)[AsoK.I_LOAD_SERIAL];
            AsoLoad.OnBackendEnd(bag, serial);
            Assert.AreEqual(AsoK.L_RETRY_WAIT, I(bag)[AsoK.I_LOCAL]);
            Assert.AreEqual(AsoK.FAIL_STREAM_END, I(bag)[AsoK.I_LOCAL_FAIL_CLASS]);
            Assert.AreNotEqual(serial, I(bag)[AsoK.I_LOAD_SERIAL]);
            AssertReport(bag, MEDIA, AsoK.REP_TRYING, 0);
            Emitted(bag, AsoK.CMD_BACKEND_STOP);
            NotEmitted(bag, AsoK.CMD_SLOT_RESULT);
        }

        [TestCase(double.PositiveInfinity, true)]
        [TestCase(double.NaN, true)]
        [TestCase(34.5, false, Description = "a file misread as a stream")]
        public void BackendEnd_OfAnObservedStream_IsADisconnectWhenThereIsNoPosition(double pos, bool disconnected)
        {
            object[] bag = Held(AsoK.L_PLAYING, 0);
            I(bag)[AsoK.I_ACTIVE_BACKEND] = AsoK.BACKEND_AVPRO;
            D(bag)[AsoK.D_SAMPLE_DUR] = double.PositiveInfinity;
            D(bag)[AsoK.D_SAMPLE_POS] = pos;
            AsoLoad.OnBackendEnd(bag, I(bag)[AsoK.I_LOAD_SERIAL]);
            Assert.AreEqual(disconnected ? AsoK.L_RETRY_WAIT : AsoK.L_ENDED, I(bag)[AsoK.I_LOCAL]);
            Assert.AreEqual(disconnected ? AsoK.FAIL_STREAM_END : AsoK.FAIL_NONE, I(bag)[AsoK.I_LOCAL_FAIL_CLASS]);
            Assert.AreEqual(disconnected ? AsoK.REP_TRYING : AsoK.REP_ENDED, I(bag)[AsoK.I_REPORT_STATE]);
        }

        [TestCase(AsoK.REPEAT_ONE, 0.0, 0.0, 1)]
        [TestCase(AsoK.REPEAT_ONE, 10.0, 600.0, 0)]
        [TestCase(AsoK.REPEAT_NONE, 0.0, 0.0, 0)]
        public void BackendEnd_InRepeatOne_TellsTheListenersOfThePass(int repeat, double abStart, double abEnd, int raised)
        {
            object[] bag = Held(AsoK.L_PLAYING, Repeat(repeat));
            D(bag)[AsoK.D_DURATION] = 600.0;
            D(bag)[AsoK.D_AB_START] = abStart;
            D(bag)[AsoK.D_AB_END] = abEnd;
            AsoLoad.OnBackendEnd(bag, I(bag)[AsoK.I_LOAD_SERIAL]);
            Assert.AreEqual(raised, Find(bag, AsoK.CMD_RAISE, AsoK.RAISE_LOOP, ANY, ANY, 0) >= 0 ? 1 : 0);
        }

        [TestCase(AsoK.REPEAT_ONE, 0.0, 0.0)]
        [TestCase(AsoK.REPEAT_NONE, 10.0, 40.0)]
        public void BackendEnd_V10_WhileALoopIsActive_IsNoEndVote(int repeat, double abStart, double abEnd)
        {
            object[] bag = Held(AsoK.L_PLAYING, Repeat(repeat));
            D(bag)[AsoK.D_DURATION] = 600.0;
            D(bag)[AsoK.D_AB_START] = abStart;
            D(bag)[AsoK.D_AB_END] = abEnd;
            int reportState = I(bag)[AsoK.I_REPORT_STATE];
            AsoLoad.OnBackendEnd(bag, I(bag)[AsoK.I_LOAD_SERIAL]);
            Assert.AreNotEqual(AsoK.REP_ENDED, I(bag)[AsoK.I_REPORT_STATE]);
            Assert.AreEqual(reportState, I(bag)[AsoK.I_REPORT_STATE], "a parked or restarted client keeps its report");
        }

        [Test]
        public void BackendEnd_V09_D29_NotFollowing_TheBackendEndCastsNoVote()
        {
            object[] bag = Held(AsoK.L_PLAYING, 0);
            I(bag)[AsoK.I_FOLLOW_SHARED] = 0;
            At(bag, 130.0);
            AsoLoad.OnBackendEnd(bag, I(bag)[AsoK.I_LOAD_SERIAL]);
            Assert.AreEqual(AsoK.L_ENDED, I(bag)[AsoK.I_LOCAL]);
            Assert.AreEqual(130.0, D(bag)[AsoK.D_ENDED_AT]);
            Assert.AreNotEqual(AsoK.REP_ENDED, I(bag)[AsoK.I_REPORT_STATE], "the shared clock is 30 s into a 600 s file");
            Emitted(bag, AsoK.CMD_BACKEND_PAUSE);
        }

        [Test]
        public void BackendEnd_NotFollowingInRepeatOne_StartsTheFileAgain()
        {
            object[] bag = Held(AsoK.L_PLAYING, Repeat(AsoK.REPEAT_ONE));
            D(bag)[AsoK.D_DURATION] = 600.0;
            I(bag)[AsoK.I_FOLLOW_SHARED] = 0;
            AsoLoad.OnBackendEnd(bag, I(bag)[AsoK.I_LOAD_SERIAL]);
            Assert.AreEqual(AsoK.L_PLAYING, I(bag)[AsoK.I_LOCAL]);
            Assert.AreEqual(0.0, Value(bag, Emitted(bag, AsoK.CMD_BACKEND_SEEK)));
            InOrder(bag, AsoK.CMD_BACKEND_SEEK, AsoK.CMD_BACKEND_PLAY);
        }

        [TestCase(AsoK.OUT_AUDIO_ONLY, AsoK.L_PLAYING, true, AsoK.OUT_PLAYING)]
        [TestCase(AsoK.OUT_AUDIO_ONLY, AsoK.L_HOLD, true, AsoK.OUT_PAUSED)]
        [TestCase(AsoK.OUT_AUDIO_ONLY, AsoK.L_PLAYING, false, AsoK.OUT_AUDIO_ONLY)]
        [TestCase(AsoK.OUT_PLAYING, AsoK.L_PLAYING, true, AsoK.OUT_PLAYING)]
        [TestCase(AsoK.OUT_LOADING, AsoK.L_LOADING, true, AsoK.OUT_LOADING)]
        [TestCase(AsoK.OUT_ERROR, AsoK.L_STOPPED, true, AsoK.OUT_ERROR)]
        public void BackendTexture_ClearsTheAudioOnlyState(int outState, int local, bool hasTexture, int expected)
        {
            object[] bag = NewBag();
            I(bag)[AsoK.I_OUT_STATE] = outState;
            I(bag)[AsoK.I_LOCAL] = local;
            I(bag)[AsoK.I_HAS_TEXTURE] = hasTexture ? 0 : 1;
            AsoLoad.OnBackendTexture(bag, hasTexture);
            Assert.AreEqual(hasTexture ? 1 : 0, I(bag)[AsoK.I_HAS_TEXTURE]);
            Assert.AreEqual(expected, I(bag)[AsoK.I_OUT_STATE]);
            if (expected != outState) Emitted(bag, AsoK.CMD_OUTPUT_STATE, expected, local == AsoK.L_PLAYING ? 1 : 0);
            else Assert.AreEqual(0, I(bag)[AsoK.I_CMD_COUNT]);
        }

        [TestCase(AsoK.FAIL_RATE_LIMITED, AsoK.SLOT_RATE_LIMITED)]
        [TestCase(AsoK.FAIL_TIMEOUT, AsoK.SLOT_TIMEOUT)]
        [TestCase(AsoK.FAIL_PLAYER, AsoK.SLOT_ERROR)]
        [TestCase(AsoK.FAIL_UNKNOWN, AsoK.SLOT_ERROR)]
        [TestCase(AsoK.FAIL_INVALID, AsoK.SLOT_ERROR)]
        [TestCase(AsoK.FAIL_BLOCKED, AsoK.SLOT_ERROR)]
        public void Fail_WhileLoading_ReportsTheSlotResult(int failClass, int slotResult)
        {
            object[] bag = Loading();
            int backend = I(bag)[AsoK.I_ACTIVE_BACKEND];
            Clear(bag);
            AsoLoad.Fail(bag, failClass);
            Emitted(bag, AsoK.CMD_SLOT_RESULT, backend, slotResult);
            InOrder(bag, AsoK.CMD_BACKEND_STOP, AsoK.CMD_SLOT_RESULT);
            Assert.AreEqual(1, Count(bag, AsoK.CMD_SLOT_RESULT));
        }

        [Test]
        public void Fail_V01_TransientErrorWhilePlaying_RetriesAndReportsTrying()
        {
            object[] bag = Held(AsoK.L_PLAYING, 0);
            int[] bagI = I(bag);
            int serial = bagI[AsoK.I_LOAD_SERIAL];
            D(bag)[AsoK.D_HEALTHY_SINCE] = 90.0;
            At(bag, 400.0);
            AsoLoad.Fail(bag, AsoK.FAIL_PLAYER);

            Assert.AreEqual(AsoK.L_RETRY_WAIT, bagI[AsoK.I_LOCAL]);
            Assert.AreEqual(2, bagI[AsoK.I_ATTEMPT]);
            Assert.AreEqual(AsoK.FAIL_PLAYER, bagI[AsoK.I_LOCAL_FAIL_CLASS]);
            Assert.AreNotEqual(serial, bagI[AsoK.I_LOAD_SERIAL]);
            Assert.AreEqual(0, bagI[AsoK.I_LOAD_MEDIA_ID]);
            Assert.AreEqual(AsoK.NO_TIME, D(bag)[AsoK.D_HEALTHY_SINCE]);
            Assert.AreEqual(AsoK.OUT_LOADING, bagI[AsoK.I_OUT_STATE]);
            AssertReport(bag, MEDIA, AsoK.REP_TRYING, 0);

            Emitted(bag, AsoK.CMD_BACKEND_STOP);
            NotEmitted(bag, AsoK.CMD_SLOT_RESULT);
            Emitted(bag, AsoK.CMD_LOCAL_STATE, AsoK.L_RETRY_WAIT, AsoK.FAIL_PLAYER);
            int timer = Emitted(bag, AsoK.CMD_TIMER, AsoK.T_RETRY);
            int raise = Emitted(bag, AsoK.CMD_RAISE, AsoK.RAISE_RETRY, AsoK.FAIL_PLAYER);
            Assert.That(Value(bag, timer), Is.InRange(5.25, 6.5625), "Backoff(1)");
            Assert.AreEqual(Value(bag, timer), Value(bag, raise));
        }

        [Test]
        public void Fail_A10_I6_OnDemandPlan_FourLoadsThenOneAMinute()
        {
            object[] bag = Waiting(MAIN, ALT, 0);
            int[] bagI = I(bag);
            int first = bagI[AsoK.I_PICKED_BACKEND];
            int other = first == AsoK.BACKEND_UNITY ? AsoK.BACKEND_AVPRO : AsoK.BACKEND_UNITY;
            int main = bagI[AsoK.I_PICKED_URL_SLOT];
            int[] backends = { first, other, first, first, other, first, first, other };
            int[] slots = { main, main, 1 - main, main, main, 1 - main, main, main };

            for (int load = 1; load <= 7; load++)
            {
                Assert.AreEqual(AsoK.L_WAIT_SLOT, bagI[AsoK.I_LOCAL], "load " + load);
                Assert.AreEqual(backends[load - 1], bagI[AsoK.I_ACTIVE_BACKEND], "backend of load " + load);
                Assert.AreEqual(AsoUrl.Hash(slots[load - 1] == 0 ? MAIN : ALT), bagI[AsoK.I_URL_HASH], "hash of load " + load);
                Assert.AreEqual(load == 1 ? AsoK.PRIO_ACTIVE : AsoK.PRIO_RETRY, bagI[AsoK.I_WAIT_PRIO]);
                Assert.AreEqual(load == 1 ? 0 : AsoK.LOAD_IS_RETRY, bagI[AsoK.I_WAIT_FLAGS]);
                Clear(bag);
                Grant(bag);
                Emitted(bag, AsoK.CMD_BACKEND_LOAD, slots[load - 1], bagI[AsoK.I_LOAD_SERIAL]);
                Assert.AreEqual(load < 5 ? load : load + 1, bagI[AsoK.I_ATTEMPT]);
                Clear(bag);
                AsoLoad.Fail(bag, AsoK.FAIL_TIMEOUT);
                bool over = load >= AsoRetry.VOD_ATTEMPTS;
                Assert.AreEqual(AsoK.L_RETRY_WAIT, bagI[AsoK.I_LOCAL]);
                Assert.AreEqual(AsoK.FAIL_TIMEOUT, bagI[AsoK.I_LOCAL_FAIL_CLASS]);
                AssertReport(bag, MEDIA, over ? AsoK.REP_FAILED : AsoK.REP_TRYING, over ? AsoK.FAIL_TIMEOUT : 0);
                Assert.AreEqual(load == AsoRetry.VOD_ATTEMPTS ? 1 : 0, Raised(bag, AsoK.RAISE_ERROR), "load " + load);
                if (over) Assert.That(RetryDelay(bag), Is.InRange(60.0, 75.0), "load " + load);
                Clear(bag);
                AsoLoad.OnRetryTimer(bag);
                Emitted(bag, AsoK.CMD_BACKEND_SELECT, backends[load]);
                Emitted(bag, AsoK.CMD_LOAD_REQUEST, AsoK.PRIO_RETRY, AsoK.LOAD_IS_RETRY, backends[load]);
            }
            Assert.IsFalse(AsoRetry.IsKnownDead(bag, AsoUrl.Hash(MAIN)), "a timeout is not a permanent class");
        }

        [Test]
        public void Fail_HardStop_NothingLoadsUntilTheBudgetIsRearmed()
        {
            object[] bag = Loading(MAIN, null, 0);
            int[] bagI = I(bag);
            Clear(bag);
            AsoLoad.Fail(bag, AsoK.FAIL_BLOCKED);
            Assert.AreEqual(AsoK.L_STOPPED, bagI[AsoK.I_LOCAL]);
            Assert.AreEqual(AsoK.OUT_BLOCKED, bagI[AsoK.I_OUT_STATE]);
            AssertReport(bag, MEDIA, AsoK.REP_FAILED, AsoK.FAIL_BLOCKED);
            Emitted(bag, AsoK.CMD_LOCAL_STATE, AsoK.L_STOPPED, AsoK.FAIL_BLOCKED);
            Emitted(bag, AsoK.CMD_RAISE, AsoK.RAISE_ERROR, AsoK.FAIL_BLOCKED);
            NotEmitted(bag, AsoK.CMD_TIMER);

            // After the hard stop nothing issues a load until the retry budget is re-armed.
            int serial = bagI[AsoK.I_LOAD_SERIAL];
            Clear(bag);
            AsoLoad.OnRetryTimer(bag);
            Assert.AreEqual(0, bagI[AsoK.I_CMD_COUNT]);
            Grant(bag);
            AsoLoad.OnBackendError(bag, serial, 3);
            AsoLoad.OnBackendEnd(bag, serial);
            AsoLoad.OnBackendReady(bag, serial, 16, 9);
            Assert.AreEqual(AsoK.L_STOPPED, bagI[AsoK.I_LOCAL]);
            NotEmitted(bag, AsoK.CMD_BACKEND_LOAD);
            NotEmitted(bag, AsoK.CMD_LOAD_REQUEST);
        }

        [Test]
        public void Fail_OnDemandPlan_WithOneBackendAndNoAlternate_RepeatsTheSameLoad()
        {
            object[] bag = Waiting(MAIN, null, 0);
            int[] bagI = I(bag);
            bagI[AsoK.I_BACKEND_MASK] = 1 << bagI[AsoK.I_PICKED_BACKEND];
            int backend = bagI[AsoK.I_PICKED_BACKEND];
            int loads = 0;
            while (bagI[AsoK.I_REPORT_STATE] != AsoK.REP_FAILED)
            {
                Assert.Less(loads, 10);
                Grant(bag);
                loads++;
                Assert.AreEqual(backend, bagI[AsoK.I_ACTIVE_BACKEND]);
                Assert.AreEqual(AsoK.U_MAIN, bagI[AsoK.I_RETRY_URL_SLOT]);
                Clear(bag);
                AsoLoad.Fail(bag, AsoK.FAIL_PLAYER);
                AsoLoad.OnRetryTimer(bag);
                Clear(bag);
            }
            Assert.AreEqual(4, loads);
            Assert.AreEqual(AsoK.FAIL_PLAYER, bagI[AsoK.I_LOCAL_FAIL_CLASS]);
        }

        [Test]
        public void Fail_RateLimited_FirstSixInARowCostNoAttempt()
        {
            object[] bag = Loading();
            int[] bagI = I(bag);
            int backend = bagI[AsoK.I_ACTIVE_BACKEND];
            for (int run = 1; run <= AsoRetry.RATE_LIMITED_FREE; run++)
            {
                Clear(bag);
                AsoLoad.Fail(bag, AsoK.FAIL_RATE_LIMITED);
                Assert.AreEqual(AsoK.L_RETRY_WAIT, bagI[AsoK.I_LOCAL]);
                Assert.AreEqual(1, bagI[AsoK.I_ATTEMPT], "run " + run);
                Assert.AreEqual(run, bagI[AsoK.I_RATE_LIMITED_RUN]);
                Assert.AreEqual(AsoK.OUT_RATE_LIMITED, bagI[AsoK.I_OUT_STATE]);
                AssertReport(bag, MEDIA, AsoK.REP_TRYING, 0);
                Emitted(bag, AsoK.CMD_SLOT_RESULT, backend, AsoK.SLOT_RATE_LIMITED);
                int timer = Emitted(bag, AsoK.CMD_TIMER, AsoK.T_RETRY);
                Assert.AreEqual(0.0, Value(bag, timer), "the scheduler re-phases; the kernel asks again at once");
                AsoLoad.OnRetryTimer(bag);
                Assert.AreEqual(backend, bagI[AsoK.I_ACTIVE_BACKEND]);
                Grant(bag);
            }
            AsoLoad.Fail(bag, AsoK.FAIL_RATE_LIMITED);
            Assert.AreEqual(2, bagI[AsoK.I_ATTEMPT], "the seventh counts as a transient failure");
            Assert.AreEqual(7, bagI[AsoK.I_RATE_LIMITED_RUN]);
        }

        [Test]
        public void Fail_RateLimitedRun_IsBrokenByAnotherClass()
        {
            object[] bag = Loading();
            int[] bagI = I(bag);
            bagI[AsoK.I_RATE_LIMITED_RUN] = 5;
            AsoLoad.Fail(bag, AsoK.FAIL_PLAYER);
            Assert.AreEqual(0, bagI[AsoK.I_RATE_LIMITED_RUN]);
            Assert.AreEqual(2, bagI[AsoK.I_ATTEMPT]);
        }

        [Test]
        public void Fail_Stall_ReportsAfterTwoReloadsInARowAndGoesOn()
        {
            object[] bag = Held(AsoK.L_PLAYING, 0);
            int[] bagI = I(bag);
            for (int stall = 1; stall <= AsoRetry.STALL_MAX; stall++)
            {
                Clear(bag);
                AsoLoad.Fail(bag, AsoK.FAIL_STALL);
                Assert.AreEqual(AsoK.L_RETRY_WAIT, bagI[AsoK.I_LOCAL]);
                Assert.AreEqual(stall, bagI[AsoK.I_STALL_COUNT]);
                Assert.AreEqual(1, bagI[AsoK.I_ATTEMPT], "a stall reload costs no attempt");
                NotEmitted(bag, AsoK.CMD_SLOT_RESULT);
                AsoLoad.OnRetryTimer(bag);
                Grant(bag);
                Ready(bag, 0.0, 600.0);
                bagI[AsoK.I_LOCAL] = AsoK.L_PLAYING;
            }
            for (int stall = 1; stall <= 3; stall++)
            {
                Clear(bag);
                AsoLoad.Fail(bag, AsoK.FAIL_STALL);
                Assert.AreEqual(AsoK.L_RETRY_WAIT, bagI[AsoK.I_LOCAL]);
                Assert.AreEqual(AsoK.FAIL_STALL, bagI[AsoK.I_LOCAL_FAIL_CLASS]);
                Assert.AreEqual(AsoK.REP_FAILED, bagI[AsoK.I_REPORT_STATE]);
                Assert.AreEqual(stall == 1 ? 1 : 0, Raised(bag, AsoK.RAISE_ERROR), "the error is told once");
                AsoLoad.OnRetryTimer(bag);
                Grant(bag);
                Ready(bag, 0.0, 600.0);
                Assert.AreEqual(AsoK.REP_READY, bagI[AsoK.I_REPORT_STATE], "it plays again");
                bagI[AsoK.I_LOCAL] = AsoK.L_PLAYING;
            }
            Assert.IsFalse(AsoRetry.IsKnownDead(bag, AsoUrl.Hash(MAIN)));
        }

        [Test]
        public void Fail_FreeRetryAfterTheCountersWereReset_RepeatsTheLoadThatWorked()
        {
            object[] bag = Waiting(MAIN, ALT, 0);
            int[] bagI = I(bag);
            int first = bagI[AsoK.I_PICKED_BACKEND];
            Grant(bag);
            AsoLoad.Fail(bag, AsoK.FAIL_PLAYER);
            AsoLoad.OnRetryTimer(bag);
            int second = bagI[AsoK.I_ACTIVE_BACKEND];
            Assert.AreNotEqual(first, second);
            Grant(bag);
            Ready(bag, 0.0, 600.0);
            bagI[AsoK.I_LOCAL] = AsoK.L_PLAYING;
            bagI[AsoK.I_ATTEMPT] = 1;             // Stands in for the HEALTHY_RESET rule.

            AsoLoad.Fail(bag, AsoK.FAIL_STALL);
            AsoLoad.OnRetryTimer(bag);
            Assert.AreEqual(second, bagI[AsoK.I_ACTIVE_BACKEND], "the backend that finally worked is kept for the media (7.4)");
            Assert.AreEqual(1, bagI[AsoK.I_ATTEMPT]);
        }

        [Test]
        public void Fail_Blocked_WithoutAlternate_StopsAndIsTriedAgainNextTime()
        {
            object[] bag = Loading();
            int[] bagI = I(bag);
            Clear(bag);
            AsoLoad.Fail(bag, AsoK.FAIL_BLOCKED);
            Assert.AreEqual(AsoK.L_STOPPED, bagI[AsoK.I_LOCAL]);
            Assert.AreEqual(AsoK.FAIL_BLOCKED, bagI[AsoK.I_LOCAL_FAIL_CLASS]);
            Assert.AreEqual(AsoK.OUT_BLOCKED, bagI[AsoK.I_OUT_STATE]);
            Assert.AreEqual(1, bagI[AsoK.I_ATTEMPT]);
            AssertReport(bag, MEDIA, AsoK.REP_FAILED, AsoK.FAIL_BLOCKED);
            Assert.IsFalse(AsoRetry.IsKnownDead(bag, AsoUrl.Hash(MAIN)), "the viewer may allow untrusted URLs and nothing tells the world");
            Emitted(bag, AsoK.CMD_OUTPUT_STATE, AsoK.OUT_BLOCKED, 0);
            Emitted(bag, AsoK.CMD_RAISE, AsoK.RAISE_ERROR, AsoK.FAIL_BLOCKED);
            NotEmitted(bag, AsoK.CMD_TIMER);
        }

        [Test]
        public void Fail_Blocked_TriesTheAlternateOnceOnTheSameBackendThenStops()
        {
            object[] bag = Loading(MAIN, ALT, 0);
            int[] bagI = I(bag);
            int backend = bagI[AsoK.I_ACTIVE_BACKEND];
            int picked = bagI[AsoK.I_PICKED_URL_SLOT];
            AsoLoad.Fail(bag, AsoK.FAIL_BLOCKED);
            Assert.AreEqual(AsoK.L_RETRY_WAIT, bagI[AsoK.I_LOCAL]);
            Assert.AreEqual(3, bagI[AsoK.I_ATTEMPT], "the alternate attempt of the plan");
            Assert.AreEqual(1 - picked, bagI[AsoK.I_RETRY_URL_SLOT]);
            AsoLoad.OnRetryTimer(bag);
            Assert.AreEqual(backend, bagI[AsoK.I_ACTIVE_BACKEND], "7.4: the cause is not the backend");
            Clear(bag);
            Grant(bag);
            Emitted(bag, AsoK.CMD_BACKEND_LOAD, 1 - picked);
            AsoLoad.Fail(bag, AsoK.FAIL_BLOCKED);
            Assert.AreEqual(AsoK.L_STOPPED, bagI[AsoK.I_LOCAL]);
            Assert.AreEqual(AsoK.FAIL_BLOCKED, bagI[AsoK.I_LOCAL_FAIL_CLASS]);
            Assert.IsFalse(AsoRetry.IsKnownDead(bag, AsoUrl.Hash(picked == 0 ? MAIN : ALT)), "the URL the next load gate would pick");
        }

        [Test]
        public void Fail_Invalid_OtherBackendThenAlternateThenOneAMinute()
        {
            object[] bag = Waiting(MAIN, ALT, 0);
            int[] bagI = I(bag);
            int first = bagI[AsoK.I_PICKED_BACKEND];
            Grant(bag);
            AsoLoad.Fail(bag, AsoK.FAIL_INVALID);
            AsoLoad.OnRetryTimer(bag);
            Assert.AreNotEqual(first, bagI[AsoK.I_ACTIVE_BACKEND]);
            Assert.AreEqual(AsoK.U_MAIN, bagI[AsoK.I_RETRY_URL_SLOT]);
            Grant(bag);
            AsoLoad.Fail(bag, AsoK.FAIL_INVALID);
            AsoLoad.OnRetryTimer(bag);
            Assert.AreEqual(first, bagI[AsoK.I_ACTIVE_BACKEND]);
            Assert.AreEqual(AsoK.U_ALT, bagI[AsoK.I_RETRY_URL_SLOT]);
            Grant(bag);
            AsoLoad.Fail(bag, AsoK.FAIL_INVALID);
            Assert.AreEqual(AsoK.L_RETRY_WAIT, bagI[AsoK.I_LOCAL]);
            AssertReport(bag, MEDIA, AsoK.REP_FAILED, AsoK.FAIL_INVALID);
            Assert.IsTrue(AsoRetry.IsKnownDead(bag, AsoUrl.Hash(MAIN)));
            AsoLoad.OnRetryTimer(bag);
            Assert.AreEqual(AsoK.L_WAIT_SLOT, bagI[AsoK.I_LOCAL], "its own retry ignores the dead mark");
            Grant(bag);
            AsoLoad.OnBackendReady(bag, bagI[AsoK.I_LOAD_SERIAL], 16, 9);
            Assert.IsFalse(AsoRetry.IsKnownDead(bag, AsoUrl.Hash(MAIN)), "it plays after all");
        }

        [TestCase(AsoK.FAIL_BLOCKED)]
        [TestCase(AsoK.FAIL_PLAYER)]
        public void Fail_AlternateThatOnlyTheOtherBackendPlays_IsLoadedOnThatBackend(int failClass)
        {
            object[] bag = Applied(MAIN, "https://example.com/video.m3u8", 0);
            int[] bagI = I(bag);
            ((int[])bag[AsoK.BAG_CFG_I])[AsoK.CI_PREFER_UNITY_FILES] = 1;
            bagI[AsoK.I_URL_CHOICE] = AsoK.URL_MAIN;
            AsoLoad.BeginLoad(bag);
            Assert.AreEqual(AsoK.BACKEND_UNITY, bagI[AsoK.I_PICKED_BACKEND]);
            Grant(bag);
            AsoLoad.Fail(bag, failClass);
            if (failClass == AsoK.FAIL_PLAYER)
            {
                AsoLoad.OnRetryTimer(bag);
                Assert.AreEqual(AsoK.BACKEND_AVPRO, bagI[AsoK.I_ACTIVE_BACKEND], "attempt 2: the other backend, the same URL");
                Assert.AreEqual(AsoK.U_MAIN, bagI[AsoK.I_RETRY_URL_SLOT]);
                Grant(bag);
                AsoLoad.Fail(bag, failClass);
            }
            Assert.AreEqual(3, bagI[AsoK.I_ATTEMPT]);
            AsoLoad.OnRetryTimer(bag);
            Assert.AreEqual(AsoK.L_WAIT_SLOT, bagI[AsoK.I_LOCAL]);
            Assert.AreEqual(AsoK.U_ALT, bagI[AsoK.I_RETRY_URL_SLOT]);
            Assert.AreEqual(AsoK.BACKEND_AVPRO, bagI[AsoK.I_ACTIVE_BACKEND], "the Unity player has no streams");
            Clear(bag);
            Grant(bag);
            Emitted(bag, AsoK.CMD_BACKEND_LOAD, AsoK.U_ALT, bagI[AsoK.I_LOAD_SERIAL]);
            if (failClass != AsoK.FAIL_PLAYER) return;
            AsoLoad.Fail(bag, failClass);
            AsoLoad.OnRetryTimer(bag);
            Assert.AreEqual(AsoK.BACKEND_UNITY, bagI[AsoK.I_ACTIVE_BACKEND], "attempt 4: the first backend, the first URL");
            Assert.AreEqual(AsoK.U_MAIN, bagI[AsoK.I_RETRY_URL_SLOT]);
        }

        [Test]
        public void Fail_AlternateThatCannotLoadHere_IsNoPartOfThePlan()
        {
            object[] bag = Applied(MAIN, "http://example.com/video.mp4", 0);
            int[] bagI = I(bag);
            bagI[AsoK.I_PLATFORM] = AsoK.PLATFORM_ANDROID;
            bagI[AsoK.I_URL_CHOICE] = AsoK.URL_MAIN;
            AsoLoad.BeginLoad(bag);
            int loads = 0;
            while (bagI[AsoK.I_REPORT_STATE] != AsoK.REP_FAILED)
            {
                Assert.Less(loads, 10);
                Assert.AreEqual(AsoK.L_WAIT_SLOT, bagI[AsoK.I_LOCAL], "load " + loads);
                Assert.AreEqual(AsoK.U_MAIN, bagI[AsoK.I_RETRY_URL_SLOT], "6.6: no load is issued for http on Android");
                Grant(bag);
                loads++;
                AsoLoad.Fail(bag, AsoK.FAIL_PLAYER);
                AsoLoad.OnRetryTimer(bag);
            }
            Assert.AreEqual(4, loads);
            Assert.AreEqual(AsoK.FAIL_PLAYER, bagI[AsoK.I_LOCAL_FAIL_CLASS]);

            bag = Applied(MAIN, "http://example.com/video.mp4", 0);
            bagI = I(bag);
            bagI[AsoK.I_PLATFORM] = AsoK.PLATFORM_ANDROID;
            bagI[AsoK.I_URL_CHOICE] = AsoK.URL_MAIN;
            AsoLoad.BeginLoad(bag);
            Grant(bag);
            AsoLoad.Fail(bag, AsoK.FAIL_BLOCKED);
            Assert.AreEqual(AsoK.L_STOPPED, bagI[AsoK.I_LOCAL], "there is no alternate this client may try");
            Assert.AreEqual(AsoK.FAIL_BLOCKED, bagI[AsoK.I_LOCAL_FAIL_CLASS]);
        }

        [Test]
        public void Fail_ManifestAfterAFile_UsesTheLivePlanOnItsFirstLoad()
        {
            object[] bag = Held(AsoK.L_PLAYING, 0);
            int[] bagI = I(bag);
            Assert.AreEqual(600.0, D(bag)[AsoK.D_LOCAL_DURATION]);

            // The state ApplyCore leaves at the load gate for the next media.
            ((VRCUrl[])bag[AsoK.BAG_U])[AsoK.U_MAIN] = new VRCUrl("https://example.com/live.m3u8");
            bagI[AsoK.I_MEDIA_ID] = MEDIA + 1;
            AsoLoad.InvalidateLoad(bag);
            Remember(bag);
            bagI[AsoK.I_LOCAL] = AsoK.L_NONE;
            AsoLoad.BeginLoad(bag);
            Grant(bag);
            bagI[AsoK.I_ATTEMPT] = 4;
            AsoLoad.Fail(bag, AsoK.FAIL_PLAYER);
            Assert.AreEqual(AsoK.L_RETRY_WAIT, bagI[AsoK.I_LOCAL], "attempt 5 of 10");
        }

        [TestCase(AsoK.F_LIVE_HINT, 0.0, 0, Description = "live by hint")]
        [TestCase(0, -1.0, 0, Description = "live by shared duration")]
        [TestCase(0, 0.0, 1, Description = "live by this client's observation")]
        public void Fail_A10_LiveMedia_ReportsOfflineAfterTenLoadsOnOneBackendAndGoesOn(int flags, double duration, int localLive)
        {
            object[] bag = Waiting("https://example.com/stream", ALT, flags);
            int[] bagI = I(bag);
            D(bag)[AsoK.D_DURATION] = duration;
            bagI[AsoK.I_LOCAL_LIVE] = localLive;
            int backend = bagI[AsoK.I_PICKED_BACKEND];
            int picked = bagI[AsoK.I_PICKED_URL_SLOT];
            for (int loads = 1; loads <= AsoRetry.LIVE_ATTEMPTS + 4; loads++)
            {
                Grant(bag);
                Assert.AreEqual(backend, bagI[AsoK.I_ACTIVE_BACKEND], "load " + loads);
                Assert.AreEqual(loads % 2 == 0 ? 1 - picked : picked, bagI[AsoK.I_RETRY_URL_SLOT], "the alternate on even attempts, load " + loads);
                Clear(bag);
                AsoLoad.Fail(bag, AsoK.FAIL_STREAM_END);
                bool over = loads >= AsoRetry.LIVE_ATTEMPTS;
                Assert.AreEqual(AsoK.L_RETRY_WAIT, bagI[AsoK.I_LOCAL], "load " + loads);
                Assert.AreEqual(over ? AsoK.FAIL_STREAM_OFFLINE : AsoK.FAIL_STREAM_END, bagI[AsoK.I_LOCAL_FAIL_CLASS], "load " + loads);
                Assert.AreEqual(over ? AsoK.REP_FAILED : AsoK.REP_TRYING, bagI[AsoK.I_REPORT_STATE], "load " + loads);
                Assert.AreEqual(loads == AsoRetry.LIVE_ATTEMPTS ? 1 : 0, Raised(bag, AsoK.RAISE_ERROR), "load " + loads);
                AsoLoad.OnRetryTimer(bag);
                Clear(bag);
            }
            Assert.IsFalse(AsoRetry.IsKnownDead(bag, AsoUrl.Hash("https://example.com/stream")), "a stream can come back");
        }

        [Test]
        public void Fail_ManifestWithoutAKnownDuration_UsesTheLivePlanUntilADurationIsKnown()
        {
            object[] bag = Loading("https://example.com/live.m3u8", null, 0);
            int[] bagI = I(bag);
            bagI[AsoK.I_ATTEMPT] = 4;
            AsoLoad.Fail(bag, AsoK.FAIL_PLAYER);
            Assert.AreEqual(AsoK.L_RETRY_WAIT, bagI[AsoK.I_LOCAL], "attempt 5 of 10");

            bag = Loading("https://example.com/live.m3u8", null, 0);
            bagI = I(bag);
            bagI[AsoK.I_ATTEMPT] = 4;
            D(bag)[AsoK.D_DURATION] = 600.0;
            AsoLoad.Fail(bag, AsoK.FAIL_PLAYER);
            Assert.AreEqual(AsoK.REP_FAILED, bagI[AsoK.I_REPORT_STATE], "a file after all: the on-demand plan ends at 4");
        }

        [Test]
        public void Fail_I23_AttemptCounterOfAZeroedBag_CountsAsTheFirstLoad()
        {
            object[] bag = Loading();
            I(bag)[AsoK.I_ATTEMPT] = 0;
            AsoLoad.Fail(bag, AsoK.FAIL_PLAYER);
            Assert.AreEqual(2, I(bag)[AsoK.I_ATTEMPT]);
        }

        [Test]
        public void Scenario_KnownDeadUrlInALoopingPlaylist_IsSkippedWithoutALoad()
        {
            object[] bag = Loading();
            int[] bagI = I(bag);
            DieInvalid(bag);

            // The playlist returns to the entry under a new mediaId, and ApplyCore re-arms the retry budget.
            bagI[AsoK.I_MEDIA_ID] = MEDIA + 9;
            bagI[AsoK.I_APPLIED_MEDIA_ID] = MEDIA + 9;
            bagI[AsoK.I_ATTEMPT] = 1;
            bagI[AsoK.I_LOCAL] = AsoK.L_NONE;
            Clear(bag);
            AsoLoad.BeginLoad(bag);
            Assert.AreEqual(AsoK.L_STOPPED, bagI[AsoK.I_LOCAL]);
            AssertReport(bag, MEDIA + 9, AsoK.REP_FAILED, AsoK.FAIL_KNOWN_DEAD);
            NotEmitted(bag, AsoK.CMD_LOAD_REQUEST);

            AsoLoad.Reload(bag, AsoK.PRIO_USER);
            Assert.AreEqual(AsoK.L_WAIT_SLOT, bagI[AsoK.I_LOCAL], "the viewer asked");
            bagI[AsoK.I_LOCAL] = AsoK.L_NONE;
            AsoLoad.BeginLoad(bag);
            Assert.AreEqual(AsoK.L_WAIT_SLOT, bagI[AsoK.I_LOCAL], "and the URL is forgotten in the cache");
        }

        [TestCase(AsoK.L_NONE)]
        [TestCase(AsoK.L_WAIT_SLOT)]
        [TestCase(AsoK.L_LOADING)]
        [TestCase(AsoK.L_HOLD)]
        [TestCase(AsoK.L_PLAYING)]
        [TestCase(AsoK.L_ENDED)]
        [TestCase(AsoK.L_STOPPED)]
        public void RetryTimer_A3_OutsideRetryWait_DoesNothing(int local)
        {
            object[] bag = Loading();
            I(bag)[AsoK.I_LOCAL] = local;
            Clear(bag);
            AsoLoad.OnRetryTimer(bag);
            Assert.AreEqual(local, I(bag)[AsoK.I_LOCAL]);
            Assert.AreEqual(0, I(bag)[AsoK.I_CMD_COUNT]);
        }

        [Test]
        public void RetryTimer_AsksForASlotAsARetry()
        {
            object[] bag = Loading();
            int[] bagI = I(bag);
            AsoLoad.Fail(bag, AsoK.FAIL_PLAYER);
            At(bag, 106.0);
            Clear(bag);
            AsoLoad.OnRetryTimer(bag);
            Assert.AreEqual(AsoK.L_WAIT_SLOT, bagI[AsoK.I_LOCAL]);
            Assert.AreEqual(106.0, D(bag)[AsoK.D_WAIT_SLOT_SINCE]);
            Assert.AreEqual(AsoK.PRIO_RETRY, bagI[AsoK.I_WAIT_PRIO]);
            Assert.AreEqual(AsoK.LOAD_IS_RETRY, bagI[AsoK.I_WAIT_FLAGS]);
            Assert.AreEqual(bagI[AsoK.I_RETRY_BACKEND], bagI[AsoK.I_ACTIVE_BACKEND]);
            AssertReport(bag, MEDIA, AsoK.REP_TRYING, 0);
            Emitted(bag, AsoK.CMD_BACKEND_SELECT, bagI[AsoK.I_RETRY_BACKEND]);
            Emitted(bag, AsoK.CMD_LOAD_REQUEST, AsoK.PRIO_RETRY, AsoK.LOAD_IS_RETRY, bagI[AsoK.I_ACTIVE_BACKEND]);
            NotEmitted(bag, AsoK.CMD_SEND_REPORT);
        }

        [Test]
        public void RetryTimer_OntoAnEmptyUrl_StopsWithoutAskingForASlot()
        {
            object[] bag = Loading();
            int[] bagI = I(bag);
            AsoLoad.Fail(bag, AsoK.FAIL_PLAYER);
            bagI[AsoK.I_RETRY_URL_SLOT] = AsoK.U_ALT;
            Clear(bag);
            AsoLoad.OnRetryTimer(bag);
            Assert.AreEqual(AsoK.L_STOPPED, bagI[AsoK.I_LOCAL]);
            Assert.AreEqual(AsoK.FAIL_INVALID, bagI[AsoK.I_LOCAL_FAIL_CLASS]);
            Assert.AreEqual(AsoK.OUT_ERROR, bagI[AsoK.I_OUT_STATE]);
            AssertReport(bag, MEDIA, AsoK.REP_FAILED, AsoK.FAIL_INVALID);
            NotEmitted(bag, AsoK.CMD_LOAD_REQUEST);
        }

        [Test]
        public void RetryTimer_OntoAUrlThatCannotLoadHere_StopsWithoutAskingForASlot()
        {
            object[] bag = Loading(MAIN, "http://example.com/video.mp4", 0);
            int[] bagI = I(bag);
            AsoLoad.Fail(bag, AsoK.FAIL_PLAYER);
            bagI[AsoK.I_PLATFORM] = AsoK.PLATFORM_ANDROID;
            bagI[AsoK.I_RETRY_URL_SLOT] = AsoK.U_ALT;
            Clear(bag);
            AsoLoad.OnRetryTimer(bag);
            Assert.AreEqual(AsoK.L_STOPPED, bagI[AsoK.I_LOCAL]);
            Assert.AreEqual(AsoK.FAIL_INSECURE, bagI[AsoK.I_LOCAL_FAIL_CLASS]);
            AssertReport(bag, MEDIA, AsoK.REP_FAILED, AsoK.FAIL_INSECURE);
            NotEmitted(bag, AsoK.CMD_LOAD_REQUEST);
        }

        [TestCase(AsoK.PRIO_USER)]
        [TestCase(AsoK.PRIO_ACTIVE)]
        public void Reload_OfAnEmptyUrl_StopsWithoutAskingForASlot(int priority)
        {
            object[] bag = Applied("", null, 0);
            int[] bagI = I(bag);
            AsoLoad.BeginLoad(bag);
            int serial = bagI[AsoK.I_LOAD_SERIAL];
            Clear(bag);
            AsoLoad.Reload(bag, priority);
            Assert.AreEqual(AsoK.L_STOPPED, bagI[AsoK.I_LOCAL]);
            Assert.AreEqual(AsoK.FAIL_INVALID, bagI[AsoK.I_LOCAL_FAIL_CLASS]);
            Assert.AreNotEqual(serial, bagI[AsoK.I_LOAD_SERIAL], "what was loaded is invalidated all the same");
            AssertReport(bag, MEDIA, AsoK.REP_FAILED, AsoK.FAIL_INVALID);
            NotEmitted(bag, AsoK.CMD_LOAD_REQUEST);
        }

        [Test]
        public void Reload_ByTheViewer_OfAnInsecureUrl_StopsWithoutAskingForASlot()
        {
            object[] bag = Applied("http://example.com/video.mp4", null, 0);
            int[] bagI = I(bag);
            bagI[AsoK.I_PLATFORM] = AsoK.PLATFORM_ANDROID;
            AsoLoad.BeginLoad(bag);
            Assert.AreEqual(AsoK.FAIL_INSECURE, bagI[AsoK.I_LOCAL_FAIL_CLASS]);
            Clear(bag);
            AsoLoad.Reload(bag, AsoK.PRIO_USER);
            Assert.AreEqual(AsoK.L_STOPPED, bagI[AsoK.I_LOCAL]);
            Assert.AreEqual(AsoK.FAIL_INSECURE, bagI[AsoK.I_LOCAL_FAIL_CLASS]);
            Assert.AreEqual(AsoK.OUT_ERROR, bagI[AsoK.I_OUT_STATE]);
            AssertReport(bag, MEDIA, AsoK.REP_FAILED, AsoK.FAIL_INSECURE);
            NotEmitted(bag, AsoK.CMD_LOAD_REQUEST);
        }

        [Test]
        public void Reload_OtherThanTheViewers_OfAKnownDeadUrl_StopsWithoutAskingForASlot()
        {
            object[] bag = Held(AsoK.L_PLAYING, 0);
            int[] bagI = I(bag);
            AsoRetry.RememberDead(bag, AsoUrl.Hash(MAIN));
            AsoLoad.Reload(bag, AsoK.PRIO_ACTIVE);
            Assert.AreEqual(AsoK.L_STOPPED, bagI[AsoK.I_LOCAL]);
            Assert.AreEqual(AsoK.FAIL_KNOWN_DEAD, bagI[AsoK.I_LOCAL_FAIL_CLASS]);
            AsoLoad.Reload(bag, AsoK.PRIO_USER);
            Assert.AreEqual(AsoK.L_WAIT_SLOT, bagI[AsoK.I_LOCAL], "6.6: no load unless the viewer asks");
        }

        [TestCase(AsoK.L_HOLD, AsoK.PRIO_USER)]
        [TestCase(AsoK.L_PLAYING, AsoK.PRIO_ACTIVE)]
        [TestCase(AsoK.L_ENDED, AsoK.PRIO_USER)]
        [TestCase(AsoK.L_LOADING, AsoK.PRIO_USER)]
        [TestCase(AsoK.L_WAIT_SLOT, AsoK.PRIO_USER)]
        [TestCase(AsoK.L_RETRY_WAIT, AsoK.PRIO_USER)]
        [TestCase(AsoK.L_STOPPED, AsoK.PRIO_USER)]
        public void Reload_InvalidatesAndAsksForASlot(int local, int priority)
        {
            object[] bag = Held(local, 0);
            int[] bagI = I(bag);
            int serial = bagI[AsoK.I_LOAD_SERIAL];
            bagI[AsoK.I_LOCAL_FAIL_CLASS] = AsoK.FAIL_PLAYER;
            bagI[AsoK.I_TIMER_ARMED + AsoK.T_RETRY] = 1;
            At(bag, 300.0);
            AsoLoad.Reload(bag, priority);

            Assert.AreEqual(AsoK.L_WAIT_SLOT, bagI[AsoK.I_LOCAL]);
            Assert.AreEqual(300.0, D(bag)[AsoK.D_WAIT_SLOT_SINCE]);
            Assert.AreNotEqual(serial, bagI[AsoK.I_LOAD_SERIAL]);
            Assert.AreEqual(0, bagI[AsoK.I_LOAD_MEDIA_ID]);
            Assert.AreEqual(AsoK.FAIL_NONE, bagI[AsoK.I_LOCAL_FAIL_CLASS]);
            Assert.AreEqual(priority, bagI[AsoK.I_WAIT_PRIO]);
            Assert.AreEqual(0, bagI[AsoK.I_WAIT_FLAGS]);
            Assert.AreEqual(AsoK.OUT_LOADING, bagI[AsoK.I_OUT_STATE]);
            AssertReport(bag, MEDIA, AsoK.REP_TRYING, 0);
            InOrder(bag, AsoK.CMD_BACKEND_STOP, AsoK.CMD_LOAD_CANCEL, AsoK.CMD_LOAD_REQUEST);
            Emitted(bag, AsoK.CMD_LOAD_REQUEST, priority, 0, bagI[AsoK.I_ACTIVE_BACKEND]);
            Assert.AreEqual(0, bagI[AsoK.I_TIMER_ARMED + AsoK.T_RETRY], "a retry that was waiting is cancelled");
        }

        [Test]
        public void Reload_OtherThanTheViewers_KeepsTheBackendAndUrlThatLoaded()
        {
            object[] bag = Waiting(MAIN, ALT, 0);
            int[] bagI = I(bag);
            Grant(bag);
            AsoLoad.Fail(bag, AsoK.FAIL_PLAYER);
            AsoLoad.OnRetryTimer(bag);
            Grant(bag);
            AsoLoad.Fail(bag, AsoK.FAIL_PLAYER);
            AsoLoad.OnRetryTimer(bag);
            Grant(bag);
            Ready(bag, 0.0, 600.0);
            int backend = bagI[AsoK.I_ACTIVE_BACKEND];
            Assert.AreEqual(AsoK.U_ALT, bagI[AsoK.I_RETRY_URL_SLOT]);

            AsoLoad.Reload(bag, AsoK.PRIO_ACTIVE);
            Assert.AreEqual(backend, bagI[AsoK.I_ACTIVE_BACKEND]);
            Assert.AreEqual(AsoK.U_ALT, bagI[AsoK.I_RETRY_URL_SLOT]);
            Assert.AreEqual(AsoUrl.Hash(ALT), bagI[AsoK.I_URL_HASH]);

            AsoLoad.Reload(bag, AsoK.PRIO_USER);
            Assert.AreEqual(bagI[AsoK.I_PICKED_BACKEND], bagI[AsoK.I_ACTIVE_BACKEND]);
            Assert.AreEqual(bagI[AsoK.I_PICKED_URL_SLOT], bagI[AsoK.I_RETRY_URL_SLOT]);
            Assert.AreEqual(AsoK.U_MAIN, bagI[AsoK.I_RETRY_URL_SLOT], "the viewer's reload picks again");
        }

        // An invalid link counts as dead only after the other backend has refused it too.
        private static void DieInvalid(object[] bag)
        {
            AsoLoad.Fail(bag, AsoK.FAIL_INVALID);
            AsoLoad.OnRetryTimer(bag);
            Grant(bag);
            AsoLoad.Fail(bag, AsoK.FAIL_INVALID);
            Assert.AreEqual(AsoK.REP_FAILED, I(bag)[AsoK.I_REPORT_STATE]);
        }

        [Test]
        public void Reload_ByTheViewer_ForgetsTheUrlInTheKnownDeadCache()
        {
            object[] bag = Loading();
            DieInvalid(bag);
            Assert.IsTrue(AsoRetry.IsKnownDead(bag, AsoUrl.Hash(MAIN)));
            AsoLoad.Reload(bag, AsoK.PRIO_ACTIVE);
            Assert.IsTrue(AsoRetry.IsKnownDead(bag, AsoUrl.Hash(MAIN)));
            AsoLoad.Reload(bag, AsoK.PRIO_USER);
            Assert.IsFalse(AsoRetry.IsKnownDead(bag, AsoUrl.Hash(MAIN)));
            Assert.AreEqual(AsoK.L_WAIT_SLOT, I(bag)[AsoK.I_LOCAL]);
        }

        [TestCase(0, AsoK.L_PLAYING, 1.5, 1.0, 0, 0, false, 0, Description = "nothing pending")]
        [TestCase(1, AsoK.L_WAIT_SLOT, 1.5, 1.0, 0, 0, false, 1, Description = "a load is already under way; ready clears the flag")]
        [TestCase(1, AsoK.L_LOADING, 1.5, 1.0, 0, 0, false, 1)]
        [TestCase(1, AsoK.L_PLAYING, 1.0, 1.0, 0, 0, false, 0, Description = "the speed came back")]
        [TestCase(1, AsoK.L_PLAYING, 1.5, 1.0, 0, 0, true, 1)]
        [TestCase(1, AsoK.L_HOLD, 0.5, 1.0, 0, 0, true, 1)]
        [TestCase(1, AsoK.L_ENDED, 2.0, 1.0, 0, 0, true, 1)]
        [TestCase(1, AsoK.L_PLAYING, 1.0, 1.0, 1, 0, true, 1, Description = "a variant change is waiting")]
        [TestCase(1, AsoK.L_PLAYING, 1.5, 1.0, 0, AsoK.F_LIVE_HINT, false, 0, Description = "live plays at 1 whatever the shared speed")]
        [TestCase(1, AsoK.L_PLAYING, 1.5, 1.5, 0, AsoK.F_LIVE_HINT, true, 1)]
        public void SpeedTimer_ReloadsOnlyWhenTheSpeedOrVariantStillDiffers(int pending, int local, double speed, double loadedSpeed, int variantPending, int flags, bool reloads, int pendingAfter)
        {
            object[] bag = Held(local, flags);
            int[] bagI = I(bag);
            bagI[AsoK.I_SPEED_RELOAD_PENDING] = pending;
            bagI[AsoK.I_VARIANT_PENDING] = variantPending;
            D(bag)[AsoK.D_SPEED] = speed;
            D(bag)[AsoK.D_LOADED_SPEED] = loadedSpeed;
            int serial = bagI[AsoK.I_LOAD_SERIAL];
            AsoLoad.OnSpeedTimer(bag);
            Assert.AreEqual(reloads, serial != bagI[AsoK.I_LOAD_SERIAL]);
            Assert.AreEqual(reloads ? AsoK.L_WAIT_SLOT : local, bagI[AsoK.I_LOCAL]);
            Assert.AreEqual(pendingAfter, bagI[AsoK.I_SPEED_RELOAD_PENDING]);
            if (reloads)
            {
                Assert.AreEqual(variantPending != 0 ? AsoK.PRIO_USER : AsoK.PRIO_ACTIVE, bagI[AsoK.I_WAIT_PRIO]);
                AssertReport(bag, MEDIA, AsoK.REP_TRYING, 0);
            }
            else
            {
                Assert.AreEqual(0, bagI[AsoK.I_CMD_COUNT]);
            }
        }

        private const string PHONE = "https://example.com/phone.mp4";
        private const string SMALL = "https://example.com/small.mp4";
        private const string FAST = "https://example.com/fast.mp4";
        private const string ON_UNITY = "https://example.com/unity.mp4";

        // Track 1 of list 1 plays, with variants for Android, 720p, low latency and the Unity player. The variant of track 0 must never be picked.
        private static object[] Listed(string alt)
        {
            object[] bag = Applied(MAIN, alt, 0);
            object[] content = new object[AsoK.CT_COUNT];
            content[AsoK.CT_LIST_START] = new[] { 0, 1, 3 };
            content[AsoK.CT_VARIANT_START] = new[] { 0, 0, 1, 5 };
            content[AsoK.CT_VARIANT_URL] = new[] { new VRCUrl("https://example.com/wrong.mp4"), new VRCUrl(PHONE), new VRCUrl(SMALL), new VRCUrl(FAST), new VRCUrl(ON_UNITY) };
            content[AsoK.CT_VARIANT_RULE] = new[]
            {
                0, 1 << AsoK.PLATFORM_ANDROID, 5 << AsoRemap.VR_RES_SHIFT, AsoRemap.VR_LOW_LATENCY, AsoK.BACKEND_UNITY << AsoRemap.VR_BACKEND_SHIFT,
            };
            bag[AsoK.BAG_CONTENT] = content;
            I(bag)[AsoK.I_LIST_INDEX] = 1;
            I(bag)[AsoK.I_TRACK_INDEX] = 1;
            I(bag)[AsoK.I_ENTRY_ID] = AsoQueue.PlaylistEntryId(1, 1);
            I(bag)[AsoK.I_LOCAL_BACKEND] = AsoK.BACKEND_AVPRO;
            return bag;
        }

        private static string Picked(object[] bag)
        {
            return AsoLoad.Url(bag, I(bag)[AsoK.I_PICKED_URL_SLOT]).Get();
        }

        // SMALL has a resolution tier and also matches a viewer without a limit.
        [TestCase(AsoK.I_LOCAL_BACKEND, AsoK.BACKEND_AVPRO, SMALL)]
        [TestCase(AsoK.I_PLATFORM, AsoK.PLATFORM_ANDROID, SMALL)]
        [TestCase(AsoK.I_VARIANT_RES, 480, MAIN, Description = "the tier is above the viewer's limit")]
        [TestCase(AsoK.I_DEFAULT_RES, 480, MAIN, Description = "the creator's limit counts until the viewer chooses")]
        [TestCase(AsoK.I_VARIANT_RES, 1080, SMALL)]
        [TestCase(AsoK.I_URL_CHOICE, AsoK.URL_MAIN, MAIN)]
        [TestCase(AsoK.I_URL_CHOICE, AsoK.URL_ALT, ALT)]
        [TestCase(AsoK.I_ENTRY_ID, 77, MAIN, Description = "a queue entry that plays between two tracks has no variants")]
        [TestCase(AsoK.I_LIST_INDEX, -1, MAIN)]
        [TestCase(AsoK.I_TRACK_INDEX, 0, MAIN)]
        public void BeginLoad_PicksTheVariantOfThePlaylistEntry(int slot, int value, string expected)
        {
            object[] bag = Listed(ALT);
            I(bag)[slot] = value;
            AsoLoad.BeginLoad(bag);
            Assert.AreEqual(expected, Picked(bag));
            Assert.AreEqual(AsoUrl.Hash(expected), I(bag)[AsoK.I_URL_HASH]);
        }

        [TestCase(AsoK.PLATFORM_ANDROID, 0, 0, AsoK.BACKEND_AVPRO, PHONE)]
        [TestCase(AsoK.PLATFORM_PC, 1, 0, AsoK.BACKEND_AVPRO, FAST)]
        [TestCase(AsoK.PLATFORM_PC, 0, 1, AsoK.BACKEND_AVPRO, FAST, Description = "the creator's low latency")]
        [TestCase(AsoK.PLATFORM_PC, 0, 0, AsoK.BACKEND_UNITY, ON_UNITY)]
        [TestCase(AsoK.PLATFORM_PC, 0, 0, AsoK.BACKEND_AVPRO, MAIN)]
        public void BeginLoad_MatchesPlatformBackendAndLatency(int platform, int lowLatency, int defaultLowLatency, int backend, string expected)
        {
            object[] bag = Listed(null);
            I(bag)[AsoK.I_PLATFORM] = platform;
            I(bag)[AsoK.I_VARIANT_RES] = 480;
            I(bag)[AsoK.I_VARIANT_LOWLAT] = lowLatency;
            I(bag)[AsoK.I_DEFAULT_LOWLAT] = defaultLowLatency;
            I(bag)[AsoK.I_LOCAL_BACKEND] = backend;
            AsoLoad.BeginLoad(bag);
            Assert.AreEqual(expected, Picked(bag));
            Assert.AreEqual(backend, I(bag)[AsoK.I_PICKED_BACKEND]);
        }

        private static object[] Switched(bool byViewer, int flags)
        {
            object[] bag = Loading(MAIN, null, flags);
            Ready(bag, 0.0, 600.0);
            Assert.AreEqual(AsoK.BACKEND_AVPRO, I(bag)[AsoK.I_ACTIVE_BACKEND]);
            Clear(bag);
            if (byViewer) AsoSync.OnUser(bag, AsoK.USER_BACKEND, AsoK.BACKEND_UNITY, 0.0);
            else
            {
                I(bag)[AsoK.I_FLAGS] = flags | AsoK.BACKEND_UNITY << AsoK.F_BACKEND_HINT_SHIFT;
                AsoSync.ApplyCore(bag, true, false);
            }
            Assert.AreEqual(AsoK.BACKEND_UNITY, I(bag)[AsoK.I_ACTIVE_BACKEND]);
            Grant(bag);
            Clear(bag);
            return bag;
        }

        // The retry plan of a file tries the other backend; when that one plays, the switch has failed.
        [TestCase(true)]
        [TestCase(false)]
        public void ASwitchWhoseFileOnlyPlaysOnTheOldBackendIsReportedAndTakenBack(bool byViewer)
        {
            object[] bag = Switched(byViewer, 0);
            AsoLoad.Fail(bag, AsoK.FAIL_PLAYER);
            Assert.AreEqual(0, Raised(bag, AsoK.RAISE_SWITCH_FAILED), "the old one has not answered yet");
            AsoLoad.OnRetryTimer(bag);
            Grant(bag);
            Ready(bag, 0.0, 600.0);
            Assert.AreEqual(AsoK.BACKEND_AVPRO, I(bag)[AsoK.I_ACTIVE_BACKEND]);
            Assert.AreEqual(1, Raised(bag, AsoK.RAISE_SWITCH_FAILED));
            Assert.AreEqual(AsoK.BACKEND_AUTO, I(bag)[AsoK.I_LOCAL_BACKEND], "the next video does not try it again");
            Clear(bag);
            AsoLoad.Fail(bag, AsoK.FAIL_PLAYER);
            Assert.AreEqual(AsoK.BACKEND_UNITY, I(bag)[AsoK.I_RETRY_BACKEND], "a later failure starts the plan at the backend that played");
        }

        // These failures stop at once, so no retry returns to the old backend.
        [TestCase(true, AsoK.FAIL_UNSUPPORTED)]
        [TestCase(true, AsoK.FAIL_BLOCKED)]
        [TestCase(false, AsoK.FAIL_UNSUPPORTED)]
        [TestCase(false, AsoK.FAIL_BLOCKED)]
        public void ASwitchThatStopsGoesBackOnce(bool byViewer, int failClass)
        {
            object[] bag = Switched(byViewer, 0);
            AsoLoad.Fail(bag, failClass);
            Assert.AreEqual(AsoK.L_WAIT_SLOT, I(bag)[AsoK.I_LOCAL]);
            Assert.AreEqual(AsoK.BACKEND_AVPRO, I(bag)[AsoK.I_ACTIVE_BACKEND]);
            Assert.AreEqual(AsoK.BACKEND_AUTO, I(bag)[AsoK.I_LOCAL_BACKEND]);
            Assert.AreEqual(1, Raised(bag, AsoK.RAISE_SWITCH_FAILED));
            Assert.AreEqual(0, Raised(bag, AsoK.RAISE_ERROR), "nobody is told that the video failed");
            Grant(bag);
            AsoLoad.Fail(bag, failClass);
            Assert.AreEqual(AsoK.L_STOPPED, I(bag)[AsoK.I_LOCAL], "once");
            Assert.AreEqual(1, Raised(bag, AsoK.RAISE_SWITCH_FAILED));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ASwitchWhosePlanRunsOutGoesBackInsteadOfTryingOn(bool byViewer)
        {
            object[] bag = Switched(byViewer, 0);
            for (int load = 1; load < AsoRetry.VOD_ATTEMPTS; load++)
            {
                AsoLoad.Fail(bag, AsoK.FAIL_PLAYER);
                AsoLoad.OnRetryTimer(bag);
                Grant(bag);
            }
            Clear(bag);
            AsoLoad.Fail(bag, AsoK.FAIL_PLAYER);
            Assert.AreEqual(AsoK.L_WAIT_SLOT, I(bag)[AsoK.I_LOCAL]);
            Assert.AreEqual(AsoK.BACKEND_AVPRO, I(bag)[AsoK.I_ACTIVE_BACKEND]);
            Assert.AreEqual(1, Raised(bag, AsoK.RAISE_SWITCH_FAILED));
            Assert.AreEqual(AsoK.REP_TRYING, I(bag)[AsoK.I_REPORT_STATE], "nothing is reported before the old backend has answered");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ASwitchThatWorksStaysAndALaterFailureIsAnOrdinaryOne(bool byViewer)
        {
            object[] bag = Switched(byViewer, 0);
            Ready(bag, 0.0, 600.0);
            AsoLoad.Fail(bag, AsoK.FAIL_UNSUPPORTED);
            Assert.AreEqual(AsoK.L_STOPPED, I(bag)[AsoK.I_LOCAL]);
            Assert.AreEqual(byViewer ? AsoK.BACKEND_UNITY : AsoK.BACKEND_AUTO, I(bag)[AsoK.I_LOCAL_BACKEND]);
            Assert.AreEqual(0, Raised(bag, AsoK.RAISE_SWITCH_FAILED));
        }

        [Test]
        public void ASwitchIsForgottenWithItsMedia()
        {
            object[] bag = Switched(true, 0);
            I(bag)[AsoK.I_MEDIA_ID]++;
            ((VRCUrl[])bag[AsoK.BAG_U])[AsoK.U_MAIN] = new VRCUrl("https://example.com/another.mp4");
            AsoSync.ApplyCore(bag, false, false);
            Grant(bag);
            AsoLoad.Fail(bag, AsoK.FAIL_UNSUPPORTED);
            Assert.AreEqual(AsoK.L_STOPPED, I(bag)[AsoK.I_LOCAL]);
            Assert.AreEqual(AsoK.BACKEND_UNITY, I(bag)[AsoK.I_LOCAL_BACKEND], "the choice was not the reason");
        }

        private static int Raised(object[] bag, int kind)
        {
            int count = 0;
            for (int n = Find(bag, AsoK.CMD_RAISE, kind, ANY, ANY, 0); n >= 0; n = Find(bag, AsoK.CMD_RAISE, kind, ANY, ANY, n + 1)) count++;
            return count;
        }

        [Test]
        public void ALoadOfAVariantCarriesItsSlotAndFallsBackToThePair()
        {
            object[] bag = Listed(null);
            AsoLoad.BeginLoad(bag);
            Clear(bag);
            Grant(bag);
            Assert.AreEqual(AsoK.U_VARIANT, CommandArg(bag, AsoK.CMD_BACKEND_LOAD));
            int tries = 0;
            while (Picked(bag) == RetryText(bag) && I(bag)[AsoK.I_LOCAL] != AsoK.L_STOPPED && tries++ < 8)
            {
                AsoLoad.Fail(bag, AsoK.FAIL_PLAYER);
                if (I(bag)[AsoK.I_LOCAL] != AsoK.L_RETRY_WAIT) break;
                AsoLoad.OnRetryTimer(bag);
                Grant(bag);
            }
            Assert.AreEqual(MAIN, RetryText(bag), "a variant that does not play gives way to the URL everyone has");
        }

        private static string RetryText(object[] bag)
        {
            return AsoLoad.Url(bag, I(bag)[AsoK.I_RETRY_URL_SLOT]).Get();
        }

        private static int CommandArg(object[] bag, int command)
        {
            int[] commands = (int[])bag[AsoK.BAG_CMD_I];
            for (int i = 0; i < I(bag)[AsoK.I_CMD_COUNT]; i++)
            {
                if (commands[i * 4] == command) return commands[i * 4 + 1];
            }
            return -1;
        }

        [Test]
        public void SetReport_I24_AnUnchangedReportSendsNothing()
        {
            object[] bag = Applied();
            AsoLoad.SetReport(bag, AsoK.REP_READY, 600000);
            Assert.AreEqual(100.0, D(bag)[AsoK.D_REPORT_SENT_AT]);
            double refreshAt = D(bag)[AsoK.D_REPORT_REFRESH_AT];
            At(bag, 150.0);
            Clear(bag);
            I(bag)[AsoK.I_APPLIED_DISC_SEQ] = DISC + 1;
            AsoLoad.SetReport(bag, AsoK.REP_READY, 600000);
            Assert.AreEqual(100.0, D(bag)[AsoK.D_REPORT_SENT_AT]);
            Assert.AreEqual(refreshAt, D(bag)[AsoK.D_REPORT_REFRESH_AT]);
            Assert.AreEqual(DISC, I(bag)[AsoK.I_REPORT_DISC], "a ready report is not rewritten for a new discontinuity");
            Assert.AreEqual(0, I(bag)[AsoK.I_CMD_COUNT]);
        }

        [TestCase(AsoK.REP_READY, 600001, 0, 0, Description = "value")]
        [TestCase(AsoK.REP_ENDED, 600000, 0, 0, Description = "state")]
        [TestCase(AsoK.REP_TRYING, 0, 0, 0, Description = "state and value")]
        [TestCase(AsoK.REP_READY, 600000, 1, 0, Description = "media of the load")]
        [TestCase(AsoK.REP_READY, -1, 0, 0, Description = "became live")]
        public void SetReport_AChangedReportIsSent(int state, int value, int mediaOffset, int unused)
        {
            object[] bag = Applied();
            AsoLoad.SetReport(bag, AsoK.REP_READY, 600000);
            At(bag, 150.0);
            Clear(bag);
            I(bag)[AsoK.I_APPLIED_MEDIA_ID] += mediaOffset;
            AsoLoad.SetReport(bag, state, value);
            Assert.AreEqual(150.0, D(bag)[AsoK.D_REPORT_SENT_AT]);
            AssertReport(bag, MEDIA + mediaOffset, state, value);
            Assert.AreEqual(1, Count(bag, AsoK.CMD_SEND_REPORT));
        }

        [Test]
        public void SetReport_A11_AnEndReportIsRenewedForANewDiscontinuity()
        {
            object[] bag = Applied();
            AsoLoad.SetReport(bag, AsoK.REP_ENDED, 600000);
            Assert.AreEqual(DISC, I(bag)[AsoK.I_REPORT_DISC]);
            At(bag, 150.0);
            I(bag)[AsoK.I_APPLIED_DISC_SEQ] = DISC + 1;
            AsoLoad.SetReport(bag, AsoK.REP_ENDED, 600000);
            Assert.AreEqual(DISC + 1, I(bag)[AsoK.I_REPORT_DISC]);
            Assert.AreEqual(150.0, D(bag)[AsoK.D_REPORT_SENT_AT]);
        }

        [Test]
        public void SetReport_B4_NamesTheMediaTheLoadWasIssuedFor()
        {
            object[] bag = Loading();
            int[] bagI = I(bag);
            // The synced fields hold the next media, but it is not applied yet.
            bagI[AsoK.I_MEDIA_ID] = MEDIA + 1;
            bagI[AsoK.I_DISC_SEQ] = DISC + 1;
            AsoLoad.SetReport(bag, AsoK.REP_READY, 600000);
            AssertReport(bag, MEDIA, AsoK.REP_READY, 600000);
            Assert.AreEqual(DISC, bagI[AsoK.I_REPORT_DISC]);

            bagI[AsoK.I_LOAD_MEDIA_ID] = 0;
            bagI[AsoK.I_APPLIED_MEDIA_ID] = MEDIA + 2;
            AsoLoad.SetReport(bag, AsoK.REP_FAILED, AsoK.FAIL_INSECURE);
            AssertReport(bag, MEDIA + 2, AsoK.REP_FAILED, AsoK.FAIL_INSECURE);
        }

        [Test]
        public void SendReport_Viewer_SendsToTheOwnerAndNotesTheEpoch()
        {
            object[] bag = Applied();
            int[] bagI = I(bag);
            bagI[AsoK.I_REPORT_MEDIA_ID] = MEDIA;
            bagI[AsoK.I_REPORT_DISC] = DISC;
            bagI[AsoK.I_REPORT_STATE] = AsoK.REP_READY;
            bagI[AsoK.I_REPORT_VALUE] = 600000;
            bagI[AsoK.I_KNOWN_AUTH_ID] = 3;
            bagI[AsoK.I_KNOWN_AUTH_SEQ] = 0x00300444;
            At(bag, 200.0);
            AsoLoad.SendReport(bag);
            Assert.AreEqual(3, bagI[AsoK.I_REPORTED_AUTH_ID]);
            Assert.AreEqual(0x00300444, bagI[AsoK.I_REPORTED_AUTH_SEQ]);
            Assert.AreEqual(200.0, D(bag)[AsoK.D_REPORT_SENT_AT]);
            Assert.That(D(bag)[AsoK.D_REPORT_REFRESH_AT], Is.InRange(230.0, 237.5), "REPORT_REFRESH plus up to 25 %");
            AssertReport(bag, MEDIA, AsoK.REP_READY, 600000);
            Assert.AreEqual(1, Count(bag, AsoK.CMD_SEND_REPORT));
        }

        [Test]
        public void SendReport_RefreshJitterDiffersBetweenSends()
        {
            object[] bag = Applied();
            I(bag)[AsoK.I_REPORT_STATE] = AsoK.REP_READY;
            AsoLoad.SendReport(bag);
            double first = D(bag)[AsoK.D_REPORT_REFRESH_AT];
            AsoLoad.SendReport(bag);
            Assert.AreNotEqual(first, D(bag)[AsoK.D_REPORT_REFRESH_AT]);
        }

        [Test]
        public void SendReport_A1_WithNothingToReport_AnswersWithRepNone()
        {
            object[] bag = Applied();
            int[] bagI = I(bag);
            bagI[AsoK.I_REPORT_MEDIA_ID] = 0x00400001;
            bagI[AsoK.I_REPORT_VALUE] = 55;
            bagI[AsoK.I_REPORT_DISC] = 1;
            AsoLoad.SendReport(bag);
            AssertReport(bag, MEDIA, AsoK.REP_NONE, 0);
            Assert.AreEqual(DISC, bagI[AsoK.I_REPORT_DISC]);
            Assert.AreEqual(100.0, D(bag)[AsoK.D_REPORT_SENT_AT]);
            Assert.AreEqual(1, Count(bag, AsoK.CMD_SEND_REPORT));

            object[] empty = NewBag();
            AsoLoad.SendReport(empty);
            AssertReport(empty, 0, AsoK.REP_NONE, 0);
            Assert.AreEqual(1, Count(empty, AsoK.CMD_SEND_REPORT));
        }

        [Test]
        public void SendReport_Authority_WritesItsOwnTallyAndSendsNoEvent()
        {
            object[] bag = Applied();
            int[] bagI = I(bag);
            bagI[AsoK.I_ROLE] = AsoK.R_AUTHORITY;
            bagI[AsoK.I_OWNER_ID] = bagI[AsoK.I_LOCAL_ID];
            D(bag)[AsoK.D_REPORT_SENT_AT] = 12.0;
            AsoLoad.SetReport(bag, AsoK.REP_READY, 600000);
            AssertReport(bag, MEDIA, AsoK.REP_READY, 600000);
            Assert.AreEqual(12.0, D(bag)[AsoK.D_REPORT_SENT_AT]);
            NotEmitted(bag, AsoK.CMD_SEND_REPORT);
        }

        [Test]
        public void RekeyReport_D18_SameSourceUnderANewMediaId_MovesTheReportToIt()
        {
            object[] bag = Loading();
            int[] bagI = I(bag);
            AsoLoad.SetReport(bag, AsoK.REP_READY, 600000);
            bagI[AsoK.I_MEDIA_ID] = MEDIA + 1;
            bagI[AsoK.I_APPLIED_MEDIA_ID] = MEDIA + 1;
            bagI[AsoK.I_LOAD_MEDIA_ID] = MEDIA + 1;
            At(bag, 160.0);
            Clear(bag);
            AsoLoad.RekeyReport(bag);
            AssertReport(bag, MEDIA + 1, AsoK.REP_READY, 600000);
            Assert.AreEqual(160.0, D(bag)[AsoK.D_REPORT_SENT_AT]);
            Assert.AreEqual(1, Count(bag, AsoK.CMD_SEND_REPORT));

            At(bag, 170.0);
            AsoLoad.SetReport(bag, AsoK.REP_READY, 600000);
            Assert.AreEqual(160.0, D(bag)[AsoK.D_REPORT_SENT_AT], "the re-keyed report is the current one");
        }

        [Test]
        public void RekeyReport_WithoutAReport_DoesNothing()
        {
            object[] bag = Applied();
            I(bag)[AsoK.I_MEDIA_ID] = MEDIA + 1;
            AsoLoad.RekeyReport(bag);
            Assert.AreEqual(0, I(bag)[AsoK.I_REPORT_MEDIA_ID]);
            Assert.AreEqual(0.0, D(bag)[AsoK.D_REPORT_SENT_AT]);
            Assert.AreEqual(0, I(bag)[AsoK.I_CMD_COUNT]);
        }

        [TestCase(AsoK.REP_READY, AsoK.F_START_PENDING, AsoK.L_HOLD, AsoK.PHASE_LOADING, 1.99, false)]
        [TestCase(AsoK.REP_READY, AsoK.F_START_PENDING, AsoK.L_HOLD, AsoK.PHASE_LOADING, 2.0, true, Description = "ready, start pending")]
        [TestCase(AsoK.REP_READY, 0, AsoK.L_PLAYING, AsoK.PHASE_PLAYING, 20.0, false, Description = "ready, started: only the refresh")]
        [TestCase(AsoK.REP_ENDED, 0, AsoK.L_ENDED, AsoK.PHASE_PLAYING, 1.99, false)]
        [TestCase(AsoK.REP_ENDED, 0, AsoK.L_ENDED, AsoK.PHASE_PLAYING, 2.0, true, Description = "an end vote is repeated until the media is advanced")]
        [TestCase(AsoK.REP_ENDED, 0, AsoK.L_HOLD, AsoK.PHASE_PLAYING, 20.0, false, Description = "no longer at the end")]
        [TestCase(AsoK.REP_FAILED, 0, AsoK.L_STOPPED, AsoK.PHASE_PLAYING, 9.99, false)]
        [TestCase(AsoK.REP_FAILED, 0, AsoK.L_STOPPED, AsoK.PHASE_PLAYING, 10.0, true, Description = "a failure is repeated while the media is wanted")]
        [TestCase(AsoK.REP_FAILED, 0, AsoK.L_STOPPED, AsoK.PHASE_LOADING, 10.0, true)]
        [TestCase(AsoK.REP_TRYING, 0, AsoK.L_WAIT_SLOT, AsoK.PHASE_PLAYING, 20.0, false)]
        [TestCase(AsoK.REP_TRYING, AsoK.F_START_PENDING, AsoK.L_LOADING, AsoK.PHASE_LOADING, 20.0, false)]
        [TestCase(AsoK.REP_READY, AsoK.F_START_PENDING, AsoK.L_HOLD, AsoK.PHASE_IDLE, 20.0, false, Description = "nothing is repeated outside LOADING and PLAYING")]
        [TestCase(AsoK.REP_ENDED, 0, AsoK.L_ENDED, AsoK.PHASE_ENDED, 20.0, false)]
        [TestCase(AsoK.REP_FAILED, 0, AsoK.L_STOPPED, AsoK.PHASE_FAILED, 20.0, false)]
        [TestCase(AsoK.REP_NONE, AsoK.F_START_PENDING, AsoK.L_NONE, AsoK.PHASE_PLAYING, 20.0, false, Description = "no report")]
        public void ReportRepeat_V15_RepeatsTheReportADecisionWaitsFor(int state, int flags, int local, int phase, double age, bool sent)
        {
            object[] bag = Applied(MAIN, null, flags);
            int[] bagI = I(bag);
            bagI[AsoK.I_PHASE] = phase;
            bagI[AsoK.I_LOCAL] = local;
            bagI[AsoK.I_REPORT_STATE] = state;
            bagI[AsoK.I_REPORT_MEDIA_ID] = MEDIA;
            bagI[AsoK.I_REPORT_DISC] = DISC;
            D(bag)[AsoK.D_REPORT_SENT_AT] = 100.0;
            D(bag)[AsoK.D_REPORT_REFRESH_AT] = 100.0 + 30.0;
            At(bag, 100.0 + age);
            AsoLoad.ReportRepeat(bag);
            Assert.AreEqual(sent ? 100.0 + age : 100.0, D(bag)[AsoK.D_REPORT_SENT_AT]);
            Assert.AreEqual(sent ? 1 : 0, Count(bag, AsoK.CMD_SEND_REPORT));
        }

        [TestCase(AsoK.REP_READY, AsoK.PHASE_PLAYING, 29.99, false)]
        [TestCase(AsoK.REP_READY, AsoK.PHASE_PLAYING, 30.0, true)]
        [TestCase(AsoK.REP_TRYING, AsoK.PHASE_LOADING, 30.0, true)]
        [TestCase(AsoK.REP_ENDED, AsoK.PHASE_PLAYING, 30.0, true)]
        [TestCase(AsoK.REP_READY, AsoK.PHASE_ENDED, 300.0, false)]
        [TestCase(AsoK.REP_NONE, AsoK.PHASE_PLAYING, 300.0, false)]
        public void ReportRepeat_V15_RefreshesEveryReportWhileMediaIsWanted(int state, int phase, double age, bool sent)
        {
            object[] bag = Applied();
            int[] bagI = I(bag);
            bagI[AsoK.I_PHASE] = phase;
            bagI[AsoK.I_LOCAL] = AsoK.L_PLAYING;
            bagI[AsoK.I_REPORT_STATE] = state;
            bagI[AsoK.I_REPORT_DISC] = DISC;
            D(bag)[AsoK.D_REPORT_SENT_AT] = 100.0;
            D(bag)[AsoK.D_REPORT_REFRESH_AT] = 130.0;
            At(bag, 100.0 + age);
            AsoLoad.ReportRepeat(bag);
            Assert.AreEqual(sent ? 100.0 + age : 100.0, D(bag)[AsoK.D_REPORT_SENT_AT]);
            if (sent) Assert.Greater(D(bag)[AsoK.D_REPORT_REFRESH_AT], 100.0 + age + 29.99);
        }

        [TestCase(AsoK.REP_READY, AsoK.PHASE_PLAYING, 1)]
        [TestCase(AsoK.REP_READY, AsoK.PHASE_LOADING, 1)]
        [TestCase(AsoK.REP_READY, AsoK.PHASE_ENDED, 1, Description = "its tally counts again when the media is resumed")]
        [TestCase(AsoK.REP_ENDED, AsoK.PHASE_PLAYING, 0, Description = "an end belongs to the discontinuity it was reached in")]
        [TestCase(AsoK.REP_TRYING, AsoK.PHASE_PLAYING, 0)]
        [TestCase(AsoK.REP_FAILED, AsoK.PHASE_PLAYING, 0)]
        public void ReportRepeat_AReadyClientReportsOnceForADiscontinuityItAppliedWithoutLoading(int state, int phase, int sent)
        {
            object[] bag = Applied();
            int[] bagI = I(bag);
            bagI[AsoK.I_PHASE] = phase;
            bagI[AsoK.I_LOCAL] = AsoK.L_PLAYING;
            bagI[AsoK.I_REPORT_STATE] = state;
            bagI[AsoK.I_REPORT_MEDIA_ID] = MEDIA;
            bagI[AsoK.I_REPORT_DISC] = DISC - 1;
            D(bag)[AsoK.D_REPORT_SENT_AT] = 100.0;
            D(bag)[AsoK.D_REPORT_REFRESH_AT] = 130.0;
            At(bag, 100.5);
            AsoLoad.ReportRepeat(bag);
            Assert.AreEqual(sent, Count(bag, AsoK.CMD_SEND_REPORT));
            Assert.AreEqual(sent == 1 ? DISC : DISC - 1, bagI[AsoK.I_REPORT_DISC]);
            Clear(bag);
            At(bag, 101.0);
            AsoLoad.ReportRepeat(bag);
            Assert.AreEqual(0, Count(bag, AsoK.CMD_SEND_REPORT), "once for each discontinuity");
        }

        [Test]
        public void ReportRepeat_Authority_SendsNothing()
        {
            object[] bag = Applied(MAIN, null, AsoK.F_START_PENDING);
            int[] bagI = I(bag);
            bagI[AsoK.I_ROLE] = AsoK.R_AUTHORITY;
            bagI[AsoK.I_PHASE] = AsoK.PHASE_LOADING;
            bagI[AsoK.I_REPORT_STATE] = AsoK.REP_READY;
            D(bag)[AsoK.D_REPORT_SENT_AT] = 1.0;
            AsoLoad.ReportRepeat(bag);
            Assert.AreEqual(1.0, D(bag)[AsoK.D_REPORT_SENT_AT]);
            Assert.AreEqual(0, bagI[AsoK.I_CMD_COUNT]);
        }

        [Test]
        public void ReportRepeat_I24_ARepeatSendsTheSameReport()
        {
            object[] bag = Applied(MAIN, null, AsoK.F_START_PENDING);
            int[] bagI = I(bag);
            bagI[AsoK.I_PHASE] = AsoK.PHASE_LOADING;
            AsoLoad.SetReport(bag, AsoK.REP_READY, 600000);
            for (int tick = 1; tick <= 8; tick++)
            {
                At(bag, 100.0 + tick * 0.5);
                Clear(bag);
                AsoLoad.ReportRepeat(bag);
                Assert.AreEqual(tick % 4 == 0 ? 1 : 0, Count(bag, AsoK.CMD_SEND_REPORT), "tick " + tick);
                AssertReport(bag, MEDIA, AsoK.REP_READY, 600000);
            }
        }

        [TestCase(AsoK.L_PLAYING, AsoK.BACKEND_AVPRO, double.NaN, 0.0, 0.0, true, Description = "AVPro without a duration")]
        [TestCase(AsoK.L_HOLD, AsoK.BACKEND_AVPRO, double.PositiveInfinity, 0.0, 0.0, true)]
        [TestCase(AsoK.L_ENDED, AsoK.BACKEND_AVPRO, 0.0, AsoK.NO_TIME, 0.0, true)]
        [TestCase(AsoK.L_PLAYING, AsoK.BACKEND_AVPRO, 0.0, 600.0, 0.0, false, Description = "a backend that lost its media")]
        [TestCase(AsoK.L_PLAYING, AsoK.BACKEND_AVPRO, -1.0, 600.0, 0.0, true)]
        [TestCase(AsoK.L_PLAYING, AsoK.BACKEND_UNITY, double.NaN, 0.0, 0.0, false, Description = "the Unity player has no streams")]
        [TestCase(AsoK.L_PLAYING, AsoK.BACKEND_UNITY, 0.0, 600.0, 0.0, false)]
        [TestCase(AsoK.L_PLAYING, AsoK.BACKEND_UNITY, double.NaN, 600.0, 0.0, false)]
        [TestCase(AsoK.L_PLAYING, AsoK.BACKEND_AVPRO, 600.0, 600.0, 0.0, false, Description = "an ordinary file")]
        [TestCase(AsoK.L_PLAYING, AsoK.BACKEND_AVPRO, 600.5, 600.0, 0.0, false, Description = "a corrected value")]
        [TestCase(AsoK.L_PLAYING, AsoK.BACKEND_AVPRO, 600.51, 600.0, 0.0, true, Description = "the duration grows")]
        [TestCase(AsoK.L_PLAYING, AsoK.BACKEND_UNITY, 700.0, 600.0, 0.0, true)]
        [TestCase(AsoK.L_PLAYING, AsoK.BACKEND_AVPRO, 500.0, 600.0, 0.0, false, Description = "a shrinking duration is not live")]
        [TestCase(AsoK.L_PLAYING, AsoK.BACKEND_AVPRO, 600.0, 600.0, 595.0, true, Description = "ready at the live edge")]
        [TestCase(AsoK.L_PLAYING, AsoK.BACKEND_AVPRO, 600.0, 600.0, 590.01, true)]
        [TestCase(AsoK.L_PLAYING, AsoK.BACKEND_AVPRO, 600.0, 600.0, 590.0, false, Description = "LIVE_EDGE away from the end")]
        [TestCase(AsoK.L_PLAYING, AsoK.BACKEND_AVPRO, 8.0, 8.0, 1.0, false, Description = "a short clip at its start")]
        [TestCase(AsoK.L_PLAYING, AsoK.BACKEND_AVPRO, 8.0, 8.0, 1.01, true)]
        [TestCase(AsoK.L_PLAYING, AsoK.BACKEND_AVPRO, 600.0, AsoK.NO_TIME, 595.0, false, Description = "no duration latched yet")]
        [TestCase(AsoK.L_PLAYING, AsoK.BACKEND_AVPRO, 600.0, 0.0, 595.0, false, Description = "a zeroed bag")]
        [TestCase(AsoK.L_LOADING, AsoK.BACKEND_AVPRO, double.NaN, 600.0, 595.0, false, Description = "nothing is observed before ready")]
        [TestCase(AsoK.L_WAIT_SLOT, AsoK.BACKEND_AVPRO, 900.0, 600.0, 595.0, false)]
        [TestCase(AsoK.L_NONE, AsoK.BACKEND_AVPRO, double.NaN, 0.0, 0.0, false)]
        [TestCase(AsoK.L_RETRY_WAIT, AsoK.BACKEND_AVPRO, double.NaN, 0.0, 0.0, false)]
        [TestCase(AsoK.L_STOPPED, AsoK.BACKEND_AVPRO, double.NaN, 0.0, 0.0, false)]
        public void ObservesLive_A12_B11a(int local, int backend, double sampleDur, double durAtReady, double posAtReady, bool expected)
        {
            object[] bag = NewBag();
            I(bag)[AsoK.I_LOCAL] = local;
            I(bag)[AsoK.I_LOAD_MEDIA_ID] = MEDIA;
            I(bag)[AsoK.I_ACTIVE_BACKEND] = backend;
            D(bag)[AsoK.D_SAMPLE_DUR] = sampleDur;
            D(bag)[AsoK.D_DUR_AT_READY] = durAtReady;
            D(bag)[AsoK.D_POS_AT_READY] = posAtReady;
            Assert.AreEqual(expected, AsoLoad.ObservesLive(bag));
        }

        [TestCase(AsoK.F_LIVE_HINT, 0.0, 600.0, true, Description = "hint")]
        [TestCase(0, -1.0, 600.0, true, Description = "the shared duration says live")]
        [TestCase(0, 600.0, double.NaN, true, Description = "this client's own observation, whatever the shared duration says")]
        [TestCase(0, 0.0, double.PositiveInfinity, true)]
        [TestCase(0, 600.0, 600.0, false)]
        [TestCase(0, 0.0, 600.0, false, Description = "unknown is not live")]
        [TestCase(AsoK.F_PAUSED | AsoK.F_REPEAT_MASK, 600.0, 600.0, false)]
        public void LocalLive_V05_I17_HintSharedDurationOrOwnObservation(int flags, double duration, double sampleDur, bool expected)
        {
            object[] bag = NewBag();
            I(bag)[AsoK.I_FLAGS] = flags;
            I(bag)[AsoK.I_LOCAL] = AsoK.L_PLAYING;
            I(bag)[AsoK.I_ACTIVE_BACKEND] = AsoK.BACKEND_AVPRO;
            D(bag)[AsoK.D_DURATION] = duration;
            D(bag)[AsoK.D_SAMPLE_DUR] = sampleDur;
            D(bag)[AsoK.D_DUR_AT_READY] = 600.0;
            Assert.AreEqual(expected, AsoLoad.LocalLive(bag));
        }

        [Test]
        public void Scenario_V05_I17_ReadyAtTheLiveEdgeOfADvrWindow_IsLiveFromTheStepItBecameReady()
        {
            object[] bag = Loading("https://example.com/stream", null, 0);
            D(bag)[AsoK.D_DURATION] = 3600.0;
            Ready(bag, 3594.0, 3600.0);
            Assert.AreEqual(3594.0, D(bag)[AsoK.D_POS_AT_READY]);
            Assert.IsTrue(AsoLoad.ObservesLive(bag));
            Assert.IsTrue(AsoLoad.LocalLive(bag));
            Assert.AreEqual(-1, AsoLoad.DurationReport(bag));
            NotEmitted(bag, AsoK.CMD_BACKEND_SEEK);
        }

        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        [TestCase(double.NegativeInfinity)]
        [TestCase(0.0)]
        [TestCase(-5.0)]
        public void LatchDuration_V06_I23_IgnoresASampleThatIsNotFiniteAndPositive(double sampleDur)
        {
            object[] bag = NewBag();
            D(bag)[AsoK.D_SAMPLE_DUR] = sampleDur;
            AsoLoad.LatchDuration(bag);
            Assert.AreEqual(AsoK.NO_TIME, D(bag)[AsoK.D_DUR_AT_READY]);
            Assert.AreEqual(0.0, D(bag)[AsoK.D_LOCAL_DURATION]);

            D(bag)[AsoK.D_DUR_AT_READY] = 600.0;
            D(bag)[AsoK.D_LOCAL_DURATION] = 600.0;
            AsoLoad.LatchDuration(bag);
            Assert.AreEqual(600.0, D(bag)[AsoK.D_DUR_AT_READY]);
            Assert.AreEqual(600.0, D(bag)[AsoK.D_LOCAL_DURATION]);
        }

        [TestCase(AsoK.NO_TIME)]
        [TestCase(0.0)]
        public void LatchDuration_V06_TheFirstUsableSampleSetsBothValues(double unset)
        {
            object[] bag = NewBag();
            D(bag)[AsoK.D_DUR_AT_READY] = unset;
            D(bag)[AsoK.D_SAMPLE_DUR] = 123.4;
            AsoLoad.LatchDuration(bag);
            Assert.AreEqual(123.4, D(bag)[AsoK.D_DUR_AT_READY]);
            Assert.AreEqual(123.4, D(bag)[AsoK.D_LOCAL_DURATION]);
        }

        [TestCase(600.4, AsoK.L_PLAYING, 600.0, Description = "within half a second: unchanged")]
        [TestCase(599.5, AsoK.L_PLAYING, 600.0)]
        [TestCase(599.4, AsoK.L_PLAYING, 599.4, Description = "the backend corrected its value")]
        [TestCase(300.0, AsoK.L_HOLD, 300.0)]
        [TestCase(700.0, AsoK.L_PLAYING, 600.0, Description = "a growing duration is a stream, not a correction")]
        [TestCase(700.0, AsoK.L_LOADING, 700.0, Description = "nothing is observed before ready")]
        public void LatchDuration_LaterSamplesRefreshTheLocalDurationOnly(double sampleDur, int local, double expected)
        {
            object[] bag = NewBag();
            I(bag)[AsoK.I_LOCAL] = local;
            I(bag)[AsoK.I_ACTIVE_BACKEND] = AsoK.BACKEND_UNITY;
            D(bag)[AsoK.D_DUR_AT_READY] = 600.0;
            D(bag)[AsoK.D_LOCAL_DURATION] = 600.0;
            D(bag)[AsoK.D_SAMPLE_DUR] = sampleDur;
            AsoLoad.LatchDuration(bag);
            Assert.AreEqual(600.0, D(bag)[AsoK.D_DUR_AT_READY]);
            Assert.AreEqual(expected, D(bag)[AsoK.D_LOCAL_DURATION]);
        }

        [TestCase(0.0, 0)]
        [TestCase(600.0, 600000)]
        [TestCase(0.0004, 0)]
        [TestCase(12.3456, 12345)]
        [TestCase(1e12, int.MaxValue)]
        [TestCase(double.PositiveInfinity, int.MaxValue)]
        [TestCase(double.NaN, 0)]
        public void DurationReport_IsMillisecondsThroughToIntSat(double localDuration, int expected)
        {
            object[] bag = NewBag();
            I(bag)[AsoK.I_LOCAL] = AsoK.L_PLAYING;
            I(bag)[AsoK.I_ACTIVE_BACKEND] = AsoK.BACKEND_UNITY;
            D(bag)[AsoK.D_LOCAL_DURATION] = localDuration;
            D(bag)[AsoK.D_SAMPLE_DUR] = 600.0;
            Assert.AreEqual(expected, AsoLoad.DurationReport(bag));
        }

        [Test]
        public void DurationReport_ObservedLive_IsMinusOne()
        {
            object[] bag = NewBag();
            I(bag)[AsoK.I_LOCAL] = AsoK.L_PLAYING;
            I(bag)[AsoK.I_ACTIVE_BACKEND] = AsoK.BACKEND_AVPRO;
            D(bag)[AsoK.D_LOCAL_DURATION] = 600.0;
            D(bag)[AsoK.D_SAMPLE_DUR] = double.PositiveInfinity;
            Assert.AreEqual(-1, AsoLoad.DurationReport(bag));
        }

        [Test]
        public void LiveCheck_V06_ADurationThatArrivesAfterReady_ReachesTheReport()
        {
            object[] bag = Held(AsoK.L_PLAYING, 0);
            int[] bagI = I(bag);
            D(bag)[AsoK.D_DUR_AT_READY] = AsoK.NO_TIME;
            D(bag)[AsoK.D_LOCAL_DURATION] = 0.0;
            bagI[AsoK.I_LOCAL_LIVE] = 0;
            bagI[AsoK.I_REPORT_STATE] = AsoK.REP_READY;
            bagI[AsoK.I_REPORT_VALUE] = 0;
            bagI[AsoK.I_REPORT_MEDIA_ID] = MEDIA;
            bagI[AsoK.I_ACTIVE_BACKEND] = AsoK.BACKEND_UNITY;
            D(bag)[AsoK.D_SAMPLE_DUR] = 300.0;
            At(bag, 100.3);
            AsoLoad.LiveCheck(bag);
            Assert.AreEqual(300.0, D(bag)[AsoK.D_LOCAL_DURATION]);
            AssertReport(bag, MEDIA, AsoK.REP_READY, 300000);
            Assert.AreEqual(100.3, D(bag)[AsoK.D_REPORT_SENT_AT]);

            At(bag, 100.8);
            Clear(bag);
            AsoLoad.LiveCheck(bag);
            Assert.AreEqual(100.3, D(bag)[AsoK.D_REPORT_SENT_AT], "an unchanged duration sends nothing");
            Assert.AreEqual(0, bagI[AsoK.I_CMD_COUNT]);
        }

        [TestCase(AsoK.REP_TRYING)]
        [TestCase(AsoK.REP_FAILED)]
        [TestCase(AsoK.REP_NONE)]
        public void LiveCheck_OnlyAReadyOrEndedReportCarriesADuration(int state)
        {
            object[] bag = Held(AsoK.L_PLAYING, 0);
            int[] bagI = I(bag);
            bagI[AsoK.I_LOCAL_LIVE] = 0;
            bagI[AsoK.I_ACTIVE_BACKEND] = AsoK.BACKEND_UNITY;
            bagI[AsoK.I_REPORT_STATE] = state;
            bagI[AsoK.I_REPORT_VALUE] = 0;
            D(bag)[AsoK.D_REPORT_SENT_AT] = 1.0;
            AsoLoad.LiveCheck(bag);
            Assert.AreEqual(state, bagI[AsoK.I_REPORT_STATE]);
            Assert.AreEqual(0, bagI[AsoK.I_REPORT_VALUE]);
            Assert.AreEqual(1.0, D(bag)[AsoK.D_REPORT_SENT_AT]);
        }

        [Test]
        public void LiveCheck_V05_AChangedObservation_ReappliesTheAnchorBeforeAnyReport()
        {
            object[] bag = Held(AsoK.L_PLAYING, 0);
            int[] bagI = I(bag);
            bagI[AsoK.I_ACTIVE_BACKEND] = AsoK.BACKEND_UNITY;
            bagI[AsoK.I_LOCAL_LIVE] = 0;
            bagI[AsoK.I_REPORT_STATE] = AsoK.REP_READY;
            bagI[AsoK.I_REPORT_VALUE] = 600000;
            bagI[AsoK.I_REPORT_MEDIA_ID] = MEDIA;
            D(bag)[AsoK.D_SAMPLE_DUR] = 650.0;
            AsoLoad.LiveCheck(bag);
            Assert.IsTrue(AsoLoad.LocalLive(bag));
            Assert.AreEqual(600.0, D(bag)[AsoK.D_LOCAL_DURATION]);
            // ApplyDiscontinuity owns the report of this step: -1 when it sent one, unchanged when it did not.
            Assert.That(bagI[AsoK.I_REPORT_VALUE], Is.EqualTo(600000).Or.EqualTo(-1));
        }

        private static object[] NewSched()
        {
            object[] sched = new object[AsoSchedCore.S_COUNT];
            AsoSchedCore.Init(sched);
            return sched;
        }

        // Runs one AsoLoad call and passes its commands to the scheduler, as the shell does.
        private static void Call(object[] bag, object[] sched, System.Action call)
        {
            Clear(bag);
            call();
            Execute(bag, sched);
        }

        private static void Execute(object[] bag, object[] sched)
        {
            int[] cmd = (int[])bag[AsoK.BAG_CMD_I];
            double now = D(bag)[AsoK.D_NOW_LOCAL];
            for (int n = 0; n < I(bag)[AsoK.I_CMD_COUNT]; n++)
            {
                int code = cmd[n * 4];
                if (code == AsoK.CMD_LOAD_REQUEST)
                {
                    AsoSchedCore.Request(sched, now, 1, cmd[n * 4 + 3], cmd[n * 4 + 1], 0.0, I(bag)[AsoK.I_URL_HASH],
                        (cmd[n * 4 + 2] & AsoK.LOAD_IS_RETRY) != 0, Value(bag, n), (cmd[n * 4 + 2] & AsoK.LOAD_ENSURE_ONLY) != 0);
                }
                else if (code == AsoK.CMD_LOAD_CANCEL) AsoSchedCore.Cancel(sched, 1, cmd[n * 4 + 1]);
                else if (code == AsoK.CMD_SLOT_RESULT) AsoSchedCore.ReportResult(sched, now, 1, cmd[n * 4 + 1], cmd[n * 4 + 2]);
            }
        }

        // Returns false when nothing is waiting.
        private static bool PumpAndGrant(object[] bag, object[] sched)
        {
            double at = ((double[])sched[AsoSchedCore.S_D])[AsoSchedCore.SD_NEXT_PUMP_AT];
            if (at == AsoSchedCore.NONE) return false;
            if (at > D(bag)[AsoK.D_NOW_LOCAL]) At(bag, at);
            int granted = AsoSchedCore.Pump(sched, D(bag)[AsoK.D_NOW_LOCAL]);
            Assert.GreaterOrEqual(granted, 0);
            int serial = I(bag)[AsoK.I_LOAD_SERIAL];
            Call(bag, sched, () => AsoLoad.OnSlotGranted(bag, ((int[])sched[AsoSchedCore.S_KEY])[granted]));
            Assert.AreEqual(AsoK.L_LOADING, I(bag)[AsoK.I_LOCAL], "the grant was declined");
            Assert.AreNotEqual(serial, I(bag)[AsoK.I_LOAD_SERIAL]);
            Assert.AreEqual(D(bag)[AsoK.D_NOW_LOCAL], D(bag)[AsoK.D_LOAD_ISSUED_AT]);
            Assert.AreEqual(1, Count(bag, AsoK.CMD_BACKEND_LOAD));
            return true;
        }

        // Delay of the waiting retry: from its timer command, or else the longest backoff for that attempt.
        private static double RetryDelay(object[] bag)
        {
            int timer = Find(bag, AsoK.CMD_TIMER, AsoK.T_RETRY, ANY, ANY, 0);
            if (timer >= 0) return Value(bag, timer);
            int[] bagI = I(bag);
            if (bagI[AsoK.I_LOCAL_FAIL_CLASS] == AsoK.FAIL_RATE_LIMITED && bagI[AsoK.I_RATE_LIMITED_RUN] <= AsoRetry.RATE_LIMITED_FREE) return 0.0;
            return AsoRetry.Delay(AsoK.PLAN_RETRY | ((bagI[AsoK.I_ATTEMPT] - 1) << AsoK.PLAN_BACKOFF_SHIFT), 1.0);
        }

        [Test]
        public void Scenario_A7_TwoMediaChangesInsideTheDebounce_SpendOneSlotOnTheSecondUrl()
        {
            object[] sched = NewSched();
            object[] bag = Applied();
            Call(bag, sched, () => AsoLoad.BeginLoad(bag));

            At(bag, 100.1);
            ((VRCUrl[])bag[AsoK.BAG_U])[AsoK.U_MAIN] = new VRCUrl("https://example.com/b.mp4");
            I(bag)[AsoK.I_MEDIA_ID] = MEDIA + 1;
            Call(bag, sched, () => AsoLoad.InvalidateLoad(bag));
            I(bag)[AsoK.I_REPORT_STATE] = AsoK.REP_NONE;
            Remember(bag);
            I(bag)[AsoK.I_LOCAL] = AsoK.L_NONE;
            Call(bag, sched, () => AsoLoad.BeginLoad(bag));
            Assert.AreEqual(1, ((int[])sched[AsoSchedCore.S_I])[AsoSchedCore.SI_PENDING]);

            Assert.IsTrue(PumpAndGrant(bag, sched));
            Assert.AreEqual(100.4, D(bag)[AsoK.D_NOW_LOCAL], 1e-9, "the debounce of the second request, not a 5 s wait");
            Assert.AreEqual(MEDIA + 1, I(bag)[AsoK.I_LOAD_MEDIA_ID]);
            Assert.AreEqual(AsoUrl.Hash("https://example.com/b.mp4"), I(bag)[AsoK.I_URL_HASH]);
            Assert.IsFalse(PumpAndGrant(bag, sched));
        }

        [Test]
        public void Scenario_I6_TheWholeRetryPlanThroughTheScheduler_NeverLoadsTwiceWithinFiveSeconds()
        {
            foreach (int failClass in new[] { AsoK.FAIL_RATE_LIMITED, AsoK.FAIL_PLAYER, AsoK.FAIL_TIMEOUT, AsoK.FAIL_INVALID, AsoK.FAIL_BLOCKED })
            {
                object[] sched = NewSched();
                object[] bag = Applied(MAIN, ALT, 0);
                Call(bag, sched, () => AsoLoad.BeginLoad(bag));
                double lastLoad = double.NegativeInfinity;
                int loads = 0;
                while (true)
                {
                    Assert.Less(loads, 16, "class " + failClass);
                    Assert.IsTrue(PumpAndGrant(bag, sched), "class " + failClass + " waits for a grant that never comes");
                    Assert.GreaterOrEqual(D(bag)[AsoK.D_NOW_LOCAL] - lastLoad, 5.0, "class " + failClass + ", load " + loads);
                    lastLoad = D(bag)[AsoK.D_NOW_LOCAL];
                    loads++;

                    At(bag, lastLoad + (failClass == AsoK.FAIL_TIMEOUT ? AsoK.DEF_LOAD_TIMEOUT : 0.2));
                    Call(bag, sched, () => AsoLoad.Fail(bag, failClass));
                    if (I(bag)[AsoK.I_REPORT_STATE] == AsoK.REP_FAILED) break;
                    At(bag, D(bag)[AsoK.D_NOW_LOCAL] + RetryDelay(bag));
                    Call(bag, sched, () => AsoLoad.OnRetryTimer(bag));
                }
                Assert.IsFalse(PumpAndGrant(bag, sched), "nothing is asked before the next retry");
                int expected = failClass == AsoK.FAIL_RATE_LIMITED ? 10 : failClass == AsoK.FAIL_INVALID ? 3 : failClass == AsoK.FAIL_BLOCKED ? 2 : 4;
                Assert.AreEqual(expected, loads, "class " + failClass);
                if (failClass == AsoK.FAIL_TIMEOUT)
                {
                    Assert.LessOrEqual(D(bag)[AsoK.D_NOW_LOCAL] - 100.0, AsoRetry.PlanSeconds(AsoK.DEF_LOAD_TIMEOUT, AsoSchedCore.INTERVAL), "the plan fits inside PlanSeconds");
                }
            }
        }

        [Test]
        public void Scenario_ReloadWhileLoading_TheSupersededLoadDoesNotBlockTheNewOne()
        {
            object[] sched = NewSched();
            object[] bag = Applied();
            Call(bag, sched, () => AsoLoad.BeginLoad(bag));
            Assert.IsTrue(PumpAndGrant(bag, sched));
            int serial = I(bag)[AsoK.I_LOAD_SERIAL];

            At(bag, 102.0);
            Call(bag, sched, () => AsoLoad.Reload(bag, AsoK.PRIO_USER));
            Call(bag, sched, () => AsoLoad.OnBackendReady(bag, serial, 16, 9));
            Assert.AreEqual(AsoK.L_WAIT_SLOT, I(bag)[AsoK.I_LOCAL]);
            Assert.IsTrue(PumpAndGrant(bag, sched));
            Assert.AreEqual(100.3 + AsoSchedCore.INTERVAL, D(bag)[AsoK.D_NOW_LOCAL], 1e-9, "the next slot, not LOAD_TIMEOUT");
        }
    }
}
