using System.Collections.Generic;
using Asoyon.Core;
using NUnit.Framework;
using VRC.SDKBase;

namespace Asoyon.Tests
{
    // One client driven through Post and Step, the way the pump drives it.
    internal sealed class KernelRig
    {
        public const int Me = 2;
        public const int Other = 1;

        public readonly object[] Bag = new object[AsoK.BAG_COUNT];
        public readonly int[] ArgI = new int[AsoK.ARG_I];
        public readonly double[] ArgD = new double[AsoK.ARG_D];
        public readonly object[] ArgO = new object[AsoK.ARG_O];
        public readonly int[] CmdI = new int[AsoK.CMD_CAP * 4];
        public readonly double[] CmdD = new double[AsoK.CMD_CAP];
        public readonly object[] CmdO = new object[AsoK.CMD_CAP];
        public readonly List<int[]> Log = new List<int[]>();
        public readonly List<double> LogD = new List<double>();
        public double Now = 100.0;
        public double Server = 5000.0;
        public int Owner = Other;
        public double SamplePos;
        public double SampleDur;
        public int SampleFlags = AsoK.SAMPLE_SETTLED;
        public int Count;

        public KernelRig(int localId = Me)
        {
            AsoKernel.Init(Bag, localId, 777);
        }

        public int[] I { get { return (int[])Bag[AsoK.BAG_I]; } }
        public double[] D { get { return (double[])Bag[AsoK.BAG_D]; } }
        public double[] Cfg { get { return (double[])Bag[AsoK.BAG_CFG_D]; } }

        public void Clear()
        {
            System.Array.Clear(ArgI, 0, ArgI.Length);
            System.Array.Clear(ArgD, 0, ArgD.Length);
            System.Array.Clear(ArgO, 0, ArgO.Length);
        }

        public bool Post(int ev, int i0 = 0, int i1 = 0, int i2 = 0, int i3 = 0, int i4 = 0, double d0 = 0.0)
        {
            Clear();
            ArgI[0] = i0;
            ArgI[1] = i1;
            ArgI[2] = i2;
            ArgI[3] = i3;
            ArgI[4] = i4;
            ArgD[0] = d0;
            return AsoKernel.Post(Bag, ev, ArgI, ArgD, ArgO);
        }

        public int Step(double dt = 0.0)
        {
            Now += dt;
            Server += dt;
            Count = AsoKernel.Step(Bag, Server, Now, Owner, SamplePos, SampleDur, SampleFlags, CmdI, CmdD, CmdO);
            for (int n = 0; n < Count; n++)
            {
                Log.Add(new[] { CmdI[n * 4], CmdI[n * 4 + 1], CmdI[n * 4 + 2], CmdI[n * 4 + 3] });
                LogD.Add(CmdD[n]);
            }
            return Count;
        }

        public int Send(int ev, int i0 = 0, int i1 = 0, int i2 = 0, int i3 = 0, int i4 = 0, double d0 = 0.0, double dt = 0.0)
        {
            Assert.IsTrue(Post(ev, i0, i1, i2, i3, i4, d0), "event " + ev + " was refused");
            return Step(dt);
        }

        public void Tick(double dt)
        {
            double interval = AsoKernel.TickInterval(Bag);
            Send(AsoK.EV_TIMER, AsoK.T_TICK, 0, 0, 0, 0, interval, dt);
        }

        public void Roster(params int[] ids)
        {
            Clear();
            ArgI[0] = ids.Length;
            ArgO[0] = ids;
            ArgO[1] = new int[ids.Length];
            Assert.IsTrue(AsoKernel.Post(Bag, AsoK.EV_ROSTER, ArgI, ArgD, ArgO));
            Step();
        }

        // The commands of the last step with this code, as (i0, i1, i2).
        public List<int[]> Last(int code)
        {
            List<int[]> found = new List<int[]>();
            for (int n = 0; n < Count; n++)
            {
                if (CmdI[n * 4] == code) found.Add(new[] { CmdI[n * 4 + 1], CmdI[n * 4 + 2], CmdI[n * 4 + 3] });
            }
            return found;
        }

        public int Total(int code, int i0 = int.MinValue)
        {
            int total = 0;
            foreach (int[] cmd in Log)
            {
                if (cmd[0] == code && (i0 == int.MinValue || cmd[1] == i0)) total++;
            }
            return total;
        }

        // Alone in the instance: boots it after SETTLE_FALLBACK and acts as its confirmed authority.
        public static KernelRig Solo()
        {
            KernelRig rig = new KernelRig();
            rig.Owner = Me;
            rig.Send(AsoK.EV_INIT);
            rig.Roster(Me);
            for (int i = 0; i < 5 && rig.I[AsoK.I_ROLE] != AsoK.R_AUTHORITY; i++) rig.Tick(2.0);
            Assert.AreEqual(AsoK.R_AUTHORITY, rig.I[AsoK.I_ROLE]);
            Assert.AreEqual(1, rig.I[AsoK.I_CONFIRMED]);
            return rig;
        }

        // Authority of an instance with one other player.
        public static KernelRig Pair()
        {
            KernelRig rig = Solo();
            rig.Roster(Other, Me);
            rig.Tick(2.0);
            Assert.AreEqual(AsoK.R_AUTHORITY, rig.I[AsoK.I_ROLE]);
            return rig;
        }
    }

    public class AsoKernelTests
    {
        private const int Me = KernelRig.Me;
        private const int Other = KernelRig.Other;

        // ---- Init ----

        [Test]
        public void Init_AllocatesEveryArrayOfTheBagLayout()
        {
            object[] bag = new object[AsoK.BAG_COUNT];
            AsoKernel.Init(bag, 7, 99);
            Assert.AreEqual(512, ((int[])bag[AsoK.BAG_I]).Length);
            Assert.AreEqual(160, ((double[])bag[AsoK.BAG_D]).Length);
            CollectionAssert.AreEqual(new[] { "", "", "", "" }, (string[])bag[AsoK.BAG_S]);
            CollectionAssert.AreEqual(new[] { VRCUrl.Empty, VRCUrl.Empty }, (VRCUrl[])bag[AsoK.BAG_U]);
            Assert.AreEqual(0, ((VRCUrl[])bag[AsoK.BAG_SUB_URL]).Length);
            Assert.AreEqual(0, ((string[])bag[AsoK.BAG_SUB_LANG]).Length);
            Assert.AreEqual(0, ((int[])bag[AsoK.BAG_SUB_BY]).Length);
            Assert.AreEqual(0, ((int[])bag[AsoK.BAG_GRANTS]).Length);
            foreach (int first in new[] { AsoK.BAG_Q_ID, AsoK.BAG_H_ID })
            {
                Assert.AreEqual(0, ((int[])bag[first + AsoK.E_ID]).Length);
                Assert.AreEqual(0, ((VRCUrl[])bag[first + AsoK.E_MAIN]).Length);
                Assert.AreEqual(0, ((VRCUrl[])bag[first + AsoK.E_ALT]).Length);
                Assert.AreEqual(0, ((string[])bag[first + AsoK.E_TITLE]).Length);
                Assert.AreEqual(0, ((int[])bag[first + AsoK.E_BY]).Length);
                Assert.AreEqual(0, ((byte[])bag[first + AsoK.E_FLAGS]).Length);
                Assert.AreEqual(0, ((VRCUrl[])bag[first + AsoK.E_SUB]).Length);
                Assert.AreEqual(0, ((string[])bag[first + AsoK.E_SUBLANG]).Length);
            }
            Assert.AreEqual(32, ((int[])bag[AsoK.BAG_RX_I]).Length);
            Assert.AreEqual(8, ((double[])bag[AsoK.BAG_RX_D]).Length);
            Assert.AreEqual(1, ((string[])bag[AsoK.BAG_RX_S]).Length);
            Assert.AreEqual(2, ((VRCUrl[])bag[AsoK.BAG_RX_U]).Length);
            Assert.AreEqual(20, ((object[])bag[AsoK.BAG_RX_ARR]).Length);
            Assert.AreEqual(AsoK.CI_COUNT, ((int[])bag[AsoK.BAG_CFG_I]).Length);
            Assert.AreEqual(AsoK.CD_COUNT, ((double[])bag[AsoK.BAG_CFG_D]).Length);
            Assert.IsNotNull(bag[AsoK.BAG_CFG_NAMES]);
            Assert.IsNotNull(bag[AsoK.BAG_CFG_DOMAINS]);
            Assert.AreEqual(2, ((VRCUrl[])bag[AsoK.BAG_CFG_URL]).Length);
            Assert.IsNotNull(bag[AsoK.BAG_CFG_HOSTS]);
            Assert.IsNotNull(bag[AsoK.BAG_CONTENT]);
            Assert.AreEqual(AsoK.ROSTER_CAP * 32, ((int[])bag[AsoK.BAG_ROSTER_I]).Length);
            Assert.AreEqual(AsoK.ROSTER_CAP * 4, ((double[])bag[AsoK.BAG_ROSTER_D]).Length);
            Assert.AreEqual(AsoK.PENDING_CAP * 16, ((int[])bag[AsoK.BAG_PEND_I]).Length);
            Assert.AreEqual(AsoK.PENDING_CAP * 9, ((double[])bag[AsoK.BAG_PEND_D]).Length);
            Assert.AreEqual(AsoK.PENDING_CAP * 6, ((object[])bag[AsoK.BAG_PEND_O]).Length);
            Assert.AreEqual(AsoK.STAGE_CAP * 12, ((int[])bag[AsoK.BAG_STAGE_I]).Length);
            Assert.AreEqual(AsoK.STAGE_CAP * 4, ((double[])bag[AsoK.BAG_STAGE_D]).Length);
            Assert.AreEqual(AsoK.STAGE_CAP * 6, ((object[])bag[AsoK.BAG_STAGE_O]).Length);
            Assert.AreEqual(AsoK.INBOX_CAP * 9, ((int[])bag[AsoK.BAG_INBOX_I]).Length);
            Assert.AreEqual(AsoK.INBOX_CAP * 4, ((double[])bag[AsoK.BAG_INBOX_D]).Length);
            Assert.AreEqual(AsoK.INBOX_CAP * 6, ((object[])bag[AsoK.BAG_INBOX_O]).Length);
            Assert.AreEqual(8, ((int[])bag[AsoK.BAG_DEAD_I]).Length);
            Assert.AreEqual(8, ((double[])bag[AsoK.BAG_DEAD_D]).Length);
        }

