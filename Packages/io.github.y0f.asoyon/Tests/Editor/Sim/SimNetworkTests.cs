using System;
using System.Collections.Generic;
using Asoyon.Core;
using NUnit.Framework;
using VRC.SDKBase;

namespace Asoyon.Tests.Sim
{
    public class SimEventTests
    {
        private static void Pending(SimClient c, int slot, int reqId, int kind, int[] a, double d0, double d1, object o0)
        {
            int[] pendI = (int[])c.Bag[AsoK.BAG_PEND_I];
            pendI[slot * AsoK.P_STRIDE + AsoK.P_REQ_ID] = reqId;
            pendI[slot * AsoK.P_STRIDE + AsoK.P_KIND] = kind;
            Array.Copy(a, 0, pendI, slot * AsoK.P_STRIDE + AsoK.P_ARG + 2, 4);
            double[] pendD = (double[])c.Bag[AsoK.BAG_PEND_D];
            pendD[slot * AsoK.PD_STRIDE + AsoK.PD_ARG] = d0;
            pendD[slot * AsoK.PD_STRIDE + AsoK.PD_ARG + 1] = d1;
            ((object[])c.Bag[AsoK.BAG_PEND_O])[slot * AsoK.PO_STRIDE] = o0;
        }

        [Test]
        public void Ack_ReachesOnlyItsTargetAfterTheDelay()
        {
            SimWorld world = Probes.World();
            SimClient a = world.Join(), b = world.Join(), c = world.Join();
            Probes.Do(a, k => k.Emit(AsoK.CMD_SEND_ACK, b.Id, 5, AsoK.RES_LOCKED));
            world.Run(0.09);
            Assert.AreEqual(0, b.Probe.Count(AsoK.EV_ACK));
            world.Run(0.02);
            ProbeEvent ack = Probes.Last(b, AsoK.EV_ACK);
            Assert.AreEqual(new[] { a.Id, 5, AsoK.RES_LOCKED }, new[] { ack.I[0], ack.I[1], ack.I[2] });
            Assert.AreEqual(0, c.Probe.Count(AsoK.EV_ACK) + a.Probe.Count(AsoK.EV_ACK));
            Assert.AreEqual(new[] { b.Id, 5, AsoK.RES_LOCKED }, a.Trace.Acks[0]);
        }

        [Test]
        public void Beat_GoesToOthersWithTheStampsOrZeros()
        {
            SimWorld world = Probes.World();
            SimClient a = world.Join(), b = world.Join(), c = world.Join();
            Probes.SetI(a, AsoK.I_AUTH_SEQ, 11);
            Probes.SetI(a, AsoK.I_REV, 12);
            Probes.SetI(a, AsoK.I_QREV, 13);
            Probes.SetI(a, AsoK.I_HREV, 14);
            Probes.Do(a, k => k.Emit(AsoK.CMD_SEND_BEAT, 1));
            world.Run(0.2);
            foreach (SimClient r in new[] { b, c })
            {
                ProbeEvent beat = Probes.Last(r, AsoK.EV_NET_BEAT);
                Assert.AreEqual(new[] { a.Id, 11, 12, 13, 14 }, new[] { beat.I[0], beat.I[1], beat.I[2], beat.I[3], beat.I[4] });
            }
            Assert.AreEqual(0, a.Probe.Count(AsoK.EV_NET_BEAT));
            Probes.Do(a, k => k.Emit(AsoK.CMD_SEND_BEAT, 0));
            world.Run(0.2);
            ProbeEvent hollow = Probes.Last(b, AsoK.EV_NET_BEAT);
            Assert.AreEqual(new[] { a.Id, 0, 0, 0, 0 }, new[] { hollow.I[0], hollow.I[1], hollow.I[2], hollow.I[3], hollow.I[4] });
            Assert.AreEqual(1, a.Trace.FullBeats);
            Assert.AreEqual(1, a.Trace.HollowBeats);
        }

        [Test]
        public void Report_GoesToTheOwnerWithWhatTheBagHolds()
        {
            SimWorld world = Probes.World();
            SimClient a = world.Join(), b = world.Join(), c = world.Join();
            Probes.SetI(b, AsoK.I_REPORT_MEDIA_ID, 21);
            Probes.SetI(b, AsoK.I_REPORT_DISC, 22);
            Probes.SetI(b, AsoK.I_REPORT_STATE, AsoK.REP_READY);
            Probes.SetI(b, AsoK.I_REPORT_VALUE, 120000);
            Probes.Do(b, k => k.Emit(AsoK.CMD_SEND_REPORT));
            world.Run(0.2);
            ProbeEvent report = Probes.Last(a, AsoK.EV_NET_REPORT);
            Assert.AreEqual(new[] { b.Id, 21, 22, AsoK.REP_READY, 120000 }, new[] { report.I[0], report.I[1], report.I[2], report.I[3], report.I[4] });
            Assert.AreEqual(0, c.Probe.Count(AsoK.EV_NET_REPORT));
            Assert.AreEqual(AsoK.REP_READY, b.Trace.Reports[0].State);
        }

        [Test]
        public void Request_IsBuiltFromThePendingRecordWithTheCallerFacts()
        {
            SimWorld world = Probes.World();
            SimClient a = world.Join(AsoK.RF_ALLOWLISTED), b = world.Join();
            world.Net.Transfer(b.Id);
            world.Run(0.5);
            VRCUrl url = new VRCUrl(SimScript.FILE_A);
            Pending(a, 2, 7, AsoK.REQ_PLAY_URL, new[] { 11, 12, 13, 14 }, 0.1, 2.5, url);
            Probes.Do(a, k => k.Emit(AsoK.CMD_SEND_REQUEST, 2, 0));
            world.Run(0.2);
            ProbeEvent req = Probes.Last(b, AsoK.EV_REQUEST);
            Assert.AreEqual(new[] { a.Id, AsoK.RF_MASTER | AsoK.RF_ALLOWLISTED, AsoK.REQ_PLAY_URL, 7, 11, 12, 13, 14 }, req.I);
            Assert.AreEqual((double)0.1f, req.D[0]);
            Assert.AreEqual(2.5, req.D[1]);
            Assert.AreSame(url, req.O[0]);
            Assert.AreEqual(1, a.Trace.RequestsSent);
            Assert.AreEqual(1, b.Trace.RequestsReceived);
        }

        [Test]
        public void EventToOwner_FromTheOwnerRunsInsideTheSend()
        {
            SimWorld world = Probes.World();
            SimClient a = world.Join();
            world.Join();
            int before = a.Probe.Taken.Count;
            Probes.Do(a, k => k.Emit(AsoK.CMD_SEND_SYNC_PLEASE, 5));
            Assert.AreEqual(AsoK.EV_NET_SYNC_PLEASE, a.Probe.Taken[before + 1].Ev);
            Assert.AreEqual(new[] { a.Id, 5 }, new[] { a.Probe.Taken[before + 1].I[0], a.Probe.Taken[before + 1].I[1] });
        }

