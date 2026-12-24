using System;
using System.Reflection;
using Asoyon.Core;
using VRC.SDKBase;

namespace Asoyon.Tests.Sim
{
    public sealed class SimSnapshot
    {
        public int Which;
        public int Writer;
        public long Serial;
        public double SentAt;
        public int Bytes;
        public readonly int[] I = new int[32];
        public readonly double[] D = new double[8];
        public string Title = "";
        public VRCUrl Main = VRCUrl.Empty;
        public VRCUrl Alt = VRCUrl.Empty;
        public readonly object[] Arr = new object[20];

        public int[] Ids()
        {
            int slot = Which == AsoK.SYNC_QUEUE ? AsoK.BAG_Q_ID : AsoK.BAG_H_ID;
            return (int[])Arr[slot - AsoK.BAG_SUB_URL];
        }
    }

    // The shell's field-to-bag map of Appendix C.2: which bag slots belong to which synced object.
    public static class SimBag
    {
        public const int SCHED_SLOTS = 16;
        public const int I_TEST_MUTATION = 384;

        public static int ObjectOfInt(int index)
        {
            if (index <= AsoK.I_QREV_SEEN) return AsoK.SYNC_CORE;
            if (index >= AsoK.I_QREV && index <= AsoK.I_QPLAYING_ID) return AsoK.SYNC_QUEUE;
            if (index >= AsoK.I_HREV && index <= AsoK.I_HLAST_MEDIA_ID) return AsoK.SYNC_HISTORY;
            return 0;
        }

        public static int FirstArray(int which)
        {
            return which == AsoK.SYNC_CORE ? AsoK.BAG_SUB_URL : which == AsoK.SYNC_QUEUE ? AsoK.BAG_Q_ID : AsoK.BAG_H_ID;
        }

        public static int LastArray(int which)
        {
            return which == AsoK.SYNC_CORE ? AsoK.BAG_GRANTS : which == AsoK.SYNC_QUEUE ? AsoK.BAG_Q_SUBLANG : AsoK.BAG_H_SUBLANG;
        }

        public static bool IsFloatField(int index)
        {
            return index == AsoK.D_START_DELAY || index == AsoK.D_SPEED || index == AsoK.D_DURATION
                || index == AsoK.D_AB_START || index == AsoK.D_AB_END;
        }

        public static bool IsByteField(int index)
        {
            return index == AsoK.I_PHASE || index == AsoK.I_DURATION_SRC || index == AsoK.I_FAIL_REASON;
        }

        // |active| of 5.8 as this client's own roster has it: records that are not marked suspended.
        public static int Active(object[] bag)
        {
            int[] roster = (int[])bag[AsoK.BAG_ROSTER_I];
            int count = ((int[])bag[AsoK.BAG_I])[AsoK.I_ROSTER_COUNT], active = 0;
            for (int i = 0; i < count; i++)
            {
                if ((roster[i * AsoK.RS_STRIDE + AsoK.RS_FLAGS] & AsoK.RF_SUSPENDED) == 0) active++;
            }
            return active;
        }