        [Test]
        public void Init_WritesIdentityAndTheStateOfAnEmptyPlayer()
        {
            KernelRig rig = new KernelRig(7);
            Assert.AreEqual(7, rig.I[AsoK.I_LOCAL_ID]);
            Assert.AreEqual(777, rig.I[AsoK.I_RNG]);
            Assert.AreEqual(AsoK.PHASE_IDLE, rig.I[AsoK.I_PHASE]);
            Assert.AreEqual(0, rig.I[AsoK.I_MEDIA_ID]);
            Assert.AreEqual(-1, rig.I[AsoK.I_LIST_INDEX]);
            Assert.AreEqual(-1, rig.I[AsoK.I_TRACK_INDEX]);
            Assert.AreEqual(-1, rig.I[AsoK.I_HIST_CURSOR]);
            Assert.AreEqual(-1, rig.I[AsoK.I_ADDED_BY]);
            Assert.AreEqual(1.0, rig.D[AsoK.D_SPEED]);
            Assert.AreEqual(1, rig.I[AsoK.I_FOLLOW_SHARED]);
            Assert.AreEqual(AsoK.R_VIEWER, rig.I[AsoK.I_ROLE]);
            Assert.AreEqual(0, AsoKernel.Pending(rig.Bag));
            for (int slot = AsoK.D_LOAD_START_LOCAL; slot <= AsoK.D_CORE_RETRY_AT; slot++) Assert.AreEqual(AsoK.NO_TIME, rig.D[slot], "double " + slot);
            Assert.AreEqual(AsoK.NO_TIME, rig.D[AsoK.D_SETTLED_AT]);
            Assert.AreEqual(AsoK.NO_TIME, rig.D[AsoK.D_DOUBT_SINCE]);
            Assert.AreEqual(AsoK.NO_TIME, rig.D[AsoK.D_LAST_BEAT_SENT]);
        }

        [Test]
        public void Init_ASeedOfZeroStillGivesAWorkingGenerator()
        {
            object[] bag = new object[AsoK.BAG_COUNT];
            AsoKernel.Init(bag, 1, 0);
            Assert.AreNotEqual(0, ((int[])bag[AsoK.BAG_I])[AsoK.I_RNG]);
        }

        [Test]
        public void Init_KeepsTheConfigurationTheCallerInstalled()
        {
            object[] bag = new object[AsoK.BAG_COUNT];
            int[] cfgI = new int[AsoK.CI_COUNT];
            double[] cfgD = new double[AsoK.CD_COUNT];
            int[] tiers = new int[2 * AsoK.ACT_COUNT];
            cfgI[AsoK.CI_DEFAULT_REPEAT] = AsoK.REPEAT_ALL;
            cfgI[AsoK.CI_DEFAULT_SHUFFLE] = 1;
            cfgI[AsoK.CI_DEFAULT_LOCKED] = 1;
            bag[AsoK.BAG_CFG_I] = cfgI;
            bag[AsoK.BAG_CFG_D] = cfgD;
            bag[AsoK.BAG_CFG_TIERS] = tiers;
            AsoKernel.Init(bag, 1, 5);
            Assert.AreSame(cfgI, bag[AsoK.BAG_CFG_I]);
            Assert.AreSame(cfgD, bag[AsoK.BAG_CFG_D]);
            Assert.AreSame(tiers, bag[AsoK.BAG_CFG_TIERS]);
            int flags = ((int[])bag[AsoK.BAG_I])[AsoK.I_FLAGS];
            Assert.AreEqual(AsoK.REPEAT_ALL << AsoK.F_REPEAT_SHIFT | AsoK.F_SHUFFLE | AsoK.F_LOCKED, flags, "the defaults a first authority boots with");
        }

        [Test]
        public void Init_WithoutConfigurationUsesTheDefaultsOfTheSpec()
        {
            KernelRig rig = new KernelRig();
            Assert.AreEqual(AsoK.DEF_TICK_ACTIVE, rig.Cfg[AsoK.CD_TICK_ACTIVE]);
            Assert.AreEqual(AsoK.DEF_TICK_IDLE, rig.Cfg[AsoK.CD_TICK_IDLE]);
            Assert.AreEqual(AsoK.DEF_QUEUE_SER_MIN, rig.Cfg[AsoK.CD_QUEUE_SER_MIN]);
            Assert.AreEqual(0.25, rig.Cfg[AsoK.CD_SPEED_MIN]);
            Assert.AreEqual(2.0, rig.Cfg[AsoK.CD_SPEED_MAX]);
            for (int slot = 0; slot < AsoK.CD_COUNT; slot++) Assert.Greater(rig.Cfg[slot], 0.0, "cfgD " + slot);
            int[] cfgI = (int[])rig.Bag[AsoK.BAG_CFG_I];
            Assert.AreEqual(AsoK.DEF_OUT_TICKS, cfgI[AsoK.CI_OUT_TICKS]);
            Assert.AreEqual(AsoK.DEF_REQ_RETRIES, cfgI[AsoK.CI_REQ_RETRIES]);
            Assert.AreEqual(24, cfgI[AsoK.CI_QUEUE_CAP]);
            Assert.AreEqual(0, rig.I[AsoK.I_FLAGS]);
        }

        // ---- Step: what every step does ----

        [Test]
        public void Step_StoresTheClocksTheOwnerAndTheSample()
        {
            KernelRig rig = new KernelRig();
            rig.SamplePos = 12.5;
            rig.SampleDur = 60.0;
            rig.SampleFlags = AsoK.SAMPLE_READY | AsoK.SAMPLE_SETTLED;
            rig.Owner = 9;
            rig.Send(AsoK.EV_INIT);
            Assert.AreEqual(rig.Server, rig.D[AsoK.D_NOW_SERVER]);
            Assert.AreEqual(rig.Now, rig.D[AsoK.D_NOW_LOCAL]);
            Assert.AreEqual(9, rig.I[AsoK.I_OWNER_ID]);
            Assert.AreEqual(12.5, rig.D[AsoK.D_SAMPLE_POS]);
            Assert.AreEqual(60.0, rig.D[AsoK.D_SAMPLE_DUR]);
            Assert.AreEqual(AsoK.SAMPLE_READY | AsoK.SAMPLE_SETTLED, rig.I[AsoK.I_SAMPLE_FLAGS]);
            Assert.AreEqual(1, rig.I[AsoK.I_SETTLED], "UpdateRole ran on the stored sample");
        }

        [Test]
        public void Step_TakesOneEventAndReturnsTheCommandCount()
        {
            KernelRig rig = new KernelRig();
            rig.Post(AsoK.EV_INIT);
            rig.Post(AsoK.EV_USER, AsoK.USER_OFFSET, 0, 0, 0, 0, 1.5);
            Assert.AreEqual(2, AsoKernel.Pending(rig.Bag));
            Assert.AreEqual(1, rig.Step());
            Assert.AreEqual(AsoK.CMD_TIMER, rig.CmdI[0]);
            Assert.AreEqual(1, AsoKernel.Pending(rig.Bag));
            Assert.AreEqual(0.0, rig.D[AsoK.D_USER_OFFSET], "the second event waits for its own step");
            rig.Step();
            Assert.AreEqual(1.5, rig.D[AsoK.D_USER_OFFSET]);
            Assert.AreEqual(0, AsoKernel.Pending(rig.Bag));
        }

        [Test]
        public void Step_HoldsTheCommandArraysOnlyForItsDuration()
        {
            KernelRig rig = new KernelRig();
            rig.Send(AsoK.EV_INIT);
            Assert.IsNull(rig.Bag[AsoK.BAG_CMD_I]);
            Assert.IsNull(rig.Bag[AsoK.BAG_CMD_D]);
            Assert.IsNull(rig.Bag[AsoK.BAG_CMD_O]);
        }

        [Test]
        public void Step_StoresThePreviousTargetAndPauseBeforeTheEventIsHandled()
        {
            KernelRig rig = new KernelRig();
            rig.Send(AsoK.EV_INIT);
            rig.I[AsoK.I_MEDIA_ID] = 5;
            rig.I[AsoK.I_PHASE] = AsoK.PHASE_PLAYING;
            rig.I[AsoK.I_FLAGS] = AsoK.F_PAUSED;
            rig.D[AsoK.D_ANCHOR_SERVER] = rig.Server;
            rig.D[AsoK.D_ANCHOR_MEDIA] = 40.0;
            rig.Send(AsoK.EV_ACK, Other, 0, 0);
            Assert.AreEqual(1, rig.I[AsoK.I_PREV_PAUSED]);
            Assert.AreEqual(40.0, rig.D[AsoK.D_PREV_TARGET], 1e-9);
            rig.I[AsoK.I_FLAGS] = 0;
            rig.Send(AsoK.EV_ACK, Other, 0, 0, 0, 0, 0.0, 3.0);
            Assert.AreEqual(0, rig.I[AsoK.I_PREV_PAUSED]);
            Assert.AreEqual(AsoSync.LocalTarget(rig.Bag), rig.D[AsoK.D_PREV_TARGET], 1e-9);
            Assert.Greater(rig.D[AsoK.D_PREV_TARGET], 40.0);
        }

        [Test]
        public void Step_WithoutAnEventStillRunsAndEmitsNothing()
        {
            KernelRig rig = new KernelRig();
            Assert.AreEqual(0, rig.Step());
            Assert.AreEqual(rig.Now, rig.D[AsoK.D_NOW_LOCAL]);
        }

