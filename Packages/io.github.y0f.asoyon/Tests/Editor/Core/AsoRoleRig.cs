using System;
using System.Collections.Generic;
using System.Reflection;
using Asoyon.Core;
using VRC.SDKBase;

namespace Asoyon.Tests
{
    // One client's bag, driven the way AsoKernel.Step and its tick drive the role module.
    internal sealed class AsoRoleRig
    {
        public const double ServerAhead = 5000.0;

        public readonly object[] bag;
        public readonly int[] bi;
        public readonly double[] bd;
        public readonly double[] cd;
        public readonly int[] ri;
        public readonly double[] rd;
        public readonly int[] rx;
        public readonly int local;
        public double now = 100.0;
        public double server = 100.0 + ServerAhead;
        public int owner;
        public bool settled = true;

        public AsoRoleRig(int localId)
        {
            local = localId;
            bag = NewBag(localId);
            bi = (int[])bag[AsoK.BAG_I];
            bd = (double[])bag[AsoK.BAG_D];
            cd = (double[])bag[AsoK.BAG_CFG_D];
            ri = (int[])bag[AsoK.BAG_ROSTER_I];
            rd = (double[])bag[AsoK.BAG_ROSTER_D];
            rx = (int[])bag[AsoK.BAG_RX_I];
            owner = localId;
            Clock();
        }

        public static object[] NewBag(int localId)
        {
            object[] bag = new object[AsoK.BAG_COUNT];
            AsoKernel.Init(bag, localId, 12345);
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            bi[AsoK.I_LOCAL_ID] = localId;
            if (bi[AsoK.I_RNG] == 0) bi[AsoK.I_RNG] = 12345;
            if (bd[AsoK.D_SPEED] == 0.0) bd[AsoK.D_SPEED] = 1.0;
            Configure(bag);
            bag[AsoK.BAG_CMD_I] = new int[AsoK.CMD_CAP * 4];
            bag[AsoK.BAG_CMD_D] = new double[AsoK.CMD_CAP];
            bag[AsoK.BAG_CMD_O] = new object[AsoK.CMD_CAP];
            bi[AsoK.I_CMD_COUNT] = 0;
            AsoRole.Reset(bag);
            bi[AsoK.I_FIRST_STEP_DONE] = 1;
            return bag;
        }

        private static void Configure(object[] bag)
        {
            int[] ci = bag[AsoK.BAG_CFG_I] as int[];
            if (ci == null || ci.Length < AsoK.CI_COUNT) bag[AsoK.BAG_CFG_I] = ci = new int[AsoK.CI_COUNT];
            double[] cd = bag[AsoK.BAG_CFG_D] as double[];
            if (cd == null || cd.Length < AsoK.CD_COUNT) bag[AsoK.BAG_CFG_D] = cd = new double[AsoK.CD_COUNT];
            foreach (FieldInfo field in typeof(AsoK).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (!field.Name.StartsWith("DEF_", StringComparison.Ordinal)) continue;
                string name = field.Name.Substring(4);
                FieldInfo index = typeof(AsoK).GetField((field.FieldType == typeof(double) ? "CD_" : "CI_") + name);
                if (index == null) continue;
                int at = (int)index.GetRawConstantValue();
                if (field.FieldType == typeof(double)) cd[at] = (double)field.GetRawConstantValue();
                else ci[at] = (int)field.GetRawConstantValue();
            }
            ci[AsoK.CI_QUEUE_CAP] = 24;
            ci[AsoK.CI_HISTORY_CAP] = 8;
            ci[AsoK.CI_QUEUE_BYTES] = 6000;
            ci[AsoK.CI_HISTORY_BYTES] = 2000;
            ci[AsoK.CI_MAX_URL] = 512;
            ci[AsoK.CI_MAX_SUB_URL] = 256;
            cd[AsoK.CD_SPEED_MIN] = 0.25;
            cd[AsoK.CD_SPEED_MAX] = 2.0;
        }

        public int Role { get { return bi[AsoK.I_ROLE]; } }
        public bool Confirmed { get { return bi[AsoK.I_CONFIRMED] != 0; } }

        private void Clock()
        {
            bd[AsoK.D_NOW_LOCAL] = now;
            bd[AsoK.D_NOW_SERVER] = server;
            bi[AsoK.I_OWNER_ID] = owner;
            bi[AsoK.I_SAMPLE_FLAGS] = settled ? AsoK.SAMPLE_SETTLED : 0;
        }

