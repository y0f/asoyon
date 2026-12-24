using System;
using System.Reflection;
using Asoyon.Core;
using NUnit.Framework;
using VRC.SDKBase;

namespace Asoyon.Tests
{
    // One client's bag with the clocks, the sample and the command buffer a kernel step would provide.
    public class SyncRig
    {
        public const string Url = "https://example.com/a.mp4";

        public readonly object[] Bag = new object[AsoK.BAG_COUNT];
        public readonly int[] I;
        public readonly double[] D;
        public readonly int[] CfgI;
        public readonly double[] CfgD;

        public SyncRig()
        {
            AsoKernel.Init(Bag, 1, 12345);
            Fill(AsoK.BAG_I, new int[512]);
            Fill(AsoK.BAG_D, new double[160]);
            Fill(AsoK.BAG_S, new string[4]);
            Fill(AsoK.BAG_U, new VRCUrl[2]);
            Fill(AsoK.BAG_SUB_URL, new VRCUrl[0]);
            Fill(AsoK.BAG_SUB_LANG, new string[0]);
            Fill(AsoK.BAG_SUB_BY, new int[0]);
            Fill(AsoK.BAG_GRANTS, new int[0]);
            Fill(AsoK.BAG_CFG_I, new int[AsoK.CI_COUNT]);
            Fill(AsoK.BAG_CFG_D, new double[AsoK.CD_COUNT]);
            Fill(AsoK.BAG_CFG_URL, new VRCUrl[2]);
            Fill(AsoK.BAG_CONTENT, new object[0]);
            Fill(AsoK.BAG_ROSTER_I, new int[AsoK.ROSTER_CAP * 32]);
            Fill(AsoK.BAG_ROSTER_D, new double[AsoK.ROSTER_CAP * 4]);
            Fill(AsoK.BAG_DEAD_I, new int[8]);
            Fill(AsoK.BAG_DEAD_D, new double[8]);
            Bag[AsoK.BAG_CMD_I] = new int[AsoK.CMD_CAP * 4];
            Bag[AsoK.BAG_CMD_D] = new double[AsoK.CMD_CAP];
            Bag[AsoK.BAG_CMD_O] = new object[AsoK.CMD_CAP];
            I = (int[])Bag[AsoK.BAG_I];
            D = (double[])Bag[AsoK.BAG_D];
            CfgI = (int[])Bag[AsoK.BAG_CFG_I];
            CfgD = (double[])Bag[AsoK.BAG_CFG_D];
            Defaults();
            I[AsoK.I_LOCAL_ID] = 1;
            I[AsoK.I_RNG] = 12345;
            I[AsoK.I_ACTIVE_BACKEND] = AsoK.BACKEND_UNITY;
            I[AsoK.I_ATTEMPT] = 1;
            D[AsoK.D_SPEED] = 1.0;
            D[AsoK.D_NOW_SERVER] = 5000.0;
            D[AsoK.D_NOW_LOCAL] = 300.0;
            AsoSync.OnUser(Bag, 0, 0, 0.0);
        }

        private void Fill(int slot, object array)
        {
            if (Bag[slot] == null) Bag[slot] = array;
        }

        private void Defaults()
        {
            foreach (FieldInfo field in typeof(AsoK).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (!field.Name.StartsWith("DEF_", StringComparison.Ordinal)) continue;
                string name = field.Name.Substring(4);
                FieldInfo slot = typeof(AsoK).GetField((field.FieldType == typeof(int) ? "CI_" : "CD_") + name);
                Assert.IsNotNull(slot, name);
                int index = (int)slot.GetRawConstantValue();
                if (field.FieldType == typeof(int)) CfgI[index] = (int)field.GetRawConstantValue();
                else CfgD[index] = (double)field.GetRawConstantValue();
            }
            CfgD[AsoK.CD_SPEED_MIN] = 0.25;
            CfgD[AsoK.CD_SPEED_MAX] = 3.0;
        }

        public double Now { get { return D[AsoK.D_NOW_LOCAL]; } }
        public int Local { get { return I[AsoK.I_LOCAL]; } }
        public double Tol { get { return D[AsoK.D_TOL]; } }

        public SyncRig Media(int phase)
        {
            I[AsoK.I_MEDIA_ID] = 7;
            I[AsoK.I_PHASE] = phase;
            I[AsoK.I_DISC_SEQ] = 3;
            ((VRCUrl[])Bag[AsoK.BAG_U])[AsoK.U_MAIN] = new VRCUrl(Url);
            D[AsoK.D_DURATION] = 600.0;
            return this;
        }