        [TestCase(double.NaN, double.NaN)]
        [TestCase(double.PositiveInfinity, double.NegativeInfinity)]
        [TestCase(-5.0, -1.0)]
        public void StepAcceptsNoOwnerAnEmptyRosterAndAnySample(double pos, double dur)
        {
            KernelRig rig = new KernelRig();
            rig.Owner = -1;
            rig.SamplePos = pos;
            rig.SampleDur = dur;
            rig.Send(AsoK.EV_INIT);
            rig.Roster();
            for (int i = 0; i < 20; i++) rig.Tick(2.0);
            rig.Send(AsoK.EV_BACKEND_READY, 0, 16, 9, AsoK.BACKEND_UNITY);
            rig.Send(AsoK.EV_BACKEND_END, 0);
            rig.Send(AsoK.EV_USER, AsoK.USER_RESYNC);
            rig.Send(AsoK.EV_ENABLE);
            Assert.AreEqual(AsoK.R_VIEWER, rig.I[AsoK.I_ROLE]);
            rig.Owner = 55;
            rig.Tick(2.0);
            Assert.AreEqual(AsoK.R_VIEWER, rig.I[AsoK.I_ROLE], "an owner that is not in the roster");
        }

        [Test]
        public void Step_IgnoresAnEventCodeItDoesNotKnow()
        {
            KernelRig rig = new KernelRig();
            rig.Send(AsoK.EV_INIT);
            Assert.AreEqual(0, rig.Send(99, 1, 2, 3));
            Assert.AreEqual(0, AsoKernel.Pending(rig.Bag));
        }

        [Test]
        public void Step_AnEventCodeOfZeroDoesNotStopTheInbox()
        {
            KernelRig rig = new KernelRig();
            rig.Send(AsoK.EV_INIT);
            Assert.IsFalse(rig.Post(0));
            Assert.IsFalse(rig.Post(-4));
            Assert.AreEqual(0, AsoKernel.Pending(rig.Bag));
            Assert.IsTrue(rig.Post(AsoK.EV_USER, AsoK.USER_RESYNC));
            // An empty record that came in some other way is discarded and does not block what waits behind it.
            ((int[])rig.Bag[AsoK.BAG_INBOX_I])[rig.I[AsoK.I_INBOX_HEAD] * AsoK.INBOX_STRIDE] = 0;
            Assert.IsTrue(rig.Post(AsoK.EV_USER, AsoK.USER_RESYNC));
            rig.Step();
            rig.Step();
            Assert.AreEqual(0, AsoKernel.Pending(rig.Bag));
        }

        // ---- Emit ----

        [Test]
        public void Emit_AppendsTheCommandAtTheCommandCount()
        {
            KernelRig rig = new KernelRig();
            rig.Bag[AsoK.BAG_CMD_I] = rig.CmdI;
            rig.Bag[AsoK.BAG_CMD_D] = rig.CmdD;
            rig.Bag[AsoK.BAG_CMD_O] = rig.CmdO;
            object tag = new object();
            AsoKernel.Emit(rig.Bag, AsoK.CMD_LOG, 1, 2, 3, 4.5, null);
            AsoKernel.Emit(rig.Bag, AsoK.CMD_RAISE, 6, 7, 8, 9.5, tag);
            Assert.AreEqual(2, rig.I[AsoK.I_CMD_COUNT]);
            CollectionAssert.AreEqual(new[] { AsoK.CMD_LOG, 1, 2, 3, AsoK.CMD_RAISE, 6, 7, 8 }, new List<int>(rig.CmdI).GetRange(0, 8));
            Assert.AreEqual(4.5, rig.CmdD[0]);
            Assert.AreEqual(9.5, rig.CmdD[1]);
            Assert.IsNull(rig.CmdO[0]);
            Assert.AreSame(tag, rig.CmdO[1]);
        }

        [Test]
        public void Emit_BeyondTheCapacityIsCarriedIntoTheNextStepInOrder()
        {
            KernelRig rig = new KernelRig();
            rig.Send(AsoK.EV_INIT);
            rig.Bag[AsoK.BAG_CMD_I] = rig.CmdI;
            rig.Bag[AsoK.BAG_CMD_D] = rig.CmdD;
            rig.Bag[AsoK.BAG_CMD_O] = rig.CmdO;
            rig.I[AsoK.I_CMD_COUNT] = 0;
            int total = AsoK.CMD_CAP + AsoK.SPILL_CAP + 3;
            for (int n = 0; n < total; n++) AsoKernel.Emit(rig.Bag, AsoK.CMD_RAISE, n, 2 * n, 3 * n, n + 0.5, null);
            Assert.AreEqual(AsoK.CMD_CAP, rig.I[AsoK.I_CMD_COUNT]);
            Assert.AreEqual(AsoK.CMD_CAP - 1, rig.CmdI[(AsoK.CMD_CAP - 1) * 4 + 1], "the buffer holds the first CMD_CAP commands");
            Assert.AreEqual(1, AsoKernel.Pending(rig.Bag), "the pump comes back for the commands that wait");

            rig.Bag[AsoK.BAG_CMD_I] = null;
            int count = rig.Step();
            Assert.AreEqual(AsoK.SPILL_CAP + 1, count);
            for (int k = 0; k < AsoK.SPILL_CAP; k++)
            {
                int n = AsoK.CMD_CAP + k;
                Assert.AreEqual(AsoK.CMD_RAISE, rig.CmdI[k * 4]);
                Assert.AreEqual(n, rig.CmdI[k * 4 + 1]);
                Assert.AreEqual(2 * n, rig.CmdI[k * 4 + 2]);
                Assert.AreEqual(3 * n, rig.CmdI[k * 4 + 3]);
                Assert.AreEqual(n + 0.5, rig.CmdD[k]);
            }
            int at = AsoK.SPILL_CAP * 4;
            CollectionAssert.AreEqual(new[] { AsoK.CMD_LOG, AsoK.LOG_ERROR, AsoK.LC_KERNEL_CMD_FULL, 3 }, new List<int>(rig.CmdI).GetRange(at, 4),
                "what did not fit anywhere is counted and logged");
            Assert.AreEqual(0, AsoKernel.Pending(rig.Bag));
            Assert.AreEqual(0, rig.Step(), "nothing is delivered twice");
        }

        [Test]
        public void Emit_OutsideAStepWaitsForTheNextStep()
        {
            KernelRig rig = new KernelRig();
            rig.Send(AsoK.EV_INIT);
            AsoKernel.Emit(rig.Bag, AsoK.CMD_RAISE, AsoK.RAISE_LOOP, 4, 0, 1.25, null);
            Assert.AreEqual(1, AsoKernel.Pending(rig.Bag));
            rig.Post(AsoK.EV_BACKEND_LOOP, rig.I[AsoK.I_LOAD_SERIAL]);
            Assert.AreEqual(2, rig.Step());
            CollectionAssert.AreEqual(new[] { AsoK.CMD_RAISE, AsoK.RAISE_LOOP, 4, 0 }, new List<int>(rig.CmdI).GetRange(0, 4), "it leads the commands of that step");
            Assert.AreEqual(1.25, rig.CmdD[0]);
            Assert.AreEqual(AsoK.CMD_RAISE, rig.CmdI[4]);
        }

        // ---- timers ----

        [Test]
        public void ArmTimer_SetsTheDueTimeAndEmitsTheCommand()
        {
            KernelRig rig = new KernelRig();
            rig.Send(AsoK.EV_INIT);
            rig.Bag[AsoK.BAG_CMD_I] = rig.CmdI;
            rig.Bag[AsoK.BAG_CMD_D] = rig.CmdD;
            rig.Bag[AsoK.BAG_CMD_O] = rig.CmdO;
            rig.I[AsoK.I_CMD_COUNT] = 0;
            AsoKernel.ArmTimer(rig.Bag, AsoK.T_RETRY, 3.5);
            Assert.AreEqual(1, rig.I[AsoK.I_TIMER_ARMED + AsoK.T_RETRY]);
            Assert.AreEqual(rig.Now + 3.5, rig.D[AsoK.D_TIMER_DUE + AsoK.T_RETRY]);
            CollectionAssert.AreEqual(new[] { AsoK.CMD_TIMER, AsoK.T_RETRY, 0, 0 }, new List<int>(rig.CmdI).GetRange(0, 4));
            Assert.AreEqual(3.5, rig.CmdD[0]);
            Assert.IsFalse(AsoKernel.TimerDue(rig.Bag, AsoK.T_RETRY));
            rig.D[AsoK.D_NOW_LOCAL] = rig.Now + 3.46;
            Assert.IsTrue(AsoKernel.TimerDue(rig.Bag, AsoK.T_RETRY), "an event up to 0.05 s early counts");
            AsoKernel.CancelTimer(rig.Bag, AsoK.T_RETRY);
            Assert.AreEqual(0, rig.I[AsoK.I_TIMER_ARMED + AsoK.T_RETRY]);
            Assert.IsFalse(AsoKernel.TimerDue(rig.Bag, AsoK.T_RETRY));
        }

        [Test]
        public void ArmTimer_ClampsANegativeDelayAndRefusesWhatIsNoTime()
        {
            KernelRig rig = new KernelRig();
            rig.Send(AsoK.EV_INIT);
            AsoKernel.ArmTimer(rig.Bag, AsoK.T_HOLD, -4.0);
            Assert.AreEqual(rig.Now, rig.D[AsoK.D_TIMER_DUE + AsoK.T_HOLD]);
            Assert.AreEqual(1, rig.I[AsoK.I_TIMER_ARMED + AsoK.T_HOLD]);
            AsoKernel.ArmTimer(rig.Bag, AsoK.T_WRAP, double.NaN);
            AsoKernel.ArmTimer(rig.Bag, AsoK.T_SPEED, double.PositiveInfinity);
            AsoKernel.ArmTimer(rig.Bag, -1, 1.0);
            AsoKernel.ArmTimer(rig.Bag, AsoK.T_COUNT, 1.0);
            AsoKernel.CancelTimer(rig.Bag, -1);
            AsoKernel.CancelTimer(rig.Bag, AsoK.T_COUNT);
            Assert.AreEqual(0, rig.I[AsoK.I_TIMER_ARMED + AsoK.T_WRAP]);
            Assert.AreEqual(0, rig.I[AsoK.I_TIMER_ARMED + AsoK.T_SPEED]);
            Assert.IsFalse(AsoKernel.TimerDue(rig.Bag, -1));
            Assert.IsFalse(AsoKernel.TimerDue(rig.Bag, AsoK.T_COUNT));
            Assert.AreEqual(1, rig.I[AsoK.I_SPILL_COUNT], "only the valid timer asked for an event");
        }