        [TestCase(true, 1)]
        [TestCase(false, 2)]
        public void EventToOwner_IsRoutedAtSendOrAtDelivery(bool atSend, int expectedReceiver)
        {
            SimProfile profile = Probes.Fixed();
            profile.OwnerRoutedAtSend = atSend;
            SimWorld world = Probes.World(profile);
            SimClient a = world.Join(), b = world.Join(), c = world.Join();
            Probes.Do(c, k => k.Emit(AsoK.CMD_SEND_SYNC_PLEASE, 1));
            world.Net.Transfer(b.Id);
            world.Run(0.5);
            Assert.AreEqual(expectedReceiver == 1 ? 1 : 0, a.Probe.Count(AsoK.EV_NET_SYNC_PLEASE));
            Assert.AreEqual(expectedReceiver == 2 ? 1 : 0, b.Probe.Count(AsoK.EV_NET_SYNC_PLEASE));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void EventToOwner_IsLostWhenNobodyOwnsTheObject(bool atSend)
        {
            SimProfile profile = Probes.Fixed();
            profile.OwnerRoutedAtSend = atSend;
            profile.NoOwnerMin = profile.NoOwnerMax = 1.0;
            SimWorld world = Probes.World(profile);
            SimClient a = world.Join(), b = world.Join();
            world.Leave(a);
            Probes.Do(b, k => k.Emit(AsoK.CMD_SEND_SYNC_PLEASE, 1));
            world.Run(3.0);
            Assert.AreEqual(0, b.Probe.Count(AsoK.EV_NET_SYNC_PLEASE));
            Assert.AreEqual(1, world.Net.EventsLost);
        }

        private static List<int[]> Burst(SimProfile profile, int seed)
        {
            SimWorld world = Probes.World(profile, seed);
            SimClient a = world.Join(), b = world.Join();
            world.Run(1.0);
            Probes.Do(b, k =>
            {
                for (int i = 0; i < 16; i++)
                {
                    k.Emit(AsoK.CMD_SEND_ACK, a.Id, 2 * i, 0);
                    k.Emit(AsoK.CMD_SEND_SYNC_PLEASE, 2 * i + 1);
                }
            });
            world.Run(3.0);
            List<int[]> order = new List<int[]>();
            foreach (ProbeEvent e in a.Probe.Taken)
            {
                if (e.Ev == AsoK.EV_ACK || e.Ev == AsoK.EV_NET_SYNC_PLEASE) order.Add(new[] { e.Ev, e.I[1] });
            }
            Assert.AreEqual(32, order.Count);
            return order;
        }

        [Test]
        public void Ordered_KeepsTheSendOrderOfOneSender()
        {
            for (int seed = 1; seed <= 25; seed++)
            {
                List<int[]> order = Burst(SimProfile.Ordered(), seed);
                for (int i = 0; i < order.Count; i++) Assert.AreEqual(i, order[i][1], "seed " + seed);
            }
        }

        [Test]
        public void Reordered_MixesNamesPastTheRateLimitButNeverOneName()
        {
            int inversions = 0;
            for (int seed = 1; seed <= 25; seed++)
            {
                List<int[]> order = Burst(SimProfile.Reordered(), seed);
                int lastAck = -1, lastPlease = -1, last = -1;
                foreach (int[] e in order)
                {
                    if (e[0] == AsoK.EV_ACK)
                    {
                        Assert.Greater(e[1], lastAck, "seed " + seed);
                        lastAck = e[1];
                    }
                    else
                    {
                        Assert.Greater(e[1], lastPlease, "seed " + seed);
                        lastPlease = e[1];
                    }
                    if (e[1] < last) inversions++;
                    last = Math.Max(last, e[1]);
                }
            }
            Assert.Greater(inversions, 0);
        }

        [Test]
        public void Reordered_KeepsOrderUnderTheRateLimit()
        {
            for (int seed = 1; seed <= 10; seed++)
            {
                SimWorld world = Probes.World(SimProfile.Reordered(), seed);
                SimClient a = world.Join(), b = world.Join();
                Probes.Do(b, k =>
                {
                    for (int i = 0; i < 4; i++) k.Emit(i % 2 == 0 ? AsoK.CMD_SEND_ACK : AsoK.CMD_SEND_SYNC_PLEASE, i % 2 == 0 ? a.Id : i, i, 0);
                });
                world.Run(2.0);
                List<ProbeEvent> got = a.Probe.Taken.FindAll(e => e.Ev == AsoK.EV_ACK || e.Ev == AsoK.EV_NET_SYNC_PLEASE);
                Assert.AreEqual(4, got.Count);
                for (int i = 1; i < got.Count; i++) Assert.Greater(got[i].NowLocal, got[i - 1].NowLocal);
                Assert.AreEqual(AsoK.EV_ACK, got[0].Ev);
                Assert.AreEqual(AsoK.EV_NET_SYNC_PLEASE, got[3].Ev);
            }
        }

        [Test]
        public void Lossy_LosesSomeEventsAndAccountsForAll()
        {
            SimProfile profile = SimProfile.LossyEvents();
            profile.EventLoss = 0.5;
            SimWorld world = Probes.World(profile, 4);
            SimClient a = world.Join(), b = world.Join();
            for (int round = 0; round < 10; round++)
            {
                Probes.Do(b, k => { for (int i = 0; i < 20; i++) k.Emit(AsoK.CMD_SEND_ACK, a.Id, i, 0); });
                world.Run(1.0);
            }
            int got = a.Probe.Count(AsoK.EV_ACK);
            Assert.Greater(got, 50);
            Assert.Less(got, 150);
            Assert.AreEqual(200, got + world.Net.EventsLost);
            Assert.AreEqual(got, world.Net.EventsDelivered);
        }

        [Test]
        public void LargeEvent_TakesLonger()
        {
            double latest = 0.0;
            for (int seed = 1; seed <= 10; seed++)
            {
                SimWorld world = Probes.World(Probes.Fixed(), seed);
                SimClient a = world.Join(), b = world.Join();
                Pending(b, 0, 1, AsoK.REQ_PLAY_URL, new int[4], 0.0, 0.0, new VRCUrl("https://media.example/" + new string('x', 1500)));
                Pending(b, 1, 2, AsoK.REQ_STOP, new int[4], 0.0, 0.0, null);
                Probes.Do(b, k => k.Emit(AsoK.CMD_SEND_REQUEST, 1, 0));
                double sent = world.Now;
                world.Run(1.0);
                Assert.AreEqual(sent + 0.1, world.Now - (a.NowLocal - Probes.Last(a, AsoK.EV_REQUEST).NowLocal), 1e-6);
                Probes.Do(b, k => k.Emit(AsoK.CMD_SEND_REQUEST, 0, 0));
                sent = world.Now;
                world.Run(1.0);
                double took = world.Now - (a.NowLocal - Probes.Last(a, AsoK.EV_REQUEST).NowLocal) - sent;
                Assert.GreaterOrEqual(took, 0.1 - 1e-6);
                Assert.LessOrEqual(took, 0.4 + 1e-6);
                latest = Math.Max(latest, took);
            }
            Assert.Greater(latest, 0.2);
        }

        [TestCase(false, 0)]
        [TestCase(true, 1)]
        public void Suspended_DropsEventsOrGetsThemOnWake(bool onWake, int expected)
        {
            SimProfile profile = Probes.Fixed();
            profile.SuspendDeliversOnWake = onWake;
            SimWorld world = Probes.World(profile);
            SimClient a = world.Join(), b = world.Join();
            world.Run(1.0);
            world.Suspend(b);
            int steps = b.Trace.Steps;
            Probes.Do(a, k => k.Emit(AsoK.CMD_SEND_ACK, b.Id, 1, 0));
            world.Run(10.0);
            Assert.AreEqual(steps, b.Trace.Steps);
            world.Wake(b);
            world.Run(1.0);
            Assert.AreEqual(expected, b.Probe.Count(AsoK.EV_ACK));
            Assert.AreEqual(1 - expected, b.Trace.DroppedAsleep);
        }

        [Test]
        public void Suspended_IsMarkedInTheRosterOfOthersOnly()
        {
            SimWorld world = Probes.World();
            SimClient a = world.Join(), b = world.Join(), c = world.Join();
            world.Run(1.0);
            world.Suspend(b);
            c.MarksSuspended = false;
            world.Suspend(c);
            world.Run(1.0);
            ProbeEvent roster = Probes.Last(a, AsoK.EV_ROSTER);
            Assert.AreEqual(new[] { 1, 2, 3 }, (int[])roster.O[0]);
            Assert.AreEqual(new[] { AsoK.RF_MASTER, AsoK.RF_SUSPENDED, 0 }, (int[])roster.O[1]);
            world.Wake(b);
            world.Run(1.0);
            Assert.AreEqual(0, ((int[])Probes.Last(b, AsoK.EV_ROSTER).O[1])[1]);
            Assert.AreEqual(0, ((int[])Probes.Last(a, AsoK.EV_ROSTER).O[1])[1]);
        }

        [Test]
        public void Roster_IsPostedOnEveryMembershipChangeAndPeriodically()
        {
            SimWorld world = Probes.World();
            SimClient a = world.Join();
            world.Run(1.0);
            int before = a.Probe.Count(AsoK.EV_ROSTER);
            SimClient b = world.Join();
            world.Run(0.5);
            Assert.AreEqual(before + 1, a.Probe.Count(AsoK.EV_ROSTER));
            Assert.AreEqual(2, Probes.Last(a, AsoK.EV_ROSTER).I[0]);
            world.Leave(b);
            world.Run(0.5);
            Assert.AreEqual(1, Probes.Last(a, AsoK.EV_ROSTER).I[0]);
            before = a.Probe.Count(AsoK.EV_ROSTER);
            world.Run(3.0 * AsoK.DEF_BEAT_INTERVAL);
            Assert.AreEqual(before + 3, a.Probe.Count(AsoK.EV_ROSTER));
            Assert.AreEqual(0, world.CallerFlags(b.Id));
        }

        [Test]
        public void Resend_IsDeferredWhileTheEarlierCopyIsStillQueued()
        {
            SimWorld world = Probes.World();
            SimClient a = world.Join(), b = world.Join();
            Pending(b, 3, 9, AsoK.REQ_SEEK, new int[4], 1.0, 0.0, null);
            b.Clogged = true;
            Probes.Do(b, k =>
            {
                k.Emit(AsoK.CMD_SEND_REQUEST, 3, 1);
                k.Emit(AsoK.CMD_SEND_REQUEST, 3, 1);
            });
            ProbeEvent deferred = Probes.Last(b, AsoK.EV_SEND_DEFERRED);
            Assert.AreEqual(3, deferred.I[0]);
            Assert.AreEqual(1, b.Trace.RequestsSent);
            Assert.AreEqual(1, b.Trace.RequestsDeferred);
            Probes.Do(b, k => k.Emit(AsoK.CMD_SEND_REQUEST, 3, 0));
            Assert.AreEqual(2, b.Trace.RequestsSent);
            world.Run(0.5);
            Assert.AreEqual(0, a.Probe.Count(AsoK.EV_REQUEST), "a clogged sender holds its events back");
            world.Run(1.0);
            Assert.AreEqual(2, a.Probe.Count(AsoK.EV_REQUEST));
            Probes.Do(b, k => k.Emit(AsoK.CMD_SEND_REQUEST, 3, 1));
            Assert.AreEqual(3, b.Trace.RequestsSent);
        }

        [Test]
        public void EventToAPlayerWhoLeft_Vanishes()
        {
            SimWorld world = Probes.World();
            SimClient a = world.Join(), b = world.Join();
            Probes.Do(a, k => k.Emit(AsoK.CMD_SEND_ACK, b.Id, 1, 0));
            world.Leave(b);
            int steps = b.Trace.Steps;
            world.Run(1.0);
            Assert.AreEqual(steps, b.Trace.Steps);
            Assert.AreEqual(1, world.Net.EventsLost);
        }
    }

