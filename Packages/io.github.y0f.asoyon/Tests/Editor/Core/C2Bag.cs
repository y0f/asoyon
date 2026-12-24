using System;
using System.Collections.Generic;
using System.Reflection;
using Asoyon.Core;
using NUnit.Framework;
using VRC.SDKBase;

namespace Asoyon.Tests
{
    // A bag laid out by Appendix C.2, built by hand so the C2 tests do not depend on AsoKernel.Init.
    public static class C2Bag
    {
        public const int Me = 5;
        public const double Server = 1000.0;
        public const double Local = 500.0;

        public static object[] New(int localId = Me)
        {
            object[] bag = new object[AsoK.BAG_COUNT];
            int[] bi = new int[512];
            double[] bd = new double[160];
            bag[AsoK.BAG_I] = bi;
            bag[AsoK.BAG_D] = bd;
            bag[AsoK.BAG_S] = new[] { "", "", "", "" };
            bag[AsoK.BAG_U] = new[] { VRCUrl.Empty, VRCUrl.Empty };
            bag[AsoK.BAG_SUB_URL] = new VRCUrl[0];
            bag[AsoK.BAG_SUB_LANG] = new string[0];
            bag[AsoK.BAG_SUB_BY] = new int[0];
            bag[AsoK.BAG_GRANTS] = new int[0];
            foreach (int first in new[] { AsoK.BAG_Q_ID, AsoK.BAG_H_ID })
            {
                bag[first] = new int[0];
                bag[first + 1] = new VRCUrl[0];
                bag[first + 2] = new VRCUrl[0];
                bag[first + 3] = new string[0];
                bag[first + 4] = new int[0];
                bag[first + 5] = new byte[0];
                bag[first + 6] = new VRCUrl[0];
                bag[first + 7] = new string[0];
            }
            bag[AsoK.BAG_RX_I] = new int[32];
            bag[AsoK.BAG_RX_D] = new double[8];
            bag[AsoK.BAG_RX_S] = new string[1];
            bag[AsoK.BAG_RX_U] = new VRCUrl[2];
            bag[AsoK.BAG_RX_ARR] = new object[20];

            int[] ci = new int[AsoK.CI_COUNT];
            ci[AsoK.CI_LOCK_TIER] = AsoK.TIER_MASTER;
            ci[AsoK.CI_MASTER_COUNTS] = 1;
            ci[AsoK.CI_INSTANCE_OWNER_COUNTS] = 1;
            ci[AsoK.CI_GRANT_TIER] = AsoK.TIER_MASTER;
            ci[AsoK.CI_ROLL_CALL_TIER] = AsoK.TIER_MASTER;
            ci[AsoK.CI_MAX_URL] = 512;
            ci[AsoK.CI_MAX_SUB_URL] = 256;
            ci[AsoK.CI_QUEUE_CAP] = 24;
            ci[AsoK.CI_HISTORY_CAP] = 8;
            ci[AsoK.CI_QUEUE_BYTES] = 6000;
            ci[AsoK.CI_HISTORY_BYTES] = 2000;
            ci[AsoK.CI_OUT_TICKS] = AsoK.DEF_OUT_TICKS;
            ci[AsoK.CI_MISS_LIMIT] = AsoK.DEF_MISS_LIMIT;
            ci[AsoK.CI_REQ_RETRIES] = AsoK.DEF_REQ_RETRIES;
            ci[AsoK.CI_DRIFT_SEEK_MAX] = AsoK.DEF_DRIFT_SEEK_MAX;
            bag[AsoK.BAG_CFG_I] = ci;

            double[] cd = new double[AsoK.CD_COUNT];
            foreach (FieldInfo field in typeof(AsoK).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (!field.Name.StartsWith("CD_", StringComparison.Ordinal) || field.Name == "CD_COUNT") continue;
                FieldInfo def = typeof(AsoK).GetField("DEF_" + field.Name.Substring(3));
                if (def != null) cd[(int)field.GetRawConstantValue()] = Convert.ToDouble(def.GetRawConstantValue());
            }
            cd[AsoK.CD_SPEED_MIN] = 0.25;
            cd[AsoK.CD_SPEED_MAX] = 2.0;
            bag[AsoK.BAG_CFG_D] = cd;