        // T_REPORT is the probe: its handler sends the report, which a viewer does with one command.
        private static KernelRig ViewerWithReportTimer(double delay)
        {
            KernelRig rig = new KernelRig();
            rig.Send(AsoK.EV_INIT);
            rig.Roster(Other, Me);
            rig.Bag[AsoK.BAG_CMD_I] = rig.CmdI;
            rig.Bag[AsoK.BAG_CMD_D] = rig.CmdD;
            rig.Bag[AsoK.BAG_CMD_O] = rig.CmdO;
            rig.I[AsoK.I_CMD_COUNT] = 0;
            AsoKernel.ArmTimer(rig.Bag, AsoK.T_REPORT, delay);
            rig.Bag[AsoK.BAG_CMD_I] = null;
            return rig;
        }

        [Test]
        public void TimerEvent_ThatArrivesEarlyIsIgnored()
        {
            KernelRig rig = ViewerWithReportTimer(1.0);
            rig.Send(AsoK.EV_TIMER, AsoK.T_REPORT, 0, 0, 0, 0, 0.0, 0.9);
            Assert.AreEqual(0, rig.Total(AsoK.CMD_SEND_REPORT));
            Assert.AreEqual(1, rig.I[AsoK.I_TIMER_ARMED + AsoK.T_REPORT], "it stays armed for the event that is on time");
            rig.Send(AsoK.EV_TIMER, AsoK.T_REPORT, 0, 0, 0, 0, 0.0, 0.06);
            Assert.AreEqual(1, rig.Total(AsoK.CMD_SEND_REPORT));
            Assert.AreEqual(0, rig.I[AsoK.I_TIMER_ARMED + AsoK.T_REPORT]);
        }

        [TestCase(0.06)]
        [TestCase(0.3)]
        public void TimerEvent_ThatArrivesTooEarlyIsAskedForAgainOnce(double early)
        {
            // Udon counts the delay in frame time: a timer armed late in a long frame comes early by what had passed of that frame.
            KernelRig rig = ViewerWithReportTimer(1.0);
            rig.Send(AsoK.EV_TIMER, AsoK.T_REPORT, 0, 0, 0, 0, 0.0, 1.0 - early);
            CollectionAssert.AreEqual(new[] { AsoK.CMD_TIMER, AsoK.T_REPORT, 0, 0 }, new List<int>(rig.CmdI).GetRange(0, 4));
            Assert.AreEqual(early, rig.CmdD[0], 1e-9);
            Assert.AreEqual(0, rig.Send(AsoK.EV_TIMER, AsoK.T_REPORT, 0, 0, 0, 0, 0.0, 0.001), "one more event per due time is enough");
            rig.Send(AsoK.EV_TIMER, AsoK.T_REPORT, 0, 0, 0, 0, 0.0, early - 0.001);
            Assert.AreEqual(1, rig.Total(AsoK.CMD_SEND_REPORT));
        }

        [Test]
        public void TimerEvent_ThatComesEarlyAgainIsAskedForWheneverHalfOfTheWaitIsLeft()
        {
            // The event of an earlier due time asks first, and the one that was asked for then comes early as well.
            KernelRig rig = ViewerWithReportTimer(1.0);
            Assert.AreEqual(1, rig.Send(AsoK.EV_TIMER, AsoK.T_REPORT, 0, 0, 0, 0, 0.0, 0.1));
            Assert.AreEqual(0, rig.Send(AsoK.EV_TIMER, AsoK.T_REPORT, 0, 0, 0, 0, 0.0, 0.1));
            Assert.AreEqual(1, rig.Send(AsoK.EV_TIMER, AsoK.T_REPORT, 0, 0, 0, 0, 0.0, 0.6));
            Assert.AreEqual(0.2, rig.CmdD[0], 1e-9);
            Assert.AreEqual(1, rig.Send(AsoK.EV_TIMER, AsoK.T_REPORT, 0, 0, 0, 0, 0.0, 0.12));
            Assert.AreEqual(0.08, rig.CmdD[0], 1e-9);
            rig.Send(AsoK.EV_TIMER, AsoK.T_REPORT, 0, 0, 0, 0, 0.0, 0.08);
            Assert.AreEqual(1, rig.Total(AsoK.CMD_SEND_REPORT));
        }

        [Test]
        public void TimerEvent_OfAnOlderArmLeavesTheNewDueTimeAnEventOfItsOwn()
        {
            KernelRig rig = ViewerWithReportTimer(1.0);
            rig.Send(AsoK.EV_TIMER, AsoK.T_REPORT, 0, 0, 0, 0, 0.0, 0.8);
            Assert.AreEqual(1, rig.Total(AsoK.CMD_TIMER, AsoK.T_REPORT));
            AsoKernel.ArmTimer(rig.Bag, AsoK.T_REPORT, 2.0);
            rig.Send(AsoK.EV_TIMER, AsoK.T_REPORT, 0, 0, 0, 0, 0.0, 0.2);
            Assert.AreEqual(2, rig.Last(AsoK.CMD_TIMER).Count, "the arm itself, and a new due time is asked for again too");
            Assert.AreEqual(1.8, rig.CmdD[1], 1e-9);
            Assert.AreEqual(0, rig.Total(AsoK.CMD_SEND_REPORT));
        }

        [Test]
        public void TimerEvent_ForATimerThatIsNotArmedIsIgnored()
        {
            KernelRig rig = ViewerWithReportTimer(1.0);
            rig.Send(AsoK.EV_TIMER, AsoK.T_REPORT, 0, 0, 0, 0, 0.0, 1.0);
            rig.Send(AsoK.EV_TIMER, AsoK.T_REPORT, 0, 0, 0, 0, 0.0, 0.1);
            rig.Send(AsoK.EV_TIMER, AsoK.T_REPORT, 0, 0, 0, 0, 0.0, 0.1);
            Assert.AreEqual(1, rig.Total(AsoK.CMD_SEND_REPORT), "several delayed events for one timer run it once");
            AsoKernel.CancelTimer(rig.Bag, AsoK.T_REPORT);
            rig.Send(AsoK.EV_TIMER, AsoK.T_COUNT + 3);
            rig.Send(AsoK.EV_TIMER, -2);
            Assert.AreEqual(1, rig.Total(AsoK.CMD_SEND_REPORT));
        }

        [Test]
        public void ATimerWhoseEventNeverArrivesIsRunByTheTickOnceItIsOverdue()
        {
            KernelRig rig = ViewerWithReportTimer(1.0);
            double late = rig.Cfg[AsoK.CD_TIMER_LATE];
            rig.Tick(1.0 + late - 0.1);
            Assert.AreEqual(0, rig.Total(AsoK.CMD_SEND_REPORT), "not before TIMER_LATE has passed");
            Assert.AreEqual(1, rig.I[AsoK.I_TIMER_ARMED + AsoK.T_REPORT]);
            rig.Tick(0.2);
            Assert.AreEqual(1, rig.Total(AsoK.CMD_SEND_REPORT));
            Assert.AreEqual(0, rig.I[AsoK.I_TIMER_ARMED + AsoK.T_REPORT]);
            rig.Tick(2.0);
            rig.Send(AsoK.EV_TIMER, AsoK.T_REPORT);
            Assert.AreEqual(1, rig.Total(AsoK.CMD_SEND_REPORT), "the late event finds the timer disarmed");
        }

        [Test]
        public void TheOverdueRuleCoversEveryTimerButTheTick()
        {
            KernelRig rig = new KernelRig();
            rig.Send(AsoK.EV_INIT);
            for (int id = AsoK.T_TICK + 1; id < AsoK.T_COUNT; id++) AsoKernel.ArmTimer(rig.Bag, id, 0.5);
            rig.I[AsoK.I_TIMER_ARMED + AsoK.T_TICK] = 1;
            rig.Tick(0.5 + rig.Cfg[AsoK.CD_TIMER_LATE] + 0.1);
            for (int id = AsoK.T_TICK + 1; id < AsoK.T_COUNT; id++) Assert.AreEqual(0, rig.I[AsoK.I_TIMER_ARMED + id], "timer " + id);
            Assert.AreEqual(1, rig.I[AsoK.I_TIMER_ARMED + AsoK.T_TICK]);
        }

        // ---- tick ----

        [Test]
        public void Init_StartsTheTickChain()
        {
            KernelRig rig = new KernelRig();
            rig.Send(AsoK.EV_INIT);
            Assert.AreEqual(1, rig.Count);
            CollectionAssert.AreEqual(new[] { AsoK.CMD_TIMER, AsoK.T_TICK, 0, 0 }, new List<int>(rig.CmdI).GetRange(0, 4));
            Assert.AreEqual(AsoK.DEF_TICK_IDLE, rig.CmdD[0]);
            Assert.AreEqual(rig.Now + AsoK.DEF_TICK_IDLE, rig.D[AsoK.D_TIMER_DUE + AsoK.T_TICK]);
        }