    public class SimStateTests
    {
        private static void Serialise(SimClient c, int which)
        {
            int cmd = which == AsoK.SYNC_CORE ? AsoK.CMD_SERIALIZE_CORE : which == AsoK.SYNC_QUEUE ? AsoK.CMD_SERIALIZE_QUEUE : AsoK.CMD_SERIALIZE_HISTORY;
            Probes.Do(c, k => k.Emit(cmd));
        }

        private static int[] RxI(SimClient c)
        {
            return (int[])c.Bag[AsoK.BAG_RX_I];
        }

        private static List<int> RecordRevs(SimClient c)
        {
            List<int> revs = new List<int>();
            c.Probe.React = (k, e) => { if (e.Ev == AsoK.EV_CORE_RECEIVED) revs.Add(RxI(c)[AsoK.I_REV]); };
            return revs;
        }

        [Test]
        public void Core_ArrivesInTheReceiveSlotsAsTheSyncedTypes()
        {
            SimWorld world = Probes.World();
            SimClient a = world.Join(), b = world.Join();
            Probes.SetI(a, AsoK.I_MEDIA_ID, 5);
            Probes.SetI(a, AsoK.I_PHASE, 256 + AsoK.PHASE_PLAYING);
            Probes.SetI(a, AsoK.I_QREV_SEEN, 17);
            Probes.SetI(a, AsoK.I_QREV, 99);
            Probes.SetD(a, AsoK.D_ANCHOR_SERVER, 123.456789012);
            Probes.SetD(a, AsoK.D_SPEED, 1.1);
            Probes.SetD(a, AsoK.D_DURATION, 1e300);
            ((string[])a.Bag[AsoK.BAG_S])[AsoK.S_TITLE] = "title";
            Probes.SetUrl(a, SimScript.FILE_A);
            a.Bag[AsoK.BAG_GRANTS] = new[] { 3, 4 };
            a.Bag[AsoK.BAG_SUB_URL] = new[] { new VRCUrl("https://subs.example/a.vtt") };
            Serialise(a, AsoK.SYNC_CORE);
            world.Run(0.2);
            Assert.AreEqual(1, b.Probe.Count(AsoK.EV_CORE_RECEIVED));
            Assert.AreEqual(5, RxI(b)[AsoK.I_MEDIA_ID]);
            Assert.AreEqual(AsoK.PHASE_PLAYING, RxI(b)[AsoK.I_PHASE]);
            Assert.AreEqual(17, RxI(b)[AsoK.I_QREV_SEEN]);
            Assert.AreEqual(0, RxI(b)[AsoK.I_QREV], "the queue's stamp is not part of the core");
            double[] rxD = (double[])b.Bag[AsoK.BAG_RX_D];
            Assert.AreEqual(123.456789012, rxD[AsoK.D_ANCHOR_SERVER]);
            Assert.AreEqual((double)1.1f, rxD[AsoK.D_SPEED]);
            Assert.AreEqual((double)float.MaxValue, rxD[AsoK.D_DURATION]);
            Assert.AreEqual("title", ((string[])b.Bag[AsoK.BAG_RX_S])[0]);
            Assert.AreEqual(SimScript.FILE_A, ((VRCUrl[])b.Bag[AsoK.BAG_RX_U])[AsoK.U_MAIN].Get());
            object[] rxArr = (object[])b.Bag[AsoK.BAG_RX_ARR];
            Assert.AreEqual(new[] { 3, 4 }, (int[])rxArr[AsoK.BAG_GRANTS - 4]);
            Assert.AreEqual(1, ((VRCUrl[])rxArr[AsoK.BAG_SUB_URL - 4]).Length);
            Assert.IsNull(rxArr[AsoK.BAG_Q_ID - 4]);
            Assert.AreEqual(0, b.I(AsoK.I_MEDIA_ID), "the kernel decides whether received state is applied");
            Assert.AreEqual(1, b.Trace.Received[AsoK.SYNC_CORE]);
        }