        public static void Allocate(object[] bag)
        {
            Ensure(bag, AsoK.BAG_I, () => new int[512]);
            Ensure(bag, AsoK.BAG_D, () => new double[160]);
            Ensure(bag, AsoK.BAG_S, () => new[] { "", "", "", "" });
            Ensure(bag, AsoK.BAG_U, () => new[] { VRCUrl.Empty, VRCUrl.Empty });
            AllocateEntries(bag, AsoK.BAG_SUB_URL, false);
            Ensure(bag, AsoK.BAG_GRANTS, () => new int[0]);
            AllocateEntries(bag, AsoK.BAG_Q_ID, true);
            AllocateEntries(bag, AsoK.BAG_H_ID, true);
            Ensure(bag, AsoK.BAG_RX_I, () => new int[32]);
            Ensure(bag, AsoK.BAG_RX_D, () => new double[8]);
            Ensure(bag, AsoK.BAG_RX_S, () => new[] { "" });
            Ensure(bag, AsoK.BAG_RX_U, () => new[] { VRCUrl.Empty, VRCUrl.Empty });
            Ensure(bag, AsoK.BAG_RX_ARR, () => new object[20]);
            Ensure(bag, AsoK.BAG_CFG_NAMES, () => new string[0]);
            Ensure(bag, AsoK.BAG_CFG_DOMAINS, () => new string[0]);
            Ensure(bag, AsoK.BAG_CFG_URL, () => new[] { VRCUrl.Empty, VRCUrl.Empty });
            Ensure(bag, AsoK.BAG_CFG_HOSTS, () => new string[0]);
            Ensure(bag, AsoK.BAG_CONTENT, () => new object[0]);
            Ensure(bag, AsoK.BAG_ROSTER_I, () => new int[AsoK.ROSTER_CAP * AsoK.RS_STRIDE]);
            Ensure(bag, AsoK.BAG_ROSTER_D, () => new double[AsoK.ROSTER_CAP * AsoK.RD_STRIDE]);
            Ensure(bag, AsoK.BAG_PEND_I, () => new int[AsoK.PENDING_CAP * AsoK.P_STRIDE]);
            Ensure(bag, AsoK.BAG_PEND_D, () => new double[AsoK.PENDING_CAP * AsoK.PD_STRIDE]);
            Ensure(bag, AsoK.BAG_PEND_O, () => new object[AsoK.PENDING_CAP * AsoK.PO_STRIDE]);
            Ensure(bag, AsoK.BAG_STAGE_I, () => new int[AsoK.STAGE_CAP * 12]);
            Ensure(bag, AsoK.BAG_STAGE_D, () => new double[AsoK.STAGE_CAP * 4]);
            Ensure(bag, AsoK.BAG_STAGE_O, () => new object[AsoK.STAGE_CAP * 6]);
            Ensure(bag, AsoK.BAG_INBOX_I, () => new int[AsoK.INBOX_CAP * (AsoK.ARG_I + 1)]);
            Ensure(bag, AsoK.BAG_INBOX_D, () => new double[AsoK.INBOX_CAP * AsoK.ARG_D]);
            Ensure(bag, AsoK.BAG_INBOX_O, () => new object[AsoK.INBOX_CAP * AsoK.ARG_O]);
            Ensure(bag, AsoK.BAG_DEAD_I, () => new int[8]);
            Ensure(bag, AsoK.BAG_DEAD_D, () => new double[8]);
        }

        private static void AllocateEntries(object[] bag, int first, bool entries)
        {
            if (!entries)
            {
                Ensure(bag, first, () => new VRCUrl[0]);
                Ensure(bag, first + 1, () => new string[0]);
                Ensure(bag, first + 2, () => new int[0]);
                return;
            }
            Ensure(bag, first, () => new int[0]);
            Ensure(bag, first + 1, () => new VRCUrl[0]);
            Ensure(bag, first + 2, () => new VRCUrl[0]);
            Ensure(bag, first + 3, () => new string[0]);
            Ensure(bag, first + 4, () => new int[0]);
            Ensure(bag, first + 5, () => new byte[0]);
            Ensure(bag, first + 6, () => new VRCUrl[0]);
            Ensure(bag, first + 7, () => new string[0]);
        }

        private static void Ensure(object[] bag, int slot, Func<object> make)
        {
            if (bag[slot] == null) bag[slot] = make();
        }

        public static void InstallConfig(object[] bag, int[] cfgI, double[] cfgD, int[] tiers)
        {
            bag[AsoK.BAG_CFG_I] = cfgI;
            bag[AsoK.BAG_CFG_D] = cfgD;
            bag[AsoK.BAG_CFG_TIERS] = tiers;
        }

        public static double[] DefaultCfgD()
        {
            double[] values = new double[AsoK.CD_COUNT];
            foreach (FieldInfo field in Constants("CD_"))
            {
                FieldInfo def = typeof(AsoK).GetField("DEF_" + field.Name.Substring(3));
                if (def != null) values[(int)field.GetRawConstantValue()] = Convert.ToDouble(def.GetRawConstantValue());
            }
            values[AsoK.CD_SPEED_MIN] = 0.25;
            values[AsoK.CD_SPEED_MAX] = 2.0;
            values[AsoK.CD_NEAR_RADIUS] = 15.0;
            return values;
        }

        public static int[] DefaultCfgI()
        {
            int[] values = new int[AsoK.CI_COUNT];
            foreach (FieldInfo field in Constants("CI_"))
            {
                FieldInfo def = typeof(AsoK).GetField("DEF_" + field.Name.Substring(3));
                if (def != null) values[(int)field.GetRawConstantValue()] = (int)def.GetRawConstantValue();
            }
            values[AsoK.CI_PREFER_UNITY_FILES] = 1;
            values[AsoK.CI_MASTER_COUNTS] = 1;
            values[AsoK.CI_INSTANCE_OWNER_COUNTS] = 1;
            values[AsoK.CI_MAX_URL] = 512;
            values[AsoK.CI_MAX_SUB_URL] = 256;
            values[AsoK.CI_QUEUE_CAP] = 24;
            values[AsoK.CI_HISTORY_CAP] = 8;
            values[AsoK.CI_QUEUE_BYTES] = 6000;
            values[AsoK.CI_HISTORY_BYTES] = 2000;
            return values;
        }