            bag[AsoK.BAG_CFG_NAMES] = new string[0];
            bag[AsoK.BAG_CFG_DOMAINS] = new string[0];
            bag[AsoK.BAG_CFG_TIERS] = Tiers(AsoK.TIER_MASTER, AsoK.TIER_MASTER, false);
            bag[AsoK.BAG_CFG_URL] = new[] { VRCUrl.Empty, VRCUrl.Empty };
            bag[AsoK.BAG_CFG_HOSTS] = new string[0];
            Playlists(bag);

            bag[AsoK.BAG_ROSTER_I] = new int[AsoK.ROSTER_CAP * AsoK.RS_STRIDE];
            bag[AsoK.BAG_ROSTER_D] = new double[AsoK.ROSTER_CAP * AsoK.RD_STRIDE];
            bag[AsoK.BAG_PEND_I] = new int[AsoK.PENDING_CAP * AsoK.P_STRIDE];
            bag[AsoK.BAG_PEND_D] = new double[AsoK.PENDING_CAP * AsoK.PD_STRIDE];
            bag[AsoK.BAG_PEND_O] = new object[AsoK.PENDING_CAP * AsoK.PO_STRIDE];
            bag[AsoK.BAG_STAGE_I] = new int[AsoK.STAGE_CAP * AsoK.ST_STRIDE];
            bag[AsoK.BAG_STAGE_D] = new double[AsoK.STAGE_CAP * AsoK.SD_STRIDE];
            bag[AsoK.BAG_STAGE_O] = new object[AsoK.STAGE_CAP * AsoK.SO_STRIDE];
            bag[AsoK.BAG_INBOX_I] = new int[AsoK.INBOX_CAP * 9];
            bag[AsoK.BAG_INBOX_D] = new double[AsoK.INBOX_CAP * AsoK.ARG_D];
            bag[AsoK.BAG_INBOX_O] = new object[AsoK.INBOX_CAP * AsoK.ARG_O];
            bag[AsoK.BAG_DEAD_I] = new int[8];
            bag[AsoK.BAG_DEAD_D] = new double[8];
            bag[AsoK.BAG_CMD_I] = new int[AsoK.CMD_CAP * 4];
            bag[AsoK.BAG_CMD_D] = new double[AsoK.CMD_CAP];
            bag[AsoK.BAG_CMD_O] = new object[AsoK.CMD_CAP];

            for (int slot = 64; slot < 128; slot++) bd[slot] = AsoK.NO_TIME;
            bi[AsoK.I_LOCAL_ID] = localId;
            bi[AsoK.I_RNG] = 12345;
            bi[AsoK.I_LIST_INDEX] = -1;
            bi[AsoK.I_TRACK_INDEX] = -1;
            bi[AsoK.I_HIST_CURSOR] = -1;
            bi[AsoK.I_ADDED_BY] = -1;
            bi[AsoK.I_FLAGS] = AsoK.F_BOOTED;
            bi[AsoK.I_OWNER_ID] = -1;
            bd[AsoK.D_SPEED] = 1.0;
            bd[AsoK.D_CONFIRM_WAIT] = AsoK.DEF_CONFIRM_TIMEOUT;
            Clock(bag, Server, Local);
            return bag;
        }

        // The permission tables with the lock tier resolved into the cells, as the scene processor bakes it.
        public static int[] Tiers(int lockTier, int grantTier, bool lockedAllowsEnqueue)
        {
            int[] tiers = new int[2 * AsoK.ACT_COUNT];
            for (int action = 0; action < AsoK.ACT_COUNT; action++)
            {
                bool privileged = action == AsoK.ACT_QUEUE_REMOVE || action == AsoK.ACT_QUEUE_MOVE || action == AsoK.ACT_QUEUE_CLEAR
                                  || action == AsoK.ACT_SUBTITLE || action == AsoK.ACT_TITLE || action == AsoK.ACT_LOCK
                                  || action == AsoK.ACT_RELOAD_ALL || action == AsoK.ACT_ROLL_CALL;
                tiers[action] = privileged ? lockTier : AsoK.TIER_EVERYONE;
                tiers[AsoK.ACT_COUNT + action] = lockTier;
            }
            tiers[AsoK.ACT_GRANT] = grantTier;
            tiers[AsoK.ACT_COUNT + AsoK.ACT_GRANT] = grantTier;
            tiers[AsoK.ACT_COUNT + AsoK.ACT_QUEUE_REMOVE_OWN] = AsoK.TIER_EVERYONE;
            if (lockedAllowsEnqueue) tiers[AsoK.ACT_COUNT + AsoK.ACT_ENQUEUE] = AsoK.TIER_EVERYONE;
            return tiers;
        }