        [Test]
        public void QueueAndHistory_TravelAsSeparateObjects()
        {
            SimWorld world = Probes.World();
            SimClient a = world.Join(), b = world.Join();
            Probes.SetI(a, AsoK.I_MEDIA_ID, 5);
            Probes.SetI(a, AsoK.I_QREV, 31);
            Probes.SetI(a, AsoK.I_QPLAYING_ID, 32);
            Probes.SetI(a, AsoK.I_HREV, 41);
            int[] ids = { 7, 8 };
            a.Bag[AsoK.BAG_Q_ID] = ids;
            a.Bag[AsoK.BAG_H_ID] = new[] { 9 };
            Serialise(a, AsoK.SYNC_QUEUE);
            ids[0] = 70;
            world.Run(0.2);
            Assert.AreEqual(1, b.Probe.Count(AsoK.EV_QUEUE_RECEIVED));
            Assert.AreEqual(0, b.Probe.Count(AsoK.EV_CORE_RECEIVED) + b.Probe.Count(AsoK.EV_HISTORY_RECEIVED));
            Assert.AreEqual(new[] { 31, 32, 0, 0 }, new[] { RxI(b)[AsoK.I_QREV], RxI(b)[AsoK.I_QPLAYING_ID], RxI(b)[AsoK.I_MEDIA_ID], RxI(b)[AsoK.I_HREV] });
            object[] rxArr = (object[])b.Bag[AsoK.BAG_RX_ARR];
            Assert.AreEqual(new[] { 7, 8 }, (int[])rxArr[AsoK.BAG_Q_ID - 4], "a later change on the sender does not reach a sent copy");
            Assert.IsNull(rxArr[AsoK.BAG_H_ID - 4]);
            Serialise(a, AsoK.SYNC_HISTORY);
            world.Run(0.2);
            Assert.AreEqual(41, RxI(b)[AsoK.I_HREV]);
            Assert.AreEqual(new[] { 9 }, (int[])rxArr[AsoK.BAG_H_ID - 4]);
            Assert.AreEqual(new[] { 9 }, a.Trace.Serials[1].Snapshot.Ids());
        }

        [Test]
        public void EveryReceiverGetsItsOwnArrays()
        {
            SimWorld world = Probes.World();
            SimClient a = world.Join(), b = world.Join(), c = world.Join();
            a.Bag[AsoK.BAG_Q_ID] = new[] { 1, 2, 3 };
            Serialise(a, AsoK.SYNC_QUEUE);
            world.Run(0.2);
            object fromB = ((object[])b.Bag[AsoK.BAG_RX_ARR])[AsoK.BAG_Q_ID - 4], fromC = ((object[])c.Bag[AsoK.BAG_RX_ARR])[AsoK.BAG_Q_ID - 4];
            Assert.AreNotSame(fromB, fromC);
            Assert.AreNotSame(fromB, a.Bag[AsoK.BAG_Q_ID]);
            Assert.AreEqual((int[])fromB, (int[])fromC);
        }

        [Test]
        public void PostSerialize_ReportsSuccessAndSize()
        {
            SimWorld world = Probes.World();
            SimClient a = world.Join();
            world.Join();
            Probes.SetUrl(a, "https://www.youtube.com/watch?v=dQw4w9WgXcQ");
            ((string[])a.Bag[AsoK.BAG_S])[AsoK.S_TITLE] = new string('t', 40);
            Serialise(a, AsoK.SYNC_CORE);
            Assert.AreEqual(0, a.Probe.Count(AsoK.EV_POST_SERIALIZE));
            world.Run(SimClient.FRAME * 1.5);
            ProbeEvent post = Probes.Last(a, AsoK.EV_POST_SERIALIZE);
            Assert.AreEqual(new[] { AsoK.SYNC_CORE, 1, 120 + 2 * 83 }, new[] { post.I[0], post.I[1], post.I[2] });
            Assert.IsTrue(a.Trace.Serials[0].Sent);
        }

        [Test]
        public void NonOwner_SerialisesNothing()
        {
            SimWorld world = Probes.World();
            SimClient a = world.Join(), b = world.Join();
            Serialise(b, AsoK.SYNC_CORE);
            world.Run(1.0);
            Assert.AreEqual(0, a.Probe.Count(AsoK.EV_CORE_RECEIVED));
            Assert.AreEqual(0, b.Probe.Count(AsoK.EV_POST_SERIALIZE));
            Assert.IsFalse(b.Trace.Serials[0].SeesSelfAsOwner);
            Assert.IsFalse(b.Trace.Serials[0].Sent);
            Assert.IsNull(world.Net.Latest[AsoK.SYNC_CORE]);
        }

        [Test]
        public void Undelivered_ComparesStampsAndNotPackets()
        {
            SimWorld world = Probes.World();
            SimClient a = world.Join(), b = world.Join();
            world.Run(1.0);
            Assert.IsNull(world.Net.Undelivered());
            Probes.SetI(a, AsoK.I_ROLE, AsoK.R_AUTHORITY);
            Probes.SetI(a, AsoK.I_QREV, 5);
            Probes.Do(a, k => k.Emit(AsoK.CMD_SERIALIZE_QUEUE));
            world.Run(1.0);
            StringAssert.Contains("client " + b.Id + " lacks object " + AsoK.SYNC_QUEUE, world.Net.Undelivered(), "it arrived, but it was turned away");
            Probes.SetI(b, AsoK.I_QREV, 5);
            Assert.IsNull(world.Net.Undelivered());
            b.StateFault = snap => -1.0;
            Probes.Do(a, k => k.Emit(AsoK.CMD_SERIALIZE_QUEUE));
            world.Run(1.0);
            Assert.IsNull(world.Net.Undelivered(), "the repeat of a state it holds was lost");
        }