        // What Step does before it dispatches an event.
        public double Step(double dt = 0.0, bool resume = false)
        {
            now += dt;
            server += dt;
            Clock();
            bi[AsoK.I_CMD_COUNT] = 0;
            double before = bd[AsoK.D_TIMER_DUE + AsoK.T_TICK];
            AsoRole.UpdateRole(bag, resume);
            AsoRole.HasState(bag);
            return before;
        }

        // The role part of the T_TICK handler.
        public void Tick(double dt = 0.5, double interval = 0.5)
        {
            Step(dt);
            bd[AsoK.D_TIMER_DUE + AsoK.T_TICK] = now + interval;
            AsoRole.Doubt(bag);
            AsoRole.BootCheck(bag);
            if (Role == AsoK.R_AUTHORITY)
            {
                if (!Confirmed) AsoRole.ConfirmCheck(bag);
            }
            else if (Role == AsoK.R_VIEWER)
            {
                AsoLiveness.Tick(bag);
                AsoRole.AntiEntropy(bag);
            }
        }

        public void Run(double seconds, double interval = 0.5)
        {
            double until = now + seconds - 1e-9;
            while (now < until) Tick(interval, interval);
        }

        // Pairs of id and flags.
        public void Roster(params int[] idsAndFlags)
        {
            int count = idsAndFlags.Length / 2;
            int[] ids = new int[count];
            int[] flags = new int[count];
            for (int i = 0; i < count; i++)
            {
                ids[i] = idsAndFlags[2 * i];
                flags[i] = idsAndFlags[2 * i + 1];
            }
            AsoRole.OnRoster(bag, count, ids, flags);
        }

        public void Players(params int[] ids)
        {
            int[] flags = new int[ids.Length];
            AsoRole.OnRoster(bag, ids.Length, ids, flags);
        }

        public void HoldAll()
        {
            bi[AsoK.I_CORE_EVER_RECEIVED] = 1;
            bi[AsoK.I_QUEUE_EVER_RECEIVED] = 1;
            bi[AsoK.I_HISTORY_EVER_RECEIVED] = 1;
        }

        public static int Stamp(int playerId, int counter)
        {
            return (playerId << 20) | counter;
        }

        public void ReceiveCore(int authId, int authSeq, int rev, int mediaId = 0)
        {
            Array.Clear(rx, 0, rx.Length);
            rx[AsoK.I_AUTH_ID] = authId;
            rx[AsoK.I_AUTH_SEQ] = authSeq;
            rx[AsoK.I_REV] = rev;
            rx[AsoK.I_MEDIA_ID] = mediaId;
            AsoRole.OnCoreReceived(bag);
        }

        public void ReceiveQueue(int authId, int qRev, int playingId = 0)
        {
            Array.Clear(rx, 0, rx.Length);
            rx[AsoK.I_QAUTH_ID] = authId;
            rx[AsoK.I_QREV] = qRev;
            rx[AsoK.I_QPLAYING_ID] = playingId;
            AsoRole.OnQueueReceived(bag);
        }

        public void ReceiveHistory(int authId, int hRev, int lastMediaId = 0)
        {
            Array.Clear(rx, 0, rx.Length);
            rx[AsoK.I_HAUTH_ID] = authId;
            rx[AsoK.I_HREV] = hRev;
            rx[AsoK.I_HLAST_MEDIA_ID] = lastMediaId;
            AsoRole.OnHistoryReceived(bag);
        }

        public void ReceiveAll(int authId, int authSeq, int rev, int qRev, int hRev)
        {
            ReceiveCore(authId, authSeq, rev);
            ReceiveQueue(authId, qRev);
            ReceiveHistory(authId, hRev);
        }

        public List<int[]> Commands(int code)
        {
            List<int[]> found = new List<int[]>();
            int[] ci = (int[])bag[AsoK.BAG_CMD_I];
            for (int i = 0; i < bi[AsoK.I_CMD_COUNT]; i++)
            {
                if (ci[i * 4] == code) found.Add(new[] { ci[i * 4 + 1], ci[i * 4 + 2], ci[i * 4 + 3] });
            }
            return found;
        }

        // A viewer of `ownerId` that holds all three objects and has heard from the owner just now.
        public static AsoRoleRig Viewer(int localId, int ownerId, params int[] players)
        {
            AsoRoleRig rig = new AsoRoleRig(localId);
            rig.owner = ownerId;
            rig.Step();
            rig.Players(players);
            rig.HoldAll();
            rig.Step();
            return rig;
        }

        // An acting, confirmed authority.
        public static AsoRoleRig Authority(int localId, params int[] players)
        {
            AsoRoleRig rig = new AsoRoleRig(localId);
            rig.owner = localId;
            rig.Players(players);
            rig.HoldAll();
            rig.Step();
            rig.Step(1.0);
            return rig;
        }
    }
}