        // The AsoContent arrays, in the order the kernel reads them. Each argument is one list of track URLs.
        public static void Playlists(object[] bag, params string[][] lists)
        {
            List<VRCUrl> main = new List<VRCUrl>();
            List<string> titles = new List<string>();
            int[] listStart = new int[lists.Length + 1];
            string[] names = new string[lists.Length];
            for (int l = 0; l < lists.Length; l++)
            {
                names[l] = "list" + l;
                listStart[l] = main.Count;
                foreach (string url in lists[l])
                {
                    main.Add(new VRCUrl(url));
                    titles.Add("track " + main.Count);
                }
            }
            listStart[lists.Length] = main.Count;
            int n = main.Count;
            VRCUrl[] alt = new VRCUrl[n];
            for (int i = 0; i < n; i++) alt[i] = VRCUrl.Empty;
            bag[AsoK.BAG_CONTENT] = new object[]
            {
                names, listStart, main.ToArray(), alt, titles.ToArray(), new byte[n], new int[n + 1], new VRCUrl[0], new int[0],
                new int[n + 1], new string[0], new string[0], new object[0], new VRCUrl[0],
            };
        }

        public static int[] I(object[] bag) { return (int[])bag[AsoK.BAG_I]; }
        public static double[] D(object[] bag) { return (double[])bag[AsoK.BAG_D]; }
        public static int[] Cfg(object[] bag) { return (int[])bag[AsoK.BAG_CFG_I]; }
        public static double[] CfgD(object[] bag) { return (double[])bag[AsoK.BAG_CFG_D]; }
        public static bool Flag(object[] bag, int flag) { return (I(bag)[AsoK.I_FLAGS] & flag) != 0; }
        public static string MainUrl(object[] bag) { return ((VRCUrl[])bag[AsoK.BAG_U])[AsoK.U_MAIN].Get(); }
        public static int[] QueueIds(object[] bag) { return (int[])bag[AsoK.BAG_Q_ID]; }
        public static int[] HistoryIds(object[] bag) { return (int[])bag[AsoK.BAG_H_ID]; }

        public static void Clock(object[] bag, double server, double local)
        {
            D(bag)[AsoK.D_NOW_SERVER] = server;
            D(bag)[AsoK.D_NOW_LOCAL] = local;
        }

        public static void Pass(object[] bag, double seconds)
        {
            D(bag)[AsoK.D_NOW_SERVER] += seconds;
            D(bag)[AsoK.D_NOW_LOCAL] += seconds;
        }

        public static void Roster(object[] bag, params int[] ids)
        {
            int[] rs = (int[])bag[AsoK.BAG_ROSTER_I];
            double[] rd = (double[])bag[AsoK.BAG_ROSTER_D];
            Array.Clear(rs, 0, rs.Length);
            for (int row = 0; row < ids.Length; row++)
            {
                rs[row * AsoK.RS_STRIDE + AsoK.RS_ID] = ids[row];
                rd[row * AsoK.RD_STRIDE + AsoK.RD_FIRST_SEEN] = 0.0;
                rd[row * AsoK.RD_STRIDE + AsoK.RD_SUSPENDED_SINCE] = AsoK.NO_TIME;
                rd[row * AsoK.RD_STRIDE + AsoK.RD_THROTTLE_START] = AsoK.NO_TIME;
                rd[row * AsoK.RD_STRIDE + AsoK.RD_ENDED_AT] = AsoK.NO_TIME;
            }
            I(bag)[AsoK.I_ROSTER_COUNT] = ids.Length;
        }

        public static int Row(object[] bag, int playerId)
        {
            int[] rs = (int[])bag[AsoK.BAG_ROSTER_I];
            for (int row = 0; row < I(bag)[AsoK.I_ROSTER_COUNT]; row++)
            {
                if (rs[row * AsoK.RS_STRIDE + AsoK.RS_ID] == playerId) return row;
            }
            Assert.Fail("player " + playerId + " is not in the roster");
            return -1;
        }

        public static int Rs(object[] bag, int playerId, int field)
        {
            return ((int[])bag[AsoK.BAG_ROSTER_I])[Row(bag, playerId) * AsoK.RS_STRIDE + field];
        }

        public static void SetRs(object[] bag, int playerId, int field, int value)
        {
            ((int[])bag[AsoK.BAG_ROSTER_I])[Row(bag, playerId) * AsoK.RS_STRIDE + field] = value;
        }