        private static FieldInfo[] Constants(string prefix)
        {
            FieldInfo[] all = typeof(AsoK).GetFields(BindingFlags.Public | BindingFlags.Static);
            return Array.FindAll(all, f => f.IsLiteral && f.Name.StartsWith(prefix, StringComparison.Ordinal) && !f.Name.EndsWith("_COUNT", StringComparison.Ordinal));
        }

        public static SimSnapshot Capture(object[] bag, int which, int writer, long serial, double now)
        {
            int[] bagI = (int[])bag[AsoK.BAG_I];
            SimSnapshot snap = new SimSnapshot { Which = which, Writer = writer, Serial = serial, SentAt = now };
            for (int i = 0; i < snap.I.Length; i++)
            {
                if (ObjectOfInt(i) != which) continue;
                snap.I[i] = which == AsoK.SYNC_CORE && IsByteField(i) ? AsoNum.MaskByte(bagI[i]) : bagI[i];
            }
            if (which == AsoK.SYNC_CORE)
            {
                double[] bagD = (double[])bag[AsoK.BAG_D];
                for (int i = 0; i <= AsoK.D_AB_END; i++) snap.D[i] = IsFloatField(i) ? AsoNum.ToFloatSat(bagD[i]) : bagD[i];
                snap.Title = ((string[])bag[AsoK.BAG_S])[AsoK.S_TITLE] ?? "";
                VRCUrl[] urls = (VRCUrl[])bag[AsoK.BAG_U];
                snap.Main = urls[AsoK.U_MAIN] ?? VRCUrl.Empty;
                snap.Alt = urls[AsoK.U_ALT] ?? VRCUrl.Empty;
            }
            for (int slot = FirstArray(which); slot <= LastArray(which); slot++) snap.Arr[slot - AsoK.BAG_SUB_URL] = Clone(bag[slot]);
            snap.Bytes = Bytes(snap);
            return snap;
        }

        // What the fields hold before anyone has written them.
        public static SimSnapshot Blank(int which)
        {
            object[] bag = new object[AsoK.BAG_COUNT];
            Allocate(bag);
            return Capture(bag, which, 0, 0, 0.0);
        }

        public static void Receive(object[] bag, SimSnapshot snap)
        {
            int[] rxI = (int[])bag[AsoK.BAG_RX_I];
            for (int i = 0; i < rxI.Length; i++)
            {
                if (ObjectOfInt(i) == snap.Which) rxI[i] = snap.I[i];
            }
            if (snap.Which == AsoK.SYNC_CORE)
            {
                Array.Copy(snap.D, (double[])bag[AsoK.BAG_RX_D], snap.D.Length);
                ((string[])bag[AsoK.BAG_RX_S])[AsoK.S_TITLE] = snap.Title;
                VRCUrl[] rxU = (VRCUrl[])bag[AsoK.BAG_RX_U];
                rxU[AsoK.U_MAIN] = snap.Main;
                rxU[AsoK.U_ALT] = snap.Alt;
            }
            object[] rxArr = (object[])bag[AsoK.BAG_RX_ARR];
            for (int slot = FirstArray(snap.Which); slot <= LastArray(snap.Which); slot++)
            {
                rxArr[slot - AsoK.BAG_SUB_URL] = Clone(snap.Arr[slot - AsoK.BAG_SUB_URL]);
            }
        }

        public static int Bytes(SimSnapshot snap)
        {
            int total = snap.Which == AsoK.SYNC_CORE ? 120 + 2 * (Length(snap.Main) + Length(snap.Alt) + snap.Title.Length) : 16;
            for (int i = 0; i < snap.Arr.Length; i++) total += ArrayBytes(snap.Arr[i]);
            return total;
        }

        public static int Length(VRCUrl url)
        {
            string text = url == null ? null : url.Get();
            return text == null ? 0 : text.Length;
        }

        private static int ArrayBytes(object array)
        {
            int total = 0;
            if (array is int[] ints) total = 4 * ints.Length;
            else if (array is byte[] bytes) total = bytes.Length;
            else if (array is string[] strings) foreach (string s in strings) total += 2 * (s == null ? 0 : s.Length);
            else if (array is VRCUrl[] urls) foreach (VRCUrl u in urls) total += 2 * Length(u);
            return total;
        }

        private static object Clone(object array)
        {
            return array == null ? null : ((Array)array).Clone();
        }
    }
}