        [Test]
        public void Step_AsksForATickThatIsOverdue()
        {
            KernelRig rig = new KernelRig();
            rig.Send(AsoK.EV_INIT);
            rig.Roster(Other, Me);
            double late = rig.Cfg[AsoK.CD_TIMER_LATE];
            rig.Send(AsoK.EV_ACK, Other, 0, 0, 0, 0, 0.0, AsoK.DEF_TICK_IDLE + late - 0.1);
            Assert.AreEqual(1, rig.Total(AsoK.CMD_TIMER, AsoK.T_TICK), "it may still be on its way");
            rig.Send(AsoK.EV_ACK, Other, 0, 0, 0, 0, 0.0, 0.2);
            Assert.AreEqual(2, rig.Total(AsoK.CMD_TIMER, AsoK.T_TICK));
            Assert.AreEqual(0.0, rig.CmdD[0], "at once: when the late event comes after all, the shell drops the second of the two");
            rig.Send(AsoK.EV_ACK, Other, 0, 0, 0, 0, 0.0, 0.5);
            Assert.AreEqual(2, rig.Total(AsoK.CMD_TIMER, AsoK.T_TICK));
            // Steps so far apart that each of them reads as a freeze ask for it too.
            rig.Send(AsoK.EV_ACK, Other, 0, 0, 0, 0, 0.0, rig.Cfg[AsoK.CD_LOCAL_GAP] + 1.0);
            Assert.AreEqual(3, rig.Total(AsoK.CMD_TIMER, AsoK.T_TICK));
            rig.Tick(rig.Cfg[AsoK.CD_LOCAL_GAP] + 1.0);
            Assert.AreEqual(3, rig.Total(AsoK.CMD_TIMER, AsoK.T_TICK), "the tick itself has come");
        }

        [Test]
        public void Enable_ReappliesTheCoreAndStartsTheTickChain()
        {
            KernelRig rig = new KernelRig();
            rig.Send(AsoK.EV_INIT);
            rig.I[AsoK.I_OUT_STATE] = AsoK.OUT_LOADING;
            rig.Send(AsoK.EV_ENABLE, 0, 0, 0, 0, 0, 0.0, 1.0);
            Assert.AreEqual(1, rig.Last(AsoK.CMD_TIMER).Count);
            Assert.AreEqual(AsoK.T_TICK, rig.Last(AsoK.CMD_TIMER)[0][0]);
            Assert.AreEqual(1, rig.Last(AsoK.CMD_OUTPUT_STATE).Count, "an empty player shows the standby state");
            Assert.AreEqual(AsoK.OUT_STANDBY, rig.Last(AsoK.CMD_OUTPUT_STATE)[0][0]);
            Assert.AreEqual(rig.Now + AsoK.DEF_TICK_IDLE, rig.D[AsoK.D_TIMER_DUE + AsoK.T_TICK]);
        }

        [TestCase(AsoK.PHASE_IDLE, AsoK.DEF_TICK_IDLE)]
        [TestCase(AsoK.PHASE_LOADING, AsoK.DEF_TICK_ACTIVE)]
        [TestCase(AsoK.PHASE_PLAYING, AsoK.DEF_TICK_ACTIVE)]
        [TestCase(AsoK.PHASE_ENDED, AsoK.DEF_TICK_IDLE)]
        [TestCase(AsoK.PHASE_FAILED, AsoK.DEF_TICK_IDLE)]
        public void TickInterval_FollowsThePhase(int phase, double expected)
        {
            KernelRig rig = new KernelRig();
            rig.I[AsoK.I_PHASE] = phase;
            Assert.AreEqual(expected, AsoKernel.TickInterval(rig.Bag), 1e-6);
        }

        [Test]
        public void TickInterval_IsNeverZero()
        {
            KernelRig rig = new KernelRig();
            rig.Cfg[AsoK.CD_TICK_IDLE] = 0.0;
            rig.Cfg[AsoK.CD_TICK_ACTIVE] = double.NaN;
            Assert.AreEqual(AsoK.DEF_TICK_IDLE, AsoKernel.TickInterval(rig.Bag), 1e-6);
            rig.I[AsoK.I_PHASE] = AsoK.PHASE_PLAYING;
            Assert.AreEqual(AsoK.DEF_TICK_ACTIVE, AsoKernel.TickInterval(rig.Bag), 1e-6);
        }

        [Test]
        public void Tick_StoresItsNextDueTimeFromTheIntervalTheShellArmed()
        {
            KernelRig rig = new KernelRig();
            rig.Send(AsoK.EV_INIT);
            rig.Send(AsoK.EV_TIMER, AsoK.T_TICK, 0, 0, 0, 0, 0.75, 2.0);
            Assert.AreEqual(rig.Now + 0.75, rig.D[AsoK.D_TIMER_DUE + AsoK.T_TICK]);
            Assert.AreEqual(0, rig.Total(AsoK.CMD_TIMER, AsoK.T_TICK) - 1, "the shell re-arms the chain itself");
            rig.Send(AsoK.EV_TIMER, AsoK.T_TICK, 0, 0, 0, 0, 0.0, 0.75);
            Assert.AreEqual(rig.Now + AsoK.DEF_TICK_IDLE, rig.D[AsoK.D_TIMER_DUE + AsoK.T_TICK], "an event without an interval gets the one of the phase");
        }

        [Test]
        public void Tick_IsShortenedOnceWhenThePhaseBecomesActive()
        {
            KernelRig rig = new KernelRig();
            rig.Send(AsoK.EV_INIT);
            rig.Tick(2.0);
            rig.I[AsoK.I_PHASE] = AsoK.PHASE_LOADING;
            rig.Send(AsoK.EV_ACK, Other, 0, 0, 0, 0, 0.0, 0.1);
            List<int[]> timers = rig.Last(AsoK.CMD_TIMER);
            Assert.AreEqual(1, timers.Count);
            Assert.AreEqual(AsoK.T_TICK, timers[0][0]);
            Assert.AreEqual(rig.Now + AsoK.DEF_TICK_ACTIVE, rig.D[AsoK.D_TIMER_DUE + AsoK.T_TICK]);
            rig.Send(AsoK.EV_ACK, Other, 0, 0, 0, 0, 0.0, 0.1);
            Assert.AreEqual(0, rig.Last(AsoK.CMD_TIMER).Count, "the next tick is near enough now");
            rig.Tick(0.4);
            Assert.AreEqual(0, rig.Last(AsoK.CMD_TIMER).Count);
        }

        [Test]
        public void Tick_TheAuthoritySendsAFullBeatEveryBeatInterval()
        {
            KernelRig rig = KernelRig.Solo();
            int before = rig.Total(AsoK.CMD_SEND_BEAT, 1), hollow = rig.Total(AsoK.CMD_SEND_BEAT, 0);
            Assert.GreaterOrEqual(before, 1, "the takeover announced itself");
            double from = rig.Now;
            for (int i = 0; i < 20; i++) rig.Tick(2.0);
            int beats = rig.Total(AsoK.CMD_SEND_BEAT, 1) - before;
            double interval = rig.Cfg[AsoK.CD_BEAT_INTERVAL];
            Assert.That(beats, Is.InRange(8, 11), "40 s at one beat per " + interval + " s");
            Assert.AreEqual(hollow, rig.Total(AsoK.CMD_SEND_BEAT, 0), "no hollow beat from a client that holds state");
            Assert.LessOrEqual(rig.Now - rig.D[AsoK.D_LAST_BEAT_SENT], interval);
            Assert.Greater(rig.Now, from);
        }

        [Test]
        public void Step_ACoreThatWaitsForItsRetryIsNotAppliedAgainInEveryStep()
        {
            KernelRig rig = KernelRig.Solo();
            rig.Send(AsoK.EV_POST_SERIALIZE, AsoK.SYNC_CORE, 0, 0);
            int applied = rig.Total(AsoK.CMD_BACKEND_SPEED), sent = rig.Total(AsoK.CMD_SERIALIZE_CORE);
            for (int i = 0; i < 5; i++) rig.Send(AsoK.EV_ACK, Other, 0, 0, 0, 0, 0.0, 0.05);
            Assert.AreEqual(applied, rig.Total(AsoK.CMD_BACKEND_SPEED));
            Assert.AreEqual(sent, rig.Total(AsoK.CMD_SERIALIZE_CORE));
            rig.Send(AsoK.EV_ACK, Other, 0, 0, 0, 0, 0.0, 2.0);
            Assert.AreEqual(sent + 1, rig.Total(AsoK.CMD_SERIALIZE_CORE), "the retry goes out");
        }

        [Test]
        public void Step_WhatAnAuthorityWroteIsAppliedHereAlsoWhenTheEventOfTheStepTakesTheRole()
        {
            KernelRig rig = KernelRig.Pair();
            rig.Owner = Other;
            rig.Tick(0.5);
            rig.Owner = Me;
            rig.Tick(0.5);
            Assert.AreEqual(AsoK.R_CLAIM, rig.I[AsoK.I_ROLE]);
            int rev = rig.I[AsoK.I_REV];
            // The claim is over in this step, and its event is the heartbeat of a foreign epoch.
            rig.Send(AsoK.EV_NET_BEAT, Other, (Other << 20) | 90, (Other << 20) | 90, (Other << 20) | 90, (Other << 20) | 90, 0.0, 1.2);
            Assert.AreEqual(AsoK.R_CLAIM, rig.I[AsoK.I_ROLE]);
            Assert.AreNotEqual(rev, rig.I[AsoK.I_REV], "it was the authority for a moment");
            Assert.AreEqual(1, rig.Last(AsoK.CMD_BACKEND_SPEED).Count);
        }