        public static void Tally(object[] bag, int playerId, int state, int value, int discSeq = 0)
        {
            SetRs(bag, playerId, AsoK.RS_TALLY_STATE, state);
            SetRs(bag, playerId, AsoK.RS_TALLY_VALUE, value);
            SetRs(bag, playerId, AsoK.RS_TALLY_DISC, discSeq);
        }

        // An acting, confirmed authority whose tallies are long past TALLY_REBUILD.
        public static void Authority(object[] bag)
        {
            int[] bi = I(bag);
            bi[AsoK.I_ROLE] = AsoK.R_AUTHORITY;
            bi[AsoK.I_OWNER_ID] = bi[AsoK.I_LOCAL_ID];
            bi[AsoK.I_CONFIRMED] = 1;
            bi[AsoK.I_AUTH_ID] = bi[AsoK.I_LOCAL_ID];
            bi[AsoK.I_AUTH_SEQ] = 4242;
            bi[AsoK.I_KNOWN_AUTH_ID] = bi[AsoK.I_AUTH_ID];
            bi[AsoK.I_KNOWN_AUTH_SEQ] = bi[AsoK.I_AUTH_SEQ];
            bi[AsoK.I_QAUTH_ID] = bi[AsoK.I_AUTH_ID];
            bi[AsoK.I_HAUTH_ID] = bi[AsoK.I_AUTH_ID];
            D(bag)[AsoK.D_BECAME_AT] = D(bag)[AsoK.D_NOW_LOCAL] - 100.0;
        }

        // Media that has been playing for `elapsed` seconds from position 0.
        public static void Playing(object[] bag, int mediaId, double duration, double elapsed)
        {
            int[] bi = I(bag);
            double[] bd = D(bag);
            bi[AsoK.I_MEDIA_ID] = mediaId;
            bi[AsoK.I_PHASE] = AsoK.PHASE_PLAYING;
            bi[AsoK.I_DISC_SEQ] = 9001;
            bi[AsoK.I_FLAGS] &= ~(AsoK.F_PAUSED | AsoK.F_START_PENDING | AsoK.F_LIVE_HINT);
            ((VRCUrl[])bag[AsoK.BAG_U])[AsoK.U_MAIN] = new VRCUrl("https://example.com/current.mp4");
            bd[AsoK.D_ANCHOR_SERVER] = bd[AsoK.D_NOW_SERVER] - elapsed;
            bd[AsoK.D_START_DELAY] = 0.0;
            bd[AsoK.D_ANCHOR_MEDIA] = 0.0;
            bd[AsoK.D_DURATION] = duration;
            bi[AsoK.I_DURATION_SRC] = duration > 0.0 ? AsoK.SRC_OWN : AsoK.SRC_NONE;
        }

        public static int[] Ints(params int[] values)
        {
            int[] args = new int[AsoK.ARG_I];
            Array.Copy(values, args, values.Length);
            return args;
        }

        public static double[] Doubles(params double[] values)
        {
            double[] args = new double[AsoK.ARG_D];
            Array.Copy(values, args, values.Length);
            return args;
        }

        public static object[] Objects(params object[] values)
        {
            object[] args = new object[AsoK.ARG_O];
            Array.Copy(values, args, values.Length);
            return args;
        }

        public static VRCUrl Url(string text) { return new VRCUrl(text); }

        public static int UserEntryId(int playerId, int seq) { return ((playerId & 0x3FFF) << 16) | seq; }

        // Commands of one code, each as (i0, i1, i2).
        public static List<int[]> Commands(object[] bag, int code)
        {
            List<int[]> found = new List<int[]>();
            int[] cmd = (int[])bag[AsoK.BAG_CMD_I];
            for (int i = 0; i < I(bag)[AsoK.I_CMD_COUNT]; i++)
            {
                if (cmd[i * 4] == code) found.Add(new[] { cmd[i * 4 + 1], cmd[i * 4 + 2], cmd[i * 4 + 3] });
            }
            return found;
        }

        public static int[] Single(object[] bag, int code)
        {
            List<int[]> found = Commands(bag, code);
            Assert.AreEqual(1, found.Count, "commands with code " + code);
            return found[0];
        }

        public static void ClearCommands(object[] bag) { I(bag)[AsoK.I_CMD_COUNT] = 0; }

        // The acknowledgements sent to one player, as result codes.
        public static List<int> Acks(object[] bag, int playerId)
        {
            List<int> results = new List<int>();
            foreach (int[] ack in Commands(bag, AsoK.CMD_SEND_ACK))
            {
                if (ack[0] == playerId) results.Add(ack[2]);
            }
            return results;
        }