        [Test]
        public void FailedSerialisation_IsReportedAndNotDelivered()
        {
            SimWorld world = Probes.World();
            SimClient a = world.Join(), b = world.Join();
            a.FailSerialisations[AsoK.SYNC_CORE] = 1;
            Serialise(a, AsoK.SYNC_CORE);
            world.Run(1.0);
            Assert.AreEqual(0, Probes.Last(a, AsoK.EV_POST_SERIALIZE).I[1]);
            Assert.AreEqual(0, b.Probe.Count(AsoK.EV_CORE_RECEIVED));
            Serialise(a, AsoK.SYNC_CORE);
            world.Run(1.0);
            Assert.AreEqual(1, Probes.Last(a, AsoK.EV_POST_SERIALIZE).I[1]);
            Assert.AreEqual(1, b.Probe.Count(AsoK.EV_CORE_RECEIVED));
        }

        [Test]
        public void IntermediateStates_MayBeSkipped()
        {
            SimWorld world = Probes.World();
            SimClient a = world.Join(), b = world.Join();
            List<int> revs = RecordRevs(b);
            for (int rev = 1; rev <= 3; rev++)
            {
                Probes.SetI(a, AsoK.I_REV, rev);
                Serialise(a, AsoK.SYNC_CORE);
            }
            world.Run(1.0);
            Assert.AreEqual(new[] { 3 }, revs.ToArray());
            Assert.AreEqual(2, world.Net.StatesSkipped);
        }

        [Test]
        public void OneWriter_NeverGoesBackwardsAndTheLatestAlwaysArrives()
        {
            for (int seed = 1; seed <= 30; seed++)
            {
                SimWorld world = Probes.World(SimProfile.Ordered(), seed);
                SimClient a = world.Join(), b = world.Join();
                List<int> revs = RecordRevs(b);
                for (int rev = 1; rev <= 20; rev++)
                {
                    Probes.SetI(a, AsoK.I_REV, rev);
                    Serialise(a, AsoK.SYNC_CORE);
                    world.Run(world.Rng.Range(0.0, 0.3));
                }
                world.Run(1.0);
                for (int i = 1; i < revs.Count; i++) Assert.Greater(revs[i], revs[i - 1], "seed " + seed);
                Assert.AreEqual(20, revs[revs.Count - 1], "seed " + seed);
            }
        }

        private static int LastRevAfterHandover(bool stale, int seed)
        {
            SimProfile profile = SimProfile.Ordered();
            profile.StaleOwnerSerialisation = stale;
            SimWorld world = Probes.World(profile, seed);
            SimClient a = world.Join(), b = world.Join(), c = world.Join();
            world.Run(2.0);
            List<int> revs = RecordRevs(c);
            Probes.SetI(a, AsoK.I_REV, 1);
            Serialise(a, AsoK.SYNC_CORE);
            world.Net.Transfer(b.Id);
            Probes.SetI(b, AsoK.I_REV, 2);
            Serialise(b, AsoK.SYNC_CORE);
            world.Run(2.0);
            return revs[revs.Count - 1];
        }

        [Test]
        public void PreviousOwnersLastState_MayArriveAfterTheNewOwnersFirst()
        {
            int staleLast = 0;
            for (int seed = 1; seed <= 40; seed++)
            {
                if (LastRevAfterHandover(true, seed) == 1) staleLast++;
                Assert.AreEqual(2, LastRevAfterHandover(false, seed), "seed " + seed);
            }
            Assert.Greater(staleLast, 5);
            Assert.Less(staleLast, 35);
        }

        [TestCase(0.0, 1)]
        [TestCase(1.0, 0)]
        public void Joiner_GetsTheLatestOfEachObjectOrMissesIt(double loss, int expected)
        {
            SimProfile profile = Probes.Fixed();
            profile.JoinStateLoss = loss;
            SimWorld world = Probes.World(profile);
            SimClient a = world.Join();
            Probes.SetI(a, AsoK.I_REV, 1);
            Serialise(a, AsoK.SYNC_CORE);
            Probes.SetI(a, AsoK.I_REV, 2);
            Serialise(a, AsoK.SYNC_CORE);
            Serialise(a, AsoK.SYNC_QUEUE);
            world.Run(1.0);
            SimClient b = world.Join();
            world.Run(1.0);
            Assert.AreEqual(expected, b.Probe.Count(AsoK.EV_CORE_RECEIVED));
            Assert.AreEqual(expected, b.Probe.Count(AsoK.EV_QUEUE_RECEIVED));
            Assert.AreEqual(0, b.Probe.Count(AsoK.EV_HISTORY_RECEIVED));
            Assert.AreEqual(expected == 1 ? 2 : 0, RxI(b)[AsoK.I_REV]);
        }

        [Test]
        public void Wake_DeliversTheLatestStateOnce()
        {
            SimWorld world = Probes.World();
            SimClient a = world.Join(), b = world.Join();
            world.Run(1.0);
            List<int> revs = RecordRevs(b);
            world.Suspend(b);
            for (int rev = 1; rev <= 3; rev++)
            {
                Probes.SetI(a, AsoK.I_REV, rev);
                Serialise(a, AsoK.SYNC_CORE);
                world.Run(1.0);
            }
            Assert.AreEqual(0, revs.Count);
            world.Wake(b);
            world.Run(1.0);
            Assert.AreEqual(new[] { 3 }, revs.ToArray());
            world.Suspend(b);
            world.Wake(b);
            world.Run(1.0);
            Assert.AreEqual(1, revs.Count);
        }

        [Test]
        public void LostSerialisation_ReachesNobody()
        {
            SimProfile profile = Probes.Fixed();
            profile.SyncLoss = 1.0;
            SimWorld world = Probes.World(profile);
            SimClient a = world.Join(), b = world.Join();
            Serialise(a, AsoK.SYNC_CORE);
            world.Run(1.0);
            Assert.AreEqual(0, b.Probe.Count(AsoK.EV_CORE_RECEIVED));
            Assert.AreEqual(1, world.Net.StatesLost);
            Assert.AreEqual(1, Probes.Last(a, AsoK.EV_POST_SERIALIZE).I[1]);
        }

        [Test]
        public void ObjectsHaveIndependentDelays()
        {
            int queueFirst = 0;
            for (int seed = 1; seed <= 30; seed++)
            {
                SimWorld world = Probes.World(SimProfile.Ordered(), seed);
                SimClient a = world.Join(), b = world.Join();
                Serialise(a, AsoK.SYNC_CORE);
                Serialise(a, AsoK.SYNC_QUEUE);
                world.Run(1.0);
                List<ProbeEvent> got = b.Probe.Taken.FindAll(e => e.Ev == AsoK.EV_CORE_RECEIVED || e.Ev == AsoK.EV_QUEUE_RECEIVED);
                Assert.AreEqual(2, got.Count);
                if (got[0].Ev == AsoK.EV_QUEUE_RECEIVED) queueFirst++;
            }
            Assert.Greater(queueFirst, 3);
            Assert.Less(queueFirst, 27);
        }
    }

    public class SimOwnershipTests
    {
        private static bool AllSee(SimWorld world, int owner)
        {
            return world.Clients.TrueForAll(c => c.Left || c.OwnerView == owner);
        }

        [Test]
        public void FirstPlayerOwnsTheObject()
        {
            SimWorld world = Probes.World();
            SimClient a = world.Join(), b = world.Join();
            Assert.AreEqual(a.Id, world.Net.TrueOwner);
            Assert.IsTrue(AllSee(world, a.Id));
            Assert.AreSame(a, world.Master());
            Assert.AreSame(b, world.Find(b.Id));
            Assert.IsNull(world.Find(99));
        }