        [Test]
        public void Tick_AnOwnerWithoutStateSendsAHollowBeatAfterTheDelay()
        {
            KernelRig rig = new KernelRig();
            rig.Owner = Me;
            rig.Send(AsoK.EV_INIT);
            rig.Roster(Other, Me);
            rig.Tick(1.0);
            Assert.AreEqual(AsoK.R_PASSIVE, rig.I[AsoK.I_ROLE]);
            Assert.AreEqual(0, rig.Total(AsoK.CMD_SEND_BEAT), "not before HOLLOW_DELAY");
            rig.Tick(1.5);
            Assert.AreEqual(1, rig.Total(AsoK.CMD_SEND_BEAT, 0));
            rig.Tick(2.0);
            Assert.AreEqual(1, rig.Total(AsoK.CMD_SEND_BEAT, 0), "one per BEAT_INTERVAL");
            rig.Tick(2.5);
            Assert.AreEqual(2, rig.Total(AsoK.CMD_SEND_BEAT, 0));
            Assert.AreEqual(0, rig.Total(AsoK.CMD_SEND_BEAT, 1));
            Assert.AreEqual(0, rig.Total(AsoK.CMD_SERIALIZE_CORE), "and nothing is serialised");
        }

        [Test]
        public void Tick_AViewerSendsNoBeat()
        {
            KernelRig rig = new KernelRig();
            rig.Send(AsoK.EV_INIT);
            rig.Roster(Other, Me);
            for (int i = 0; i < 5; i++) rig.Tick(2.0);
            Assert.AreEqual(AsoK.R_VIEWER, rig.I[AsoK.I_ROLE]);
            Assert.AreEqual(0, rig.Total(AsoK.CMD_SEND_BEAT));
        }

        [Test]
        public void Tick_AViewerThatNeverGotStateAsksForIt()
        {
            KernelRig rig = new KernelRig();
            rig.Send(AsoK.EV_INIT);
            rig.Roster(Other, Me);
            for (int i = 0; i < 3; i++) rig.Tick(2.0);
            Assert.GreaterOrEqual(rig.Total(AsoK.CMD_SEND_SYNC_PLEASE, AsoK.SYNC_ALL), 1, "AntiEntropy runs in the viewer's tick");
        }

        [Test]
        public void Tick_AClientAloneBootsTheInstanceAndActs()
        {
            KernelRig rig = KernelRig.Solo();
            Assert.AreEqual(1, rig.I[AsoK.I_SELF_BOOT]);
            Assert.AreEqual(1, rig.I[AsoK.I_HAS_STATE]);
            Assert.AreNotEqual(0, rig.I[AsoK.I_FLAGS] & AsoK.F_BOOTED);
            Assert.AreEqual(Me, rig.I[AsoK.I_AUTH_ID]);
            Assert.GreaterOrEqual(rig.Total(AsoK.CMD_SERIALIZE_CORE), 1);
            Assert.AreEqual(0, rig.Total(AsoK.CMD_SERIALIZE_QUEUE), "the queue is not sent ahead of the core it refers to");
            rig.Send(AsoK.EV_POST_SERIALIZE, AsoK.SYNC_CORE, 1, 200);
            Assert.AreEqual(1, rig.Total(AsoK.CMD_SERIALIZE_QUEUE));
            Assert.AreEqual(1, rig.Total(AsoK.CMD_SERIALIZE_HISTORY));
        }

        // ---- dispatch ----

        [Test]
        public void Dispatch_Roster()
        {
            KernelRig rig = new KernelRig();
            rig.Send(AsoK.EV_INIT);
            rig.Roster(Other, Me, 9);
            Assert.AreEqual(3, rig.I[AsoK.I_ROSTER_COUNT]);
            Assert.AreEqual(1, AsoRole.RosterIndex(rig.Bag, Me));
            Assert.AreEqual(2, AsoRole.RosterIndex(rig.Bag, 9));
        }

        [Test]
        public void Dispatch_User()
        {
            KernelRig rig = new KernelRig();
            rig.Send(AsoK.EV_INIT);
            rig.Send(AsoK.EV_USER, AsoK.USER_OFFSET, 0, 0, 0, 0, 2.5);
            Assert.AreEqual(2.5, rig.D[AsoK.D_USER_OFFSET]);
            rig.Send(AsoK.EV_USER, AsoK.USER_BACKEND, AsoK.BACKEND_AVPRO);
            Assert.AreEqual(AsoK.BACKEND_AVPRO, rig.I[AsoK.I_LOCAL_BACKEND]);
        }

        [Test]
        public void Dispatch_BackendStartAndLoopNeedTheSerialOfTheLoad()
        {
            KernelRig rig = new KernelRig();
            rig.Send(AsoK.EV_INIT);
            rig.I[AsoK.I_LOAD_SERIAL] = 6;
            rig.D[AsoK.D_PLAY_STARTED_AT] = 1.0;
            rig.Send(AsoK.EV_BACKEND_START, 5, 0, 0, 0, 0, 0.0, 1.0);
            Assert.AreEqual(1.0, rig.D[AsoK.D_PLAY_STARTED_AT]);
            rig.Send(AsoK.EV_BACKEND_START, 6, 0, 0, 0, 0, 0.0, 1.0);
            Assert.AreEqual(rig.Now, rig.D[AsoK.D_PLAY_STARTED_AT]);
            rig.Send(AsoK.EV_BACKEND_LOOP, 5);
            Assert.AreEqual(0, rig.Last(AsoK.CMD_RAISE).Count);
            rig.Send(AsoK.EV_BACKEND_LOOP, 6);
            Assert.AreEqual(1, rig.Last(AsoK.CMD_RAISE).Count);
            Assert.AreEqual(AsoK.RAISE_LOOP, rig.Last(AsoK.CMD_RAISE)[0][0]);
        }

        [Test]
        public void Dispatch_BackendTexture()
        {
            KernelRig rig = new KernelRig();
            rig.Send(AsoK.EV_INIT);
            rig.Send(AsoK.EV_BACKEND_TEXTURE, 1);
            Assert.AreEqual(1, rig.I[AsoK.I_HAS_TEXTURE]);
            rig.Send(AsoK.EV_BACKEND_TEXTURE, 0);
            Assert.AreEqual(0, rig.I[AsoK.I_HAS_TEXTURE]);
        }

        [Test]
        public void Dispatch_Ack()
        {
            KernelRig rig = new KernelRig();
            rig.Send(AsoK.EV_INIT);
            rig.D[AsoK.D_LAST_OWNER_SIGNAL] = 0.0;
            rig.Send(AsoK.EV_ACK, Other, 0, AsoK.RES_NOT_OWNER, 0, 0, 0.0, 1.0);
            Assert.AreEqual(1, rig.I[AsoK.I_HEARD_OTHERS]);
            Assert.AreEqual(rig.Now, rig.D[AsoK.D_LAST_OWNER_SIGNAL], "the sender is the owner this client sees");
        }

        [Test]
        public void Dispatch_BeatOfTheOwnerMakesItsEpochKnown()
        {
            KernelRig rig = new KernelRig();
            rig.Send(AsoK.EV_INIT);
            rig.Roster(Other, Me);
            rig.Send(AsoK.EV_NET_BEAT, Other, 0x100005, 0x100006, 0x100007, 0x100008);
            Assert.AreEqual(Other, rig.I[AsoK.I_KNOWN_AUTH_ID]);
            Assert.AreEqual(0x100005, rig.I[AsoK.I_KNOWN_AUTH_SEQ]);
            Assert.AreEqual(0x100006, rig.I[AsoK.I_BEAT_REV]);
            Assert.AreEqual(0x100007, rig.I[AsoK.I_BEAT_QREV]);
            Assert.AreEqual(0x100008, rig.I[AsoK.I_BEAT_HREV]);
            Assert.AreEqual(1, rig.I[AsoK.I_TIMER_ARMED + AsoK.T_REPORT], "the report for the new epoch is scheduled");
        }

        [Test]
        public void Dispatch_SyncPleaseMakesTheAuthoritySerialise()
        {
            KernelRig rig = KernelRig.Pair();
            for (int i = 0; i < 3; i++) rig.Tick(2.0);
            int core = rig.Total(AsoK.CMD_SERIALIZE_CORE), queue = rig.Total(AsoK.CMD_SERIALIZE_QUEUE);
            rig.Send(AsoK.EV_NET_SYNC_PLEASE, Other, AsoK.SYNC_CORE | AsoK.SYNC_QUEUE);
            Assert.AreEqual(core + 1, rig.Total(AsoK.CMD_SERIALIZE_CORE), "Flush ends the step of the authority");
            for (int i = 0; i < 3; i++) rig.Tick(2.0);
            Assert.AreEqual(queue + 1, rig.Total(AsoK.CMD_SERIALIZE_QUEUE));
        }

        [Test]
        public void Dispatch_PostSerialize()
        {
            KernelRig rig = KernelRig.Solo();
            Assert.AreNotEqual(AsoK.NO_TIME, rig.D[AsoK.D_CORE_OUTSTANDING]);
            rig.Send(AsoK.EV_POST_SERIALIZE, AsoK.SYNC_CORE, 1, 321);
            Assert.AreEqual(AsoK.NO_TIME, rig.D[AsoK.D_CORE_OUTSTANDING]);
            List<int[]> logs = rig.Last(AsoK.CMD_LOG);
            Assert.AreEqual(1, logs.Count);
            Assert.AreEqual(AsoK.LC_NET_BYTES, logs[0][1]);
            Assert.AreEqual(321, logs[0][2]);
        }

        [Test]
        public void Dispatch_ReceivedCoreIsAppliedOnAViewer()
        {
            KernelRig rig = new KernelRig();
            rig.Send(AsoK.EV_INIT);
            rig.Roster(Other, Me);
            int[] rx = (int[])rig.Bag[AsoK.BAG_RX_I];
            double[] rxd = (double[])rig.Bag[AsoK.BAG_RX_D];
            rx[AsoK.I_AUTH_ID] = Other;
            rx[AsoK.I_AUTH_SEQ] = 0x100001;
            rx[AsoK.I_REV] = 0x100002;
            rx[AsoK.I_FLAGS] = AsoK.F_BOOTED | AsoK.F_LOCKED;
            rxd[AsoK.D_SPEED] = 1.0;
            rig.Send(AsoK.EV_CORE_RECEIVED);
            Assert.AreEqual(1, rig.I[AsoK.I_CORE_EVER_RECEIVED]);
            Assert.AreEqual(Other, rig.I[AsoK.I_AUTH_ID]);
            Assert.AreEqual(0x100002, rig.I[AsoK.I_APPLIED_REV]);
            Assert.AreEqual(AsoK.F_BOOTED | AsoK.F_LOCKED, rig.I[AsoK.I_FLAGS]);
            Assert.AreEqual(0, rig.I[AsoK.I_HAS_STATE], "the queue and the history are still missing");
            rx[AsoK.I_QAUTH_ID] = Other;
            rx[AsoK.I_QREV] = 0x100003;
            rig.Send(AsoK.EV_QUEUE_RECEIVED);
            rx[AsoK.I_HAUTH_ID] = Other;
            rx[AsoK.I_HREV] = 0x100004;
            rig.Send(AsoK.EV_HISTORY_RECEIVED);
            rig.Step();
            Assert.AreEqual(1, rig.I[AsoK.I_HAS_STATE], "recomputed in every step");
        }