        // The first thing a dependency does differently from what the C2 tests are built on, or null.
        public static string Mismatch()
        {
            object[] bag = New();
            Roster(bag, 3, Me);
            Playing(bag, 7, 0.0, 10.0);
            D(bag)[AsoK.D_ANCHOR_MEDIA] = 2.0;
            int id = 0;
            (string, Func<bool>)[] probes =
            {
                ("AsoTime.Delta(5, 2) is 3", () => AsoTime.Delta(5.0, 2.0) == 3.0),
                ("AsoSync.Elapsed is 10 for media that started 10 s ago", () => AsoSync.Elapsed(bag) == 10.0),
                ("AsoSync.SharedTarget and RawPosition are anchorMedia + elapsed", () => AsoSync.SharedTarget(bag) == 12.0 && AsoSync.RawPosition(bag) == 12.0),
                ("AsoSync.Fold leaves a position alone without a loop or a duration", () => AsoSync.Fold(bag, 3.0) == 3.0),
                ("AsoRole.NewStamp returns a new non-zero stamp on every call", () =>
                {
                    int stamp = AsoRole.NewStamp(bag, AsoK.STAMP_MEDIA);
                    return stamp != 0 && stamp != AsoRole.NewStamp(bag, AsoK.STAMP_MEDIA);
                }),
                ("AsoRole.RosterIndex finds the dense row of a hand-built roster", () => AsoRole.RosterIndex(bag, Me) == 1),
                ("AsoKernel.Emit appends (code, i0, i1, i2) at I_CMD_COUNT of BAG_CMD_I", () =>
                {
                    AsoKernel.Emit(bag, AsoK.CMD_SEND_ACK, 1, 2, 3, 0.0, null);
                    return Commands(bag, AsoK.CMD_SEND_ACK).Count == 1;
                }),
                ("AsoKernel.ArmTimer emits CMD_TIMER", () =>
                {
                    AsoKernel.ArmTimer(bag, AsoK.T_FLUSH, 1.0);
                    return Commands(bag, AsoK.CMD_TIMER).Count == 1;
                }),
                ("AsoInbox.Post stores an event and Count counts it", () => AsoInbox.Post(bag, AsoK.EV_ACK, Ints(), Doubles(), Objects(), false) && AsoInbox.Count(bag) == 1),
                ("AsoQueue.NewEntryId and PlaylistEntryId are not 0", () =>
                {
                    id = AsoQueue.NewEntryId(bag);
                    return id != 0 && AsoQueue.PlaylistEntryId(0, 1) != 0;
                }),
                ("AsoQueue.Enqueue accepts an entry in a hand-built bag", () => AsoQueue.Enqueue(bag, id, Url("https://example.com/a.mp4"), VRCUrl.Empty, "a", Me, 0, VRCUrl.Empty, "") == AsoK.RES_OK),
                ("AsoQueue.IndexOf, Contains and FirstWaiting find that entry", () => AsoQueue.IndexOf(bag, id) == 0 && AsoQueue.Contains(bag, id) && AsoQueue.FirstWaiting(bag) == 0),
                ("AsoUrl.Scheme is the lower-case scheme and rtsp is a live scheme", () => AsoUrl.Scheme("https://example.com/a.mp4") == "https" && AsoUrl.IsLiveScheme("rtsp://example.com/live")),
                ("AsoUrl.StartSeconds reads ?t=90", () => AsoUrl.StartSeconds("https://example.com/a.mp4?t=90") == 90.0),
                ("AsoUrl.Hash tells two texts apart", () => AsoUrl.Hash("a") != AsoUrl.Hash("b")),
                ("AsoHost.Filter passes any valid host in mode 0", () => AsoHost.Filter("https://example.com/a.mp4", 0, new string[0]) == AsoK.RES_OK),
                ("AsoRetry.PlanSeconds(30, 5.25) is at least 180", () => AsoRetry.PlanSeconds(30.0, 5.25) >= 180.0),
                ("AsoShuffle.Next without shuffle is the next index", () => AsoShuffle.Next(3, 0, false, 0, false) == 1),
                ("AsoText.CleanTitle leaves plain text alone", () => AsoText.CleanTitle("abc") == "abc"),
            };
            foreach ((string name, Func<bool> probe) in probes)
            {
                try
                {
                    if (!probe()) return name;
                }
                catch (Exception thrown)
                {
                    return name + " (" + thrown.GetType().Name + ": " + thrown.Message + ")";
                }
            }
            return null;
        }
    }
}