        [Test]
        public void Take_IsLocalAtOnceAndReachesOthersLater()
        {
            SimWorld world = Probes.World();
            SimClient a = world.Join(), b = world.Join(), c = world.Join();
            world.Run(1.0);
            int rosters = c.Probe.Count(AsoK.EV_ROSTER);
            Probes.Do(b, k => k.Emit(AsoK.CMD_TAKE_OWNERSHIP));
            Assert.AreEqual(b.Id, b.OwnerView);
            Assert.AreEqual(a.Id, c.OwnerView);
            Assert.AreEqual(a.Id, world.Net.TrueOwner);
            world.Run(0.15);
            Assert.AreEqual(b.Id, world.Net.TrueOwner);
            Assert.AreEqual(a.Id, c.OwnerView);
            world.Run(0.1);
            Assert.IsTrue(AllSee(world, b.Id));
            Assert.AreEqual(rosters + 1, c.Probe.Count(AsoK.EV_ROSTER), "OnOwnershipTransferred posts the roster");
            Assert.AreEqual(1, world.Net.Transfers);
            Assert.AreEqual(1, b.Trace.Count(AsoK.CMD_TAKE_OWNERSHIP));
        }

        [Test]
        public void SimultaneousTakes_ResolveToOneWinner()
        {
            for (int seed = 1; seed <= 20; seed++)
            {
                SimWorld world = Probes.World(SimProfile.Ordered(), seed);
                SimClient a = world.Join(), b = world.Join(), c = world.Join();
                world.Run(2.0);
                Probes.Do(b, k => k.Emit(AsoK.CMD_TAKE_OWNERSHIP));
                Probes.Do(c, k => k.Emit(AsoK.CMD_TAKE_OWNERSHIP));
                Assert.AreEqual(b.Id, b.OwnerView);
                Assert.AreEqual(c.Id, c.OwnerView);
                world.Run(2.0);
                Assert.AreNotEqual(a.Id, world.Net.TrueOwner, "seed " + seed);
                Assert.IsTrue(AllSee(world, world.Net.TrueOwner), "seed " + seed);
                Assert.AreEqual(1, world.Net.Transfers);
            }
        }

        [Test]
        public void OwnerLeaves_NobodyOwnsForAWhileThenAnyRemainingPlayer()
        {
            HashSet<int> chosen = new HashSet<int>();
            for (int seed = 1; seed <= 30; seed++)
            {
                SimWorld world = Probes.World(Probes.Fixed(), seed);
                SimClient a = world.Join(), b = world.Join(), c = world.Join();
                world.Run(1.0);
                world.Suspend(c);
                world.Leave(a);
                Assert.AreEqual(-1, b.OwnerView);
                world.Run(0.45);
                Assert.AreEqual(-1, b.OwnerView);
                Assert.AreEqual(a.Id, c.OwnerView, "a sleeping client keeps its view");
                world.Run(0.3);
                Assert.IsTrue(world.Net.TrueOwner == b.Id || world.Net.TrueOwner == c.Id);
                Assert.AreEqual(world.Net.TrueOwner, b.OwnerView);
                chosen.Add(world.Net.TrueOwner);
                world.Wake(c);
                world.Run(0.2);
                Assert.IsTrue(AllSee(world, world.Net.TrueOwner));
            }
            Assert.AreEqual(2, chosen.Count, "a suspended player can be handed the object");
        }

        [Test]
        public void OwnerLeaves_TheForcedSuccessorIsUsed()
        {
            SimWorld world = Probes.World();
            SimClient a = world.Join();
            world.Join();
            SimClient c = world.Join();
            world.Net.ForcedNextOwner = c.Id;
            world.Leave(a);
            world.Run(1.0);
            Assert.IsTrue(AllSee(world, c.Id));
        }

        [Test]
        public void LastPlayerLeaves_ThenANewPlayerOwns()
        {
            SimWorld world = Probes.World();
            SimClient a = world.Join();
            world.Leave(a);
            world.Run(1.0);
            Assert.AreEqual(-1, world.Net.TrueOwner);
            SimClient b = world.Join();
            Assert.AreEqual(b.Id, b.OwnerView);
            Assert.AreEqual(1, world.Present());
        }

        private static SimWorld Hung(int mode, out SimClient owner, out SimClient taker, out SimClient third)
        {
            SimProfile profile = Probes.Fixed();
            profile.HungTake = mode;
            SimWorld world = Probes.World(profile);
            owner = world.Join();
            taker = world.Join();
            third = world.Join();
            world.Run(1.0);
            world.Freeze(owner, 30.0);
            SimClient t = taker;
            Probes.Do(t, k => k.Emit(AsoK.CMD_TAKE_OWNERSHIP));
            return world;
        }

        [Test]
        public void HungOwner_TakeSucceeds()
        {
            SimClient owner, taker, third;
            SimWorld world = Hung(SimProfile.HUNG_SUCCEEDS, out owner, out taker, out third);
            world.Run(1.0);
            Assert.AreEqual(taker.Id, world.Net.TrueOwner);
            Assert.AreEqual(taker.Id, third.OwnerView);
        }

        [Test]
        public void HungOwner_TakeIsRevertedOnTheRequester()
        {
            SimClient owner, taker, third;
            SimWorld world = Hung(SimProfile.HUNG_REVERTED, out owner, out taker, out third);
            world.Run(1.9);
            Assert.AreEqual(taker.Id, taker.OwnerView);
            Assert.AreEqual(owner.Id, third.OwnerView);
            world.Run(0.5);
            Assert.AreEqual(owner.Id, taker.OwnerView);
            Assert.AreEqual(owner.Id, world.Net.TrueOwner);
            Assert.AreEqual(0, world.Net.Transfers);
        }

        [Test]
        public void HungOwner_TakeNeverResolves()
        {
            SimClient owner, taker, third;
            SimWorld world = Hung(SimProfile.HUNG_NEVER, out owner, out taker, out third);
            world.Run(20.0);
            Assert.AreEqual(taker.Id, taker.OwnerView);
            Assert.AreEqual(owner.Id, third.OwnerView);
            Assert.AreEqual(owner.Id, world.Net.TrueOwner);
            SimClient t = taker;
            Probes.Do(t, k => k.Emit(AsoK.CMD_SERIALIZE_CORE));
            world.Run(1.0);
            Assert.IsTrue(taker.Trace.Serials[0].SeesSelfAsOwner);
            Assert.IsFalse(taker.Trace.Serials[0].Sent);
            Assert.AreEqual(1, taker.Probe.Count(AsoK.EV_POST_SERIALIZE));
            Assert.AreEqual(0, third.Probe.Count(AsoK.EV_CORE_RECEIVED));
            world.Net.ForcedNextOwner = third.Id;
            world.Leave(owner);
            world.Run(1.0);
            Assert.IsTrue(AllSee(world, third.Id));
        }