        [TestCase(AsoK.D_ANCHOR_SERVER, double.NaN)]
        [TestCase(AsoK.D_ANCHOR_MEDIA, double.PositiveInfinity)]
        [TestCase(AsoK.D_SPEED, double.NegativeInfinity)]
        [TestCase(AsoK.D_AB_END, double.NaN)]
        public void AReceivedCoreWithANonFiniteDoubleIsRefused(int slot, double value)
        {
            KernelRig rig = new KernelRig();
            rig.Send(AsoK.EV_INIT);
            rig.Roster(Other, Me);
            int[] rx = (int[])rig.Bag[AsoK.BAG_RX_I];
            double[] rxd = (double[])rig.Bag[AsoK.BAG_RX_D];
            rx[AsoK.I_AUTH_ID] = Other;
            rx[AsoK.I_AUTH_SEQ] = 0x100001;
            rx[AsoK.I_MEDIA_ID] = 0x100009;
            rxd[AsoK.D_SPEED] = 1.0;
            rxd[slot] = value;
            rig.Send(AsoK.EV_CORE_RECEIVED);
            Assert.AreEqual(0, rig.I[AsoK.I_CORE_EVER_RECEIVED]);
            Assert.AreEqual(0, rig.I[AsoK.I_MEDIA_ID]);
            List<int[]> logs = rig.Last(AsoK.CMD_LOG);
            Assert.AreEqual(1, logs.Count);
            Assert.AreEqual(AsoK.LOG_ERROR, logs[0][0]);
            Assert.AreEqual(AsoK.LC_KERNEL_BAD_CORE, logs[0][1]);
        }

        [Test]
        public void Dispatch_RequestOfAnotherPlayerReachesTheAuthorityWithItsArgumentsMovedDown()
        {
            KernelRig rig = KernelRig.Pair();
            rig.Clear();
            rig.ArgI[0] = Other;
            rig.ArgI[1] = AsoK.RF_MASTER;
            rig.ArgI[2] = AsoK.REQ_SET_REPEAT;
            rig.ArgI[3] = 1;
            rig.ArgI[4] = AsoK.REPEAT_ONE;
            Assert.IsTrue(AsoKernel.Post(rig.Bag, AsoK.EV_REQUEST, rig.ArgI, rig.ArgD, rig.ArgO));
            int rev = rig.I[AsoK.I_REV];
            rig.Step();
            Assert.AreEqual(AsoK.REPEAT_ONE, (rig.I[AsoK.I_FLAGS] & AsoK.F_REPEAT_MASK) >> AsoK.F_REPEAT_SHIFT);
            List<int[]> acks = rig.Last(AsoK.CMD_SEND_ACK);
            Assert.AreEqual(1, acks.Count);
            CollectionAssert.AreEqual(new[] { Other, 1, AsoK.RES_OK }, acks[0]);
            Assert.AreNotEqual(rev, rig.I[AsoK.I_REV], "FinishWrites ran at the end of the step");
            Assert.AreEqual(1, rig.Last(AsoK.CMD_SERIALIZE_CORE).Count, "and Flush after it");
            Assert.AreEqual(1, rig.Last(AsoK.CMD_RAISE).FindAll(r => r[0] == AsoK.RAISE_REPEAT_CHANGED).Count,
                "the authority applies its own edit before it flushes");
        }

        [Test]
        public void Dispatch_RequestToAClientThatIsNotTheAuthorityIsAnsweredNotOwner()
        {
            KernelRig rig = new KernelRig();
            rig.Send(AsoK.EV_INIT);
            rig.Roster(Other, Me);
            rig.Clear();
            rig.ArgI[0] = Other;
            rig.ArgI[2] = AsoK.REQ_SET_REPEAT;
            rig.ArgI[3] = 4;
            rig.ArgI[4] = AsoK.REPEAT_ONE;
            AsoKernel.Post(rig.Bag, AsoK.EV_REQUEST, rig.ArgI, rig.ArgD, rig.ArgO);
            rig.Step();
            CollectionAssert.AreEqual(new[] { Other, 4, AsoK.RES_NOT_OWNER }, rig.Last(AsoK.CMD_SEND_ACK)[0]);
            Assert.AreEqual(0, rig.I[AsoK.I_FLAGS] & AsoK.F_REPEAT_MASK);
        }

        [Test]
        public void PostRequest_OfTheActingOwnerIsAppliedInItsOwnStep()
        {
            KernelRig rig = KernelRig.Solo();
            rig.Clear();
            rig.ArgO[0] = new VRCUrl("https://example.com/video.mp4");
            rig.ArgO[1] = VRCUrl.Empty;
            rig.ArgD[0] = -1.0;
            int reqId = AsoKernel.PostRequest(rig.Bag, AsoK.REQ_PLAY_URL, rig.ArgI, rig.ArgD, rig.ArgO);
            Assert.Greater(reqId, 0);
            Assert.AreEqual(AsoK.RES_OK, rig.I[AsoK.I_LAST_REFUSAL]);
            Assert.AreEqual(1, AsoKernel.Pending(rig.Bag));
            Assert.AreEqual(AsoK.EV_LOCAL_REQUEST, AsoInbox.PeekEvent(rig.Bag));
            Assert.AreEqual(AsoK.REQ_PLAY_URL, AsoInbox.PeekArg(rig.Bag, 0));
            Assert.AreEqual(reqId, AsoInbox.PeekArg(rig.Bag, 1));
            rig.Step();
            Assert.AreNotEqual(0, rig.I[AsoK.I_MEDIA_ID]);
            Assert.AreEqual(AsoK.PHASE_LOADING, rig.I[AsoK.I_PHASE]);
            CollectionAssert.AreEqual(new[] { reqId, AsoK.RES_OK, 1 }, rig.Last(AsoK.CMD_REQUEST_RESULT)[0]);
            Assert.AreEqual(0, rig.Last(AsoK.CMD_SEND_REQUEST).Count, "the owner's own requests never travel as events");
            Assert.AreEqual(1, rig.Last(AsoK.CMD_SERIALIZE_CORE).Count);
            Assert.AreEqual(1, rig.Last(AsoK.CMD_LOAD_REQUEST).Count, "the authority's own playback follows its edit");
            Assert.AreEqual(AsoK.L_WAIT_SLOT, rig.I[AsoK.I_LOCAL]);
            Assert.AreEqual(1, rig.Last(AsoK.CMD_TIMER).FindAll(t => t[0] == AsoK.T_TICK).Count, "the tick is pulled in for the active phase");
            Assert.AreEqual(AsoK.DEF_TICK_ACTIVE, AsoKernel.TickInterval(rig.Bag), 1e-6);
        }

        [Test]
        public void PostRequest_OfAViewerIsSentToTheOwner()
        {
            KernelRig rig = new KernelRig();
            rig.Send(AsoK.EV_INIT);
            rig.Roster(Other, Me);
            rig.Clear();
            rig.ArgI[0] = AsoK.REPEAT_ALL;
            int reqId = AsoKernel.PostRequest(rig.Bag, AsoK.REQ_SET_REPEAT, rig.ArgI, rig.ArgD, rig.ArgO);
            Assert.Greater(reqId, 0);
            Assert.AreEqual(AsoK.REPEAT_ALL, rig.ArgI[0], "the caller's arguments are put back");
            rig.Step();
            List<int[]> sends = rig.Last(AsoK.CMD_SEND_REQUEST);
            Assert.AreEqual(1, sends.Count);
            int slot = sends[0][0];
            int[] pend = (int[])rig.Bag[AsoK.BAG_PEND_I];
            Assert.AreEqual(reqId, pend[slot * AsoK.P_STRIDE + AsoK.P_REQ_ID]);
            Assert.AreEqual(AsoK.REQ_SET_REPEAT, pend[slot * AsoK.P_STRIDE + AsoK.P_KIND]);
            Assert.AreEqual(AsoK.REPEAT_ALL, pend[slot * AsoK.P_STRIDE + AsoK.P_ARG + 2]);
            rig.Send(AsoK.EV_ACK, Other, reqId, AsoK.RES_LOCKED);
            CollectionAssert.AreEqual(new[] { reqId, AsoK.RES_LOCKED, 1 }, rig.Last(AsoK.CMD_REQUEST_RESULT)[0]);
            Assert.AreEqual(0, pend[slot * AsoK.P_STRIDE + AsoK.P_REQ_ID]);
        }

        [Test]
        public void PostRequest_IsRefusedAsBusyOnceTheInboxHoldsItsShare()
        {
            KernelRig rig = new KernelRig();
            rig.Send(AsoK.EV_INIT);
            rig.Roster(Other, Me);
            for (int i = 0; i < AsoK.INBOX_CAP - AsoK.INBOX_RESERVE; i++) Assert.IsTrue(rig.Post(AsoK.EV_ACK, Other));
            rig.Clear();
            rig.ArgI[0] = AsoK.REPEAT_ALL;
            Assert.AreEqual(-1, AsoKernel.PostRequest(rig.Bag, AsoK.REQ_SET_REPEAT, rig.ArgI, rig.ArgD, rig.ArgO));
            Assert.AreEqual(AsoK.RES_BUSY, rig.I[AsoK.I_LAST_REFUSAL]);
        }

