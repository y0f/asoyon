using System;
using System.Collections.Generic;
using System.Reflection;
using Asoyon.Core;
using NUnit.Framework;

namespace Asoyon.Tests
{
    public class AsoKTests
    {
        private static Dictionary<string, int> Ints(string prefix)
        {
            Dictionary<string, int> found = new Dictionary<string, int>();
            foreach (FieldInfo field in typeof(AsoK).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (!field.IsLiteral || field.FieldType != typeof(int)) continue;
                if (!field.Name.StartsWith(prefix, StringComparison.Ordinal)) continue;
                found.Add(field.Name, (int)field.GetRawConstantValue());
            }
            return found;
        }

        private static void AssertDistinct(Dictionary<string, int> values, int limit)
        {
            Dictionary<int, string> seen = new Dictionary<int, string>();
            foreach (KeyValuePair<string, int> pair in values)
            {
                Assert.GreaterOrEqual(pair.Value, 0, pair.Key);
                Assert.Less(pair.Value, limit, pair.Key);
                Assert.IsFalse(seen.ContainsKey(pair.Value), pair.Key + " shares " + pair.Value);
                seen.Add(pair.Value, pair.Key);
            }
        }

        private static void AssertDense(string prefix, string countName)
        {
            Dictionary<string, int> values = Ints(prefix);
            int count = values[countName];
            values.Remove(countName);
            Assert.AreEqual(count, values.Count, prefix);
            AssertDistinct(values, count);
        }

        [Test]
        public void EveryMemberIsAConstant()
        {
            foreach (FieldInfo field in typeof(AsoK).GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance))
            {
                Assert.IsTrue(field.IsLiteral, field.Name);
            }
        }

        [Test]
        public void BagIndicesAreDense()
        {
            AssertDense("BAG_", "BAG_COUNT");
        }

        [Test]
        public void ConfigIndicesAreDense()
        {
            AssertDense("CI_", "CI_COUNT");
            AssertDense("CD_", "CD_COUNT");
        }

        [Test]
        public void BagSlotsDoNotCollide()
        {
            Dictionary<string, int> ints = Ints("I_");
            Assert.Greater(ints.Count, 100);
            AssertDistinct(ints, 512);
            Dictionary<string, int> doubles = Ints("D_");
            Assert.Greater(doubles.Count, 50);
            AssertDistinct(doubles, 160);
        }

        [Test]
        public void ArraySlotsLeaveRoomForTheirRun()
        {
            Assert.LessOrEqual(AsoK.I_STAMP_COUNTER + AsoK.STAMP_KINDS, AsoK.I_REQ_COUNTER);
            Assert.LessOrEqual(AsoK.I_TIMER_ARMED + AsoK.T_COUNT, AsoK.I_CMD_COUNT);
            Assert.LessOrEqual(AsoK.D_TIMER_DUE + AsoK.T_COUNT, 144);
            Assert.AreEqual(AsoK.PENDING_CAP, AsoK.DEDUPE_RING);
            Assert.AreEqual(AsoK.RS_REQ_ID + AsoK.DEDUPE_RING, AsoK.RS_REQ_RESULT);
            Assert.AreEqual(AsoK.RS_REQ_RESULT + AsoK.DEDUPE_RING, AsoK.RS_THROTTLE_COUNT);
            Assert.AreEqual(AsoK.P_ARG + AsoK.ARG_I, AsoK.P_STRIDE);
            Assert.AreEqual(AsoK.PD_ARG + AsoK.ARG_D, AsoK.PD_STRIDE);
            Assert.AreEqual(AsoK.ARG_O, AsoK.PO_STRIDE);
        }

        [Test]
        public void FlagMasksMatchTheirShifts()
        {
            Assert.AreEqual(3 << AsoK.F_REPEAT_SHIFT, AsoK.F_REPEAT_MASK);
            Assert.AreEqual(7 << AsoK.F_STEREO_SHIFT, AsoK.F_STEREO_MASK);
            Assert.AreEqual(1 << 11, AsoK.F_STEREO_FULL);
            Assert.AreEqual(3 << AsoK.F_PROJECTION_SHIFT, AsoK.F_PROJECTION_MASK);
            Assert.AreEqual(3 << AsoK.F_BACKEND_HINT_SHIFT, AsoK.F_BACKEND_HINT_MASK);
            Assert.AreEqual(3 << AsoK.EF_BACKEND_SHIFT, AsoK.EF_BACKEND_MASK);
            Assert.AreEqual(AsoK.EF_LIVE | AsoK.EF_BACKEND_MASK, AsoK.EF_REQUEST_MASK);

            int bits = AsoK.F_LOCKED | AsoK.F_PAUSED | AsoK.F_REPEAT_MASK | AsoK.F_SHUFFLE | AsoK.F_LIVE_HINT | AsoK.F_BOOTED
                       | AsoK.F_START_PENDING | AsoK.F_STEREO_MASK | AsoK.F_STEREO_FULL | AsoK.F_PROJECTION_MASK | AsoK.F_BACKEND_HINT_MASK;
            Assert.AreEqual(0xFFFF, bits);
            Assert.AreEqual(AsoK.SYNC_CORE | AsoK.SYNC_QUEUE | AsoK.SYNC_HISTORY, AsoK.SYNC_ALL);
        }

        [Test]
        public void CodeFamiliesAreDistinct()
        {
            foreach (string prefix in new[] { "PHASE_", "L_", "RES_", "FAIL_", "ACT_", "REQ_", "STAMP_", "EV_", "CMD_", "RAISE_", "T_", "TIER_", "REP_", "SLOT_", "USER_" })
            {
                Dictionary<string, int> values = Ints(prefix);
                Assert.IsNotEmpty(values, prefix);
                AssertDistinct(values, 256);
            }
            Assert.AreEqual(24, Ints("ACT_").Count - 1);
            Assert.AreEqual(AsoK.T_COUNT, Ints("T_").Count - 1);
        }

        [Test]
        public void DefaultsMatchTheSpec()
        {
            Assert.AreEqual(0.5, AsoK.DEF_TICK_ACTIVE);
            Assert.AreEqual(200.0, AsoK.DEF_FAIL_SKIP_CAP);
            Assert.AreEqual(21600.0, AsoK.DEF_REANCHOR_AFTER);
            Assert.AreEqual(0.25, AsoK.DEF_TOL_UNITY);
            Assert.AreEqual(0.4, AsoK.DEF_TOL_AVPRO);
            Assert.AreEqual(2, AsoK.DEF_OUT_TICKS);
            Assert.AreEqual(-1.0, AsoK.NO_TIME);
            Assert.AreEqual(-1.0e9, AsoK.UNKNOWN_POS);
            Assert.AreEqual(0, AsoK.CD_TICK_ACTIVE);
            Assert.AreEqual(AsoK.CD_COUNT - 3, AsoK.CD_SPEED_MIN);
            Assert.AreEqual(AsoK.CD_COUNT - 1, AsoK.CD_NEAR_RADIUS);
        }
    }
}