        public SyncRig Anchor(double media, double startedAgo)
        {
            D[AsoK.D_ANCHOR_SERVER] = D[AsoK.D_NOW_SERVER] - startedAgo;
            D[AsoK.D_START_DELAY] = 0.0;
            D[AsoK.D_ANCHOR_MEDIA] = media;
            return this;
        }

        // The shared clock stands at pos and is moving.
        public SyncRig At(double pos)
        {
            double speed = D[AsoK.D_SPEED];
            return pos >= 10.0 * speed ? Anchor(pos - 10.0 * speed, 10.0) : Anchor(0.0, pos / speed);
        }

        // The client has applied the current core and its backend holds the media.
        public SyncRig Loaded(int local, double localDuration, double samplePos)
        {
            I[AsoK.I_LOCAL] = local;
            I[AsoK.I_APPLIED_MEDIA_ID] = I[AsoK.I_MEDIA_ID];
            I[AsoK.I_APPLIED_DISC_SEQ] = I[AsoK.I_DISC_SEQ];
            I[AsoK.I_APPLIED_RELOAD_SEQ] = I[AsoK.I_RELOAD_SEQ];
            I[AsoK.I_APPLIED_HINTS] = I[AsoK.I_FLAGS] & (AsoK.F_LIVE_HINT | AsoK.F_BACKEND_HINT_MASK);
            I[AsoK.I_LOAD_MEDIA_ID] = I[AsoK.I_MEDIA_ID];
            I[AsoK.I_LOAD_SERIAL] = 1;
            I[AsoK.I_HAS_TEXTURE] = 1;
            I[AsoK.I_SAMPLE_FLAGS] = AsoK.SAMPLE_READY | AsoK.SAMPLE_PLAYING | AsoK.SAMPLE_SETTLED;
            I[AsoK.I_OUT_STATE] = local == AsoK.L_PLAYING ? AsoK.OUT_PLAYING : AsoK.OUT_PAUSED;
            string[] s = (string[])Bag[AsoK.BAG_S];
            VRCUrl main = ((VRCUrl[])Bag[AsoK.BAG_U])[AsoK.U_MAIN];
            s[AsoK.S_APPLIED_MAIN] = main == null ? "" : main.Get();
            s[AsoK.S_APPLIED_ALT] = "";
            D[AsoK.D_LOCAL_DURATION] = localDuration;
            D[AsoK.D_SAMPLE_DUR] = localDuration;
            D[AsoK.D_DUR_AT_READY] = localDuration > 0.0 ? localDuration : AsoK.NO_TIME;
            D[AsoK.D_POS_AT_READY] = 0.0;
            D[AsoK.D_SAMPLE_POS] = samplePos;
            D[AsoK.D_LAST_POS] = samplePos - 1.0;
            D[AsoK.D_LOADED_SPEED] = D[AsoK.D_SPEED];
            D[AsoK.D_PLAY_STARTED_AT] = Now;
            D[AsoK.D_TOL] = CfgD[AsoK.CD_TOL_UNITY];
            Step();
            Seen();
            return this;
        }

        // What the kernel does before it handles an event.
        public void Step()
        {
            D[AsoK.D_PREV_TARGET] = AsoSync.Fold(Bag, AsoSync.RawPosition(Bag) + D[AsoK.D_USER_OFFSET]);
            D[AsoK.D_PREV_RATE] = AsoSync.Moving(Bag) ? D[AsoK.D_SPEED] : 0.0;
            I[AsoK.I_PREV_PAUSED] = (I[AsoK.I_FLAGS] & AsoK.F_PAUSED) != 0 ? 1 : 0;
            Mark();
        }

        // Brings the listener-event shadows in line with the core, so only a later change is raised.
        public void Seen()
        {
            I[AsoK.I_SEEN_MEDIA_ID] = I[AsoK.I_MEDIA_ID];
            I[AsoK.I_SEEN_DISC_SEQ] = I[AsoK.I_DISC_SEQ];
            I[AsoK.I_SEEN_PHASE] = I[AsoK.I_PHASE];
            I[AsoK.I_SEEN_FLAGS] = I[AsoK.I_FLAGS];
            D[AsoK.D_SEEN_SPEED] = D[AsoK.D_SPEED];
            D[AsoK.D_SEEN_DURATION] = D[AsoK.D_DURATION];
            D[AsoK.D_SEEN_AB_START] = D[AsoK.D_AB_START];
            D[AsoK.D_SEEN_AB_END] = D[AsoK.D_AB_END];
        }

        public void Advance(double seconds)
        {
            D[AsoK.D_NOW_SERVER] += seconds;
            D[AsoK.D_NOW_LOCAL] += seconds;
        }