        [TestCase(true, false)]
        [TestCase(false, false)]
        [TestCase(true, true)]
        public void HungOwner_ATakeThatNeverResolvedIsAnsweredWhenTheOwnerRunsAgain(bool allowed, bool asleep)
        {
            SimProfile profile = Probes.Fixed();
            profile.HungTake = SimProfile.HUNG_NEVER;
            SimWorld world = Probes.World(profile);
            SimClient owner = world.Join(), taker = world.Join(), third = world.Join();
            world.Run(1.0);
            world.TransferRule = (requester, current) => allowed;
            if (asleep) world.Suspend(owner);
            else world.Freeze(owner, 30.0);
            Probes.Do(taker, k => k.Emit(AsoK.CMD_TAKE_OWNERSHIP));
            Probes.Do(third, k => k.Emit(AsoK.CMD_TAKE_OWNERSHIP));
            world.Run(29.0);
            Assert.AreEqual(taker.Id, taker.OwnerView);
            Assert.AreEqual(third.Id, third.OwnerView);
            Assert.AreEqual(owner.Id, world.Net.TrueOwner);
            world.Run(2.0);
            world.Heal();
            world.Run(1.0);
            Assert.IsTrue(AllSee(world, allowed ? taker.Id : owner.Id), "VRChat's ownership settles once the owner is no longer hung");
            Assert.AreEqual(allowed ? 1 : 0, world.Net.Transfers);
        }

        [Test]
        public void Take_RefusedByTheTransferRuleIsReverted()
        {
            SimWorld world = Probes.World();
            SimClient a = world.Join(), b = world.Join();
            world.TransferRule = (requester, owner) => false;
            Probes.Do(b, k => k.Emit(AsoK.CMD_TAKE_OWNERSHIP));
            Assert.AreEqual(b.Id, b.OwnerView);
            world.Run(1.0);
            Assert.IsTrue(AllSee(world, a.Id));
            Assert.AreEqual(0, world.Net.Transfers);
        }

        [Test]
        public void Take_ByTheOwnerChangesNothing()
        {
            SimWorld world = Probes.World();
            SimClient a = world.Join();
            world.Join();
            Probes.Do(a, k => k.Emit(AsoK.CMD_TAKE_OWNERSHIP));
            world.Run(1.0);
            Assert.AreEqual(0, world.Net.Transfers);
            Assert.IsTrue(AllSee(world, a.Id));
        }

        [Test]
        public void Joiner_MaySeeItselfAsOwnerBeforeItIsSettled()
        {
            SimProfile profile = Probes.Fixed();
            profile.JoinerSelfOwner = 0.5;
            SimWorld world = Probes.World(profile);
            SimClient a = world.Join();
            SimClient b = world.Join();
            Assert.AreEqual(b.Id, b.OwnerView);
            Assert.AreEqual(a.Id, world.Net.TrueOwner);
            Assert.AreEqual(b.Id, b.Probe.Taken[0].OwnerId);
            world.Run(0.6);
            Assert.AreEqual(a.Id, b.OwnerView);
        }

        [Test]
        public void Wake_LeavesTheOwnershipViewStaleForAWhile()
        {
            SimProfile profile = Probes.Fixed();
            profile.StaleOwnerViewMax = 3.0;
            int staleSeen = 0;
            for (int seed = 1; seed <= 10; seed++)
            {
                SimWorld world = Probes.World(profile, seed);
                SimClient a = world.Join(), b = world.Join(), c = world.Join();
                world.Run(1.0);
                world.Suspend(c);
                world.Net.Transfer(b.Id);
                world.Run(5.0);
                world.Wake(c);
                if (c.OwnerView == a.Id && c.StaleViewUntil > world.Now) staleSeen++;
                world.Run(3.1);
                Assert.AreEqual(b.Id, c.OwnerView);
            }
            Assert.Greater(staleSeen, 5);
        }
    }

    public class SimLocalClockTests
    {
        [TestCase(false, 10.0)]
        [TestCase(true, 0.0)]
        public void Suspension_AdvancesOrStopsTheLocalClock(bool stops, double expected)
        {
            SimProfile profile = Probes.Fixed();
            profile.SuspendClockStops = stops;
            SimWorld world = Probes.World(profile);
            SimClient c = world.Join();
            world.Run(1.0);
            double before = c.NowLocal;
            world.Suspend(c);
            world.Run(10.0);
            world.Wake(c);
            Assert.AreEqual(expected, c.NowLocal - before, 1e-6);
            Assert.AreEqual(SimClock.Wrap(profile.ServerStart + 11.0), c.NowServer(), 1e-6, "the server clock is never the local one");
        }

        [Test]
        public void DelayedEvent_WaitsForItsLocalTimeWhenTheClockStood()
        {
            SimProfile profile = Probes.Fixed();
            profile.SuspendClockStops = true;
            SimWorld world = Probes.World(profile);
            SimClient c = world.Join();
            c.Probe.StartsTick = false;
            Probes.Do(c, k => k.Emit(AsoK.CMD_TIMER, AsoK.T_HOLD, 0, 0, 5.0));
            world.Run(1.0);
            world.Suspend(c);
            world.Run(10.0);
            world.Wake(c);
            world.Run(3.9);
            Assert.AreEqual(0, c.Probe.Of(AsoK.EV_TIMER).FindAll(e => e.I[0] == AsoK.T_HOLD).Count);
            world.Run(0.2);
            Assert.AreEqual(1, c.Probe.Of(AsoK.EV_TIMER).FindAll(e => e.I[0] == AsoK.T_HOLD).Count);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Tick_SurvivesSuspensionAndFreeze(bool stops)
        {
            SimProfile profile = Probes.Fixed();
            profile.SuspendClockStops = stops;
            SimWorld world = Probes.World(profile);
            SimClient c = world.Join();
            world.Run(3.0);
            world.Suspend(c);
            world.Run(20.0);
            world.Wake(c);
            int ticks = c.Probe.Count(AsoK.EV_TIMER);
            world.Run(10.0);
            Assert.That(c.Probe.Count(AsoK.EV_TIMER) - ticks, Is.InRange(4, 6));
            world.Freeze(c, 7.0);
            world.Run(8.0);
            ticks = c.Probe.Count(AsoK.EV_TIMER);
            world.Run(10.0);
            Assert.That(c.Probe.Count(AsoK.EV_TIMER) - ticks, Is.InRange(4, 6));
        }

        [Test]
        public void LocalClocks_DriftApartInsideTheProfile()
        {
            SimProfile profile = SimProfile.Ordered();
            profile.DriftMax = 0.001;
            SimWorld world = Probes.World(profile, 2);
            SimClient a = world.Join(), b = world.Join();
            world.Run(1000.0);
            double gap = Math.Abs(a.NowLocal - b.NowLocal);
            Assert.Greater(gap, 0.0);
            Assert.LessOrEqual(gap, 2.0 + 1e-6);
        }
    }