        [Test]
        public void Precheck_ForwardsToTheAuthorityRulesWithoutChangingTheBag()
        {
            KernelRig rig = KernelRig.Solo();
            int[] before = (int[])rig.I.Clone();
            rig.Clear();
            rig.ArgI[0] = 7;
            Assert.AreEqual(AsoK.RES_INVALID, AsoKernel.Precheck(rig.Bag, AsoK.REQ_SET_REPEAT, rig.ArgI, rig.ArgD, rig.ArgO, Me, 0));
            rig.ArgI[0] = AsoK.REPEAT_ONE;
            Assert.AreEqual(AsoK.RES_OK, AsoKernel.Precheck(rig.Bag, AsoK.REQ_SET_REPEAT, rig.ArgI, rig.ArgD, rig.ArgO, Me, 0));
            CollectionAssert.AreEqual(before, rig.I);
        }

        // ---- 5.13 late join, 5.14 local state machine, through the kernel ----

        private static void ReceivePlaying(KernelRig rig, int mediaId, double startedAgo, bool paused)
        {
            int[] rx = (int[])rig.Bag[AsoK.BAG_RX_I];
            double[] rxd = (double[])rig.Bag[AsoK.BAG_RX_D];
            VRCUrl[] rxu = (VRCUrl[])rig.Bag[AsoK.BAG_RX_U];
            System.Array.Clear(rx, 0, rx.Length);
            rx[AsoK.I_AUTH_ID] = Other;
            rx[AsoK.I_AUTH_SEQ] = 0x100001;
            rx[AsoK.I_REV] = 0x100002;
            rx[AsoK.I_MEDIA_ID] = mediaId;
            rx[AsoK.I_DISC_SEQ] = 0x100003;
            rx[AsoK.I_PHASE] = AsoK.PHASE_PLAYING;
            rx[AsoK.I_FLAGS] = AsoK.F_BOOTED | (paused ? AsoK.F_PAUSED : 0);
            rx[AsoK.I_LIST_INDEX] = -1;
            rx[AsoK.I_TRACK_INDEX] = -1;
            rx[AsoK.I_HIST_CURSOR] = -1;
            rxd[AsoK.D_ANCHOR_SERVER] = rig.Server - startedAgo;
            rxd[AsoK.D_START_DELAY] = 0.0;
            rxd[AsoK.D_ANCHOR_MEDIA] = 50.0;
            rxd[AsoK.D_SPEED] = 1.0;
            rxd[AsoK.D_DURATION] = 600.0;
            rxu[AsoK.U_MAIN] = new VRCUrl("https://example.com/video.mp4");
            rxu[AsoK.U_ALT] = VRCUrl.Empty;
            rig.Send(AsoK.EV_CORE_RECEIVED);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void LateJoin_LoadsThroughTheSchedulerAndLandsOnTheSharedClock(bool paused)
        {
            KernelRig rig = new KernelRig();
            rig.I[AsoK.I_BACKEND_MASK] = 1 << AsoK.BACKEND_UNITY;
            rig.Send(AsoK.EV_INIT);
            rig.Roster(Other, Me);
            ReceivePlaying(rig, 0x100009, 100.0, paused);
            Assert.AreEqual(AsoK.L_WAIT_SLOT, rig.I[AsoK.I_LOCAL]);
            List<int[]> request = rig.Last(AsoK.CMD_LOAD_REQUEST);
            Assert.AreEqual(1, request.Count);
            Assert.AreEqual(AsoK.PRIO_ACTIVE, request[0][0]);
            Assert.AreEqual(0, rig.Last(AsoK.CMD_BACKEND_LOAD).Count, "a load is only issued for a granted slot");
            Assert.AreEqual(1, rig.Last(AsoK.CMD_TIMER).FindAll(t => t[0] == AsoK.T_TICK).Count, "the tick is pulled in for the active phase");

            rig.Send(AsoK.EV_SLOT_GRANTED, request[0][2], 0, 0, 0, 0, 0.0, 0.3);
            Assert.AreEqual(AsoK.L_LOADING, rig.I[AsoK.I_LOCAL]);
            List<int[]> load = rig.Last(AsoK.CMD_BACKEND_LOAD);
            Assert.AreEqual(1, load.Count);
            int serial = load[0][1];
            Assert.AreEqual(rig.I[AsoK.I_LOAD_SERIAL], serial);
            int speedAt = -1, loadAt = -1;
            for (int n = 0; n < rig.Count; n++)
            {
                if (rig.CmdI[n * 4] == AsoK.CMD_BACKEND_SPEED) speedAt = n;
                if (rig.CmdI[n * 4] == AsoK.CMD_BACKEND_LOAD) loadAt = n;
            }
            Assert.That(speedAt, Is.InRange(0, loadAt - 1), "the shared speed is set before the load (5.13)");

            rig.SampleFlags = AsoK.SAMPLE_READY | AsoK.SAMPLE_SETTLED;
            rig.SampleDur = 600.0;
            rig.Send(AsoK.EV_BACKEND_READY, serial + 1, 16, 9, AsoK.BACKEND_UNITY, 0, 0.0, 1.0);
            Assert.AreEqual(AsoK.L_LOADING, rig.I[AsoK.I_LOCAL], "a ready event of another load is ignored");
            rig.Send(AsoK.EV_BACKEND_READY, serial, 16, 9, AsoK.BACKEND_UNITY);
            Assert.AreEqual(paused ? AsoK.L_HOLD : AsoK.L_PLAYING, rig.I[AsoK.I_LOCAL]);
            Assert.AreEqual(1, rig.Last(AsoK.CMD_BACKEND_SEEK).Count);
            Assert.AreEqual(1, rig.Last(paused ? AsoK.CMD_BACKEND_PAUSE : AsoK.CMD_BACKEND_PLAY).Count);
            Assert.AreEqual(1, rig.Last(AsoK.CMD_SLOT_RESULT).Count);
            Assert.AreEqual(AsoK.SLOT_READY, rig.Last(AsoK.CMD_SLOT_RESULT)[0][1]);
            Assert.AreEqual(AsoK.REP_READY, rig.I[AsoK.I_REPORT_STATE]);
            Assert.AreEqual(1, rig.Last(AsoK.CMD_SEND_REPORT).Count, "the joiner reports ready and never waits for the authority");
            double seekTo = 0.0;
            for (int n = 0; n < rig.Count; n++) if (rig.CmdI[n * 4] == AsoK.CMD_BACKEND_SEEK) seekTo = rig.CmdD[n];
            Assert.AreEqual(paused ? 50.0 : 151.3, seekTo, paused ? 1e-9 : 1.6, "the anchor when paused, the running clock otherwise");
        }

        [Test]
        public void LateJoin_IntoAnEndedInstanceLoadsNothing()
        {
            KernelRig rig = new KernelRig();
            rig.Send(AsoK.EV_INIT);
            rig.Roster(Other, Me);
            int[] rx = (int[])rig.Bag[AsoK.BAG_RX_I];
            double[] rxd = (double[])rig.Bag[AsoK.BAG_RX_D];
            rx[AsoK.I_AUTH_ID] = Other;
            rx[AsoK.I_AUTH_SEQ] = 0x100001;
            rx[AsoK.I_MEDIA_ID] = 0x100009;
            rx[AsoK.I_PHASE] = AsoK.PHASE_ENDED;
            rxd[AsoK.D_SPEED] = 1.0;
            ((VRCUrl[])rig.Bag[AsoK.BAG_RX_U])[AsoK.U_MAIN] = new VRCUrl("https://example.com/video.mp4");
            rig.Send(AsoK.EV_CORE_RECEIVED);
            Assert.AreEqual(AsoK.L_NONE, rig.I[AsoK.I_LOCAL]);
            Assert.AreEqual(0, rig.Total(AsoK.CMD_LOAD_REQUEST));
            Assert.AreEqual(AsoK.OUT_STANDBY, rig.I[AsoK.I_OUT_STATE]);
        }

        [Test]
        public void ALoadWhoseReadyEventIsLostTimesOutInTheTick()
        {
            KernelRig rig = new KernelRig();
            rig.I[AsoK.I_BACKEND_MASK] = 1 << AsoK.BACKEND_UNITY;
            rig.Send(AsoK.EV_INIT);
            rig.Roster(Other, Me);
            ReceivePlaying(rig, 0x100009, 100.0, false);
            rig.Send(AsoK.EV_SLOT_GRANTED, rig.I[AsoK.I_ACTIVE_BACKEND]);
            Assert.AreEqual(AsoK.L_LOADING, rig.I[AsoK.I_LOCAL]);
            double until = rig.Now + rig.Cfg[AsoK.CD_LOAD_TIMEOUT];
            while (rig.Now + 0.5 <= until) rig.Tick(0.5);
            Assert.AreEqual(AsoK.L_LOADING, rig.I[AsoK.I_LOCAL]);
            rig.Tick(0.5);
            rig.Tick(0.5);
            Assert.AreEqual(AsoK.L_RETRY_WAIT, rig.I[AsoK.I_LOCAL], "LocalPlayback runs in the tick");
            Assert.AreEqual(AsoK.FAIL_TIMEOUT, rig.I[AsoK.I_LOCAL_FAIL_CLASS]);
            Assert.AreEqual(1, rig.I[AsoK.I_TIMER_ARMED + AsoK.T_RETRY]);
            double due = rig.D[AsoK.D_TIMER_DUE + AsoK.T_RETRY];
            while (rig.Now <= due + rig.Cfg[AsoK.CD_TIMER_LATE]) rig.Tick(0.5);
            Assert.AreEqual(AsoK.L_WAIT_SLOT, rig.I[AsoK.I_LOCAL], "the retry timer was lost too: the overdue rule runs it");
        }
    }
}