        // A tick of local playback after dt seconds, with the decoder err seconds away from the target.
        public void Tick(double dt, double err)
        {
            Advance(dt);
            D[AsoK.D_SAMPLE_POS] = AsoSync.LocalTarget(Bag) + err;
            bool sought = Sought;
            Step();
            AsoSync.LocalPlayback(Bag);
            if (sought) seeks++;
        }

        private int seeks;

        // Seeks issued by Tick calls so far, the last one included.
        public int Seeks { get { return seeks + (Sought ? 1 : 0); } }

        public void Mark()
        {
            I[AsoK.I_CMD_COUNT] = 0;
            D[AsoK.D_SEEK_ISSUED_AT] = -1.0;
            D[AsoK.D_SEEK_SETTLE_UNTIL] = 0.0;
        }

        public bool Sought { get { return D[AsoK.D_SEEK_ISSUED_AT] != -1.0; } }
        public double SeekTarget { get { return D[AsoK.D_SEEK_TARGET]; } }

        public void Flag(int flag, bool on)
        {
            if (on) I[AsoK.I_FLAGS] |= flag;
            else I[AsoK.I_FLAGS] &= ~flag;
        }

        public void Repeat(int mode)
        {
            I[AsoK.I_FLAGS] = (I[AsoK.I_FLAGS] & ~AsoK.F_REPEAT_MASK) | (mode << AsoK.F_REPEAT_SHIFT);
        }

        public void AB(double a, double b)
        {
            D[AsoK.D_AB_START] = a;
            D[AsoK.D_AB_END] = b;
        }

        public int Count(int code)
        {
            int[] cmdI = (int[])Bag[AsoK.BAG_CMD_I];
            int n = 0;
            for (int k = 0; k < I[AsoK.I_CMD_COUNT]; k++) if (cmdI[k * 4] == code) n++;
            return n;
        }

        private int Last(int code, int i0)
        {
            int[] cmdI = (int[])Bag[AsoK.BAG_CMD_I];
            for (int k = I[AsoK.I_CMD_COUNT] - 1; k >= 0; k--)
            {
                if (cmdI[k * 4] == code && (i0 < 0 || cmdI[k * 4 + 1] == i0)) return k;
            }
            return -1;
        }

        public void Expect(int code)
        {
            Assert.Greater(Count(code), 0, "command " + code);
        }

        public void ExpectNone(int code)
        {
            Assert.AreEqual(0, Count(code), "command " + code);
        }

        public void ExpectCount(int code, int count)
        {
            Assert.AreEqual(count, Count(code), "command " + code);
        }

        public void ExpectD(int code, double d)
        {
            int k = Last(code, -1);
            Assert.GreaterOrEqual(k, 0, "command " + code);
            Assert.AreEqual(d, ((double[])Bag[AsoK.BAG_CMD_D])[k], 1e-9, "command " + code);
        }

        public void ExpectI(int code, int i0)
        {
            Assert.GreaterOrEqual(Last(code, i0), 0, "command " + code + " with " + i0);
        }

        public void ExpectNoI(int code, int i0)
        {
            Assert.Less(Last(code, i0), 0, "command " + code + " with " + i0);
        }

        public void ExpectRaise(int what, bool raised)
        {
            if (raised) ExpectI(AsoK.CMD_RAISE, what);
            else ExpectNoI(AsoK.CMD_RAISE, what);
        }

        public void ExpectTimer(int id, double delay)
        {
            Assert.AreNotEqual(0, I[AsoK.I_TIMER_ARMED + id], "timer " + id);
            Assert.AreEqual(Now + delay, D[AsoK.D_TIMER_DUE + id], 1e-6, "timer " + id);
        }

        public void ExpectNoTimer(int id)
        {
            Assert.AreEqual(0, I[AsoK.I_TIMER_ARMED + id], "timer " + id);
        }

        public void ExpectReport(int state)
        {
            Assert.AreEqual(state, I[AsoK.I_REPORT_STATE], "report");
        }

        // No command of this step may hand the shell a NaN or an infinity. Clears the buffer for the next call.
        public void ExpectFiniteCommands()
        {
            double[] cmdD = (double[])Bag[AsoK.BAG_CMD_D];
            int[] cmdI = (int[])Bag[AsoK.BAG_CMD_I];
            for (int k = 0; k < I[AsoK.I_CMD_COUNT]; k++)
            {
                Assert.IsTrue(AsoNum.IsFinite(cmdD[k]), "command " + cmdI[k * 4] + " with " + cmdI[k * 4 + 1] + " carries " + cmdD[k]);
            }
            I[AsoK.I_CMD_COUNT] = 0;
        }
    }
}