    public class SimFaultTests
    {
        [Test]
        public void EventFault_LosesOrDelaysNamedEvents()
        {
            SimWorld world = Probes.World();
            SimClient a = world.Join(), b = world.Join();
            int acks = 0;
            b.EventFault = name => name != "NetAck" ? 0.0 : ++acks == 1 ? -1.0 : acks == 2 ? 3.0 : 0.0;
            for (int i = 1; i <= 3; i++)
            {
                int reqId = i;
                Probes.Do(a, k =>
                {
                    k.Emit(AsoK.CMD_SEND_ACK, b.Id, reqId, 0);
                    k.Emit(AsoK.CMD_SEND_BEAT, 0);
                });
                world.Run(0.5);
            }
            List<ProbeEvent> got = b.Probe.Of(AsoK.EV_ACK);
            Assert.AreEqual(1, got.Count);
            Assert.AreEqual(3, got[0].I[1]);
            Assert.AreEqual(3, b.Probe.Count(AsoK.EV_NET_BEAT));
            world.Run(3.0);
            Assert.AreEqual(2, Probes.Last(b, AsoK.EV_ACK).I[1], "the delayed one arrives out of order");
            Assert.AreEqual(1, world.Net.EventsLost);
        }

        [Test]
        public void StateFault_LosesOrDelaysOneObject()
        {
            SimWorld world = Probes.World();
            SimClient a = world.Join(), b = world.Join();
            b.StateFault = snap => snap.Which == AsoK.SYNC_CORE ? -1.0 : snap.Which == AsoK.SYNC_QUEUE ? 2.0 : 0.0;
            Probes.Do(a, k =>
            {
                k.Emit(AsoK.CMD_SERIALIZE_CORE);
                k.Emit(AsoK.CMD_SERIALIZE_QUEUE);
                k.Emit(AsoK.CMD_SERIALIZE_HISTORY);
            });
            world.Run(1.0);
            Assert.AreEqual(new[] { 0, 0, 1 }, new[] { b.Probe.Count(AsoK.EV_CORE_RECEIVED), b.Probe.Count(AsoK.EV_QUEUE_RECEIVED), b.Probe.Count(AsoK.EV_HISTORY_RECEIVED) });
            world.Run(2.0);
            Assert.AreEqual(1, b.Probe.Count(AsoK.EV_QUEUE_RECEIVED));
            Assert.AreEqual(0, b.Probe.Count(AsoK.EV_CORE_RECEIVED));
        }
    }

    public class SimReviewNetworkTests
    {
        [Test]
        public void EventToOwner_RoutedAtSendGoesToTheOwnerTheSenderSees()
        {
            SimProfile profile = Probes.Fixed();
            profile.OwnerRoutedAtSend = true;
            SimWorld world = Probes.World(profile);
            SimClient a = world.Join(), b = world.Join(), c = world.Join();
            world.Run(1.0);
            b.OwnerView = c.Id;
            Probes.Do(b, k => k.Emit(AsoK.CMD_SEND_SYNC_PLEASE, 1));
            world.Run(0.5);
            Assert.AreEqual(a.Id, world.Net.TrueOwner);
            Assert.AreEqual(0, a.Probe.Count(AsoK.EV_NET_SYNC_PLEASE), "the sender does not know the real owner");
            Assert.AreEqual(1, c.Probe.Count(AsoK.EV_NET_SYNC_PLEASE));
            b.OwnerView = b.Id;
            Probes.Do(b, k => k.Emit(AsoK.CMD_SEND_SYNC_PLEASE, 2));
            Assert.AreEqual(1, b.Probe.Count(AsoK.EV_NET_SYNC_PLEASE), "a sender that sees itself as owner runs the event locally");
            world.Run(0.5);
            Assert.AreEqual(0, a.Probe.Count(AsoK.EV_NET_SYNC_PLEASE));
            b.OwnerView = -1;
            Probes.Do(b, k => k.Emit(AsoK.CMD_SEND_SYNC_PLEASE, 3));
            world.Run(0.5);
            Assert.AreEqual(1, world.Net.EventsLost);
        }

        [Test]
        public void EventToOwner_RoutedAtDeliveryIgnoresTheSendersView()
        {
            SimWorld world = Probes.World();
            SimClient a = world.Join(), b = world.Join(), c = world.Join();
            world.Run(1.0);
            b.OwnerView = c.Id;
            Probes.Do(b, k => k.Emit(AsoK.CMD_SEND_SYNC_PLEASE, 1));
            world.Run(0.5);
            Assert.AreEqual(1, a.Probe.Count(AsoK.EV_NET_SYNC_PLEASE));
            Assert.AreEqual(0, c.Probe.Count(AsoK.EV_NET_SYNC_PLEASE));
        }

        [Test]
        public void Order_HoldsPerReceiverNotAcrossReceivers()
        {
            SimProfile profile = Probes.Fixed();
            profile.EventDelayMin = 0.0;
            profile.EventDelayMax = 1.0;
            int overtaken = 0;
            for (int seed = 1; seed <= 20; seed++)
            {
                SimWorld world = Probes.World(profile, seed);
                SimClient a = world.Join(), b = world.Join(), c = world.Join();
                world.Run(1.0);
                double toB = 0.0, toC = 0.0, toBAgain = 0.0;
                b.Probe.React = (k, e) =>
                {
                    if (e.Ev == AsoK.EV_ACK && e.I[1] == 1) toB = world.Now;
                    if (e.Ev == AsoK.EV_ACK && e.I[1] == 3) toBAgain = world.Now;
                };
                c.Probe.React = (k, e) => { if (e.Ev == AsoK.EV_ACK) toC = world.Now; };
                Probes.Do(a, k =>
                {
                    k.Emit(AsoK.CMD_SEND_ACK, b.Id, 1, 0);
                    k.Emit(AsoK.CMD_SEND_ACK, c.Id, 2, 0);
                    k.Emit(AsoK.CMD_SEND_ACK, b.Id, 3, 0);
                });
                world.Run(3.0);
                Assert.Greater(toBAgain, toB, "seed " + seed + ": one receiver sees the send order");
                if (toC < toB) overtaken++;
            }
            Assert.Greater(overtaken, 0, "an event to one receiver may arrive before an earlier event to another");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Roster_IsNotReplayedForEveryIntervalOfAPause(bool freeze)
        {
            SimWorld world = Probes.World();
            SimClient a = world.Join(), b = world.Join();
            world.Run(1.0);
            if (freeze) world.Freeze(b, 120.0);
            else world.Suspend(b);
            world.Run(119.0);
            int before = b.Probe.Count(AsoK.EV_ROSTER);
            world.Run(1.5);
            world.Wake(b);
            Assert.AreEqual(before + 1, b.Probe.Count(AsoK.EV_ROSTER), "one roster when it runs again, as a delayed-event chain fires once");
            world.Run(2.0 * AsoK.DEF_BEAT_INTERVAL);
            Assert.AreEqual(before + 3, b.Probe.Count(AsoK.EV_ROSTER), "and the periodic post goes on");
        }

        [Test]
        public void Rouse_MarksTheLocalTimeOfTheLastWakeOrUnfreeze()
        {
            SimWorld world = Probes.World();
            SimClient a = world.Join();
            Assert.AreEqual(double.NegativeInfinity, a.LastAwakeLocal);
            world.Run(1.0);
            world.Freeze(a, 2.0);
            world.Run(5.0);
            Assert.AreEqual(a.NowLocal - 3.0, a.LastAwakeLocal, 1e-6);
            world.Suspend(a);
            world.Run(5.0);
            world.Wake(a);
            Assert.AreEqual(a.NowLocal, a.LastAwakeLocal, 1e-6);
            Assert.AreEqual(2, a.Rouses);
        }
    }
}
