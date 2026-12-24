using System.Collections.Generic;
using Asoyon.Core;
using NUnit.Framework;
using VRC.SDKBase;

namespace Asoyon.Tests
{
    // The requester side.
    public class AsoRequestsTests
    {
        private const int Me = C2Bag.Me;
        private const int Owner = 3;
        private const int Other = 8;
        private const int Media = 77;
        private const int Disc = 9001;
        private const string Video = "https://example.com/video.mp4";

        // A viewer that has applied the state of the authority `Owner`.
        private static object[] Viewer()
        {
            object[] bag = C2Bag.New();
            int[] bi = C2Bag.I(bag);
            C2Bag.Roster(bag, Owner, Me, Other);
            C2Bag.Playing(bag, Media, 600.0, 30.0);
            bi[AsoK.I_ROLE] = AsoK.R_VIEWER;
            bi[AsoK.I_OWNER_ID] = Owner;
            bi[AsoK.I_AUTH_ID] = Owner;
            bi[AsoK.I_AUTH_SEQ] = 555;
            bi[AsoK.I_KNOWN_AUTH_ID] = Owner;
            bi[AsoK.I_KNOWN_AUTH_SEQ] = 555;
            bi[AsoK.I_QAUTH_ID] = Owner;
            bi[AsoK.I_HAUTH_ID] = Owner;
            bi[AsoK.I_QREV] = 321;
            return bag;
        }

        private static object[] Acting()
        {
            object[] bag = C2Bag.New();
            C2Bag.Roster(bag, Me, Other);
            C2Bag.Authority(bag);
            C2Bag.Playing(bag, Media, 600.0, 30.0);
            return bag;
        }

        // What the shell does with a request: PostRequest, then the pump hands EV_LOCAL_REQUEST to OnLocalRequest.
        private static int Request(object[] bag, int kind, int[] ints, double[] doubles = null, object[] objects = null)
        {
            int reqId = AsoRequests.PostRequest(bag, kind, ints, doubles ?? C2Bag.Doubles(), objects ?? C2Bag.Objects());
            if (reqId < 0) return reqId;
            int[] argI = new int[AsoK.ARG_I];
            double[] argD = new double[AsoK.ARG_D];
            object[] argO = new object[AsoK.ARG_O];
            Assert.AreEqual(AsoK.EV_LOCAL_REQUEST, AsoInbox.Take(bag, argI, argD, argO));
            AsoRequests.OnLocalRequest(bag, argI, argD, argO);
            return reqId;
        }

        private static int Seek(object[] bag, double seconds)
        {
            return Request(bag, AsoK.REQ_SEEK, C2Bag.Ints(), C2Bag.Doubles(seconds));
        }

        private static int EnqueueRequest(object[] bag, int id = 0)
        {
            object[] entry = C2Bag.Objects(C2Bag.Url(Video), VRCUrl.Empty, "t", VRCUrl.Empty, "");
            return Request(bag, AsoK.REQ_ENQUEUE, C2Bag.Ints(id, 0), null, entry);
        }

        private static int P(object[] bag, int slot, int field) { return ((int[])bag[AsoK.BAG_PEND_I])[slot * AsoK.P_STRIDE + field]; }
        private static double PD(object[] bag, int slot, int field) { return ((double[])bag[AsoK.BAG_PEND_D])[slot * AsoK.PD_STRIDE + field]; }
        private static int Pending(object[] bag) { return C2Bag.I(bag)[AsoK.I_PENDING_COUNT]; }
        private static List<int[]> Sends(object[] bag) { return C2Bag.Commands(bag, AsoK.CMD_SEND_REQUEST); }
        private static List<int[]> Results(object[] bag) { return C2Bag.Commands(bag, AsoK.CMD_REQUEST_RESULT); }

        private static void Tick(object[] bag, double seconds)
        {
            C2Bag.Pass(bag, seconds);
            C2Bag.ClearCommands(bag);
            AsoRequests.Retries(bag);
        }

        [Test]
        public void PostRequest_AllocatesIncreasingIdsFromOneAndPostsTheEvent()
        {
            object[] bag = Viewer();
            int[] ints = C2Bag.Ints(0, 0, 0, 0, 44, 55);
            double[] doubles = C2Bag.Doubles(12.5);
            Assert.AreEqual(1, AsoRequests.PostRequest(bag, AsoK.REQ_SEEK, ints, doubles, C2Bag.Objects()));
            Assert.AreEqual(new[] { Media, Disc, 0, 0, 44, 55, 0, 0 }, ints, "the caller's array holds a0..a3 again, with the expectations filled in");
            Assert.AreEqual(AsoK.RES_OK, C2Bag.I(bag)[AsoK.I_LAST_REFUSAL]);

            int[] argI = new int[AsoK.ARG_I];
            double[] argD = new double[AsoK.ARG_D];
            Assert.AreEqual(AsoK.EV_LOCAL_REQUEST, AsoInbox.Take(bag, argI, argD, new object[AsoK.ARG_O]));
            Assert.AreEqual(new[] { AsoK.REQ_SEEK, 1, Media, Disc, 0, 0 }, new[] { argI[0], argI[1], argI[2], argI[3], argI[4], argI[5] });
            Assert.AreEqual(12.5, argD[0]);

            Assert.AreEqual(2, AsoRequests.PostRequest(bag, AsoK.REQ_SEEK, C2Bag.Ints(), doubles, C2Bag.Objects()));
            Assert.AreEqual(3, AsoRequests.PostRequest(bag, AsoK.REQ_SET_REPEAT, C2Bag.Ints(AsoK.REPEAT_ONE), C2Bag.Doubles(), C2Bag.Objects()));
            Assert.AreEqual(3, AsoInbox.Count(bag) + 1);
        }

        [TestCase(AsoK.REQ_PLAY_URL, true)]
        [TestCase(AsoK.REQ_ENQUEUE, true)]
        [TestCase(AsoK.REQ_PLAY_ENTRY, true)]
        [TestCase(AsoK.REQ_PLAY_TRACK, true)]
        [TestCase(AsoK.REQ_ADVANCE, false, Description = "the playlist goes on by itself, and skips what is known dead")]
        public void OnLocalRequest_AskingForALinkMakesThisClientTryItAgain(int kind, bool forgotten)
        {
            const string alt = "https://example.com/alt.mp4";
            object[] bag = Viewer();
            C2Bag.Playlists(bag, new[] { "https://example.com/first.mp4", Video });
            ((VRCUrl[])((object[])bag[AsoK.BAG_CONTENT])[AsoK.CT_TRACK_ALT])[1] = C2Bag.Url(alt);
            AsoQueue.Enqueue(bag, 4001, C2Bag.Url(Video), C2Bag.Url(alt), "t", Me, 0, VRCUrl.Empty, "");
            AsoRetry.RememberDead(bag, AsoUrl.Hash(Video));
            AsoRetry.RememberDead(bag, AsoUrl.Hash(alt));
            object[] link = C2Bag.Objects(C2Bag.Url(Video), C2Bag.Url(alt), "t", VRCUrl.Empty, "");
            int[] ints = kind == AsoK.REQ_PLAY_ENTRY ? C2Bag.Ints(0, 4001) : kind == AsoK.REQ_PLAY_TRACK ? C2Bag.Ints(0, 0, 1)
                : kind == AsoK.REQ_ADVANCE ? C2Bag.Ints(0, 1) : C2Bag.Ints();
            Assert.Greater(Request(bag, kind, ints, null, link), 0, "refused with " + C2Bag.I(bag)[AsoK.I_LAST_REFUSAL]);
            Assert.AreEqual(!forgotten, AsoRetry.IsKnownDead(bag, AsoUrl.Hash(Video)));
            Assert.AreEqual(!forgotten, AsoRetry.IsKnownDead(bag, AsoUrl.Hash(alt)));
        }

        [Test]
        public void PostRequest_FillsTheStateTheRequestWasIssuedAgainst()
        {
            object[] bag = Viewer();
            int[] clear = C2Bag.Ints();
            C2Bag.SetRs(bag, Me, AsoK.RS_FLAGS, AsoK.RF_MASTER);
            Assert.Greater(AsoRequests.PostRequest(bag, AsoK.REQ_QUEUE_CLEAR, clear, C2Bag.Doubles(), C2Bag.Objects()), 0);
            Assert.AreEqual(321, clear[0]);

            int[] paused = C2Bag.Ints(0, 0, 1);
            Assert.Greater(AsoRequests.PostRequest(bag, AsoK.REQ_SET_PAUSED, paused, C2Bag.Doubles(), C2Bag.Objects()), 0);
            Assert.AreEqual(new[] { Media, Disc, 1 }, new[] { paused[0], paused[1], paused[2] });

            int[] advance = C2Bag.Ints(0, 1);
            Assert.Greater(AsoRequests.PostRequest(bag, AsoK.REQ_ADVANCE, advance, C2Bag.Doubles(), C2Bag.Objects()), 0);
            Assert.AreEqual(new[] { Media, 1 }, new[] { advance[0], advance[1] });

            int[] repeat = C2Bag.Ints(AsoK.REPEAT_ALL);
            Assert.Greater(AsoRequests.PostRequest(bag, AsoK.REQ_SET_REPEAT, repeat, C2Bag.Doubles(), C2Bag.Objects()), 0);
            Assert.AreEqual(AsoK.REPEAT_ALL, repeat[0], "a request without an expectation keeps its arguments");
        }

        [Test]
        public void PostRequest_TheRequesterMakesTheEntryIdSoAResendCarriesTheSameOne()
        {
            object[] bag = Viewer();
            object[] entry = C2Bag.Objects(C2Bag.Url(Video), VRCUrl.Empty, "t", VRCUrl.Empty, "");
            int[] first = C2Bag.Ints(0, 0);
            int[] second = C2Bag.Ints(0, 0);
            Assert.Greater(AsoRequests.PostRequest(bag, AsoK.REQ_ENQUEUE, first, C2Bag.Doubles(), entry), 0);
            Assert.Greater(AsoRequests.PostRequest(bag, AsoK.REQ_ENQUEUE, second, C2Bag.Doubles(), entry), 0);
            Assert.AreNotEqual(0, first[0]);
            Assert.AreNotEqual(first[0], second[0]);
            Assert.AreEqual(Me, (first[0] >> 16) & 0x3FFF);
            Assert.AreEqual(0, first[0] & 0x40000000);

            int[] given = C2Bag.Ints(C2Bag.UserEntryId(Me, 900), 0);
            Assert.Greater(AsoRequests.PostRequest(bag, AsoK.REQ_ENQUEUE, given, C2Bag.Doubles(), entry), 0);
            Assert.AreEqual(C2Bag.UserEntryId(Me, 900), given[0]);
        }

        [Test]
        public void PostRequest_ASubtitleRemovalNamesTheUrlTheRequesterSaw()
        {
            object[] bag = Viewer();
            C2Bag.I(bag)[AsoK.I_ADDED_BY] = Me;
            bag[AsoK.BAG_SUB_URL] = new[] { C2Bag.Url("https://example.com/a.srt"), C2Bag.Url("https://example.com/b.srt") };
            bag[AsoK.BAG_SUB_LANG] = new[] { "en", "ja" };
            bag[AsoK.BAG_SUB_BY] = new[] { Me, Me };
            int[] remove = C2Bag.Ints(0, 1, 0);
            Assert.Greater(AsoRequests.PostRequest(bag, AsoK.REQ_REMOVE_SUBTITLE, remove, C2Bag.Doubles(), C2Bag.Objects()), 0);
            Assert.AreEqual(new[] { Media, 1, AsoUrl.Hash("https://example.com/b.srt") }, new[] { remove[0], remove[1], remove[2] });
        }

        [Test]
        public void PostRequest_ALocalRefusalIsInstantAndUsesTheLocalPlayersFacts()
        {
            object[] bag = Viewer();
            C2Bag.I(bag)[AsoK.I_FLAGS] |= AsoK.F_LOCKED;
            Assert.AreEqual(-1, AsoRequests.PostRequest(bag, AsoK.REQ_SEEK, C2Bag.Ints(), C2Bag.Doubles(5.0), C2Bag.Objects()));
            Assert.AreEqual(AsoK.RES_LOCKED, C2Bag.I(bag)[AsoK.I_LAST_REFUSAL]);
            Assert.AreEqual(0, AsoInbox.Count(bag));
            Assert.AreEqual(0, C2Bag.I(bag)[AsoK.I_REQ_COUNTER], "a refused request uses no id");

            C2Bag.SetRs(bag, Me, AsoK.RS_FLAGS, AsoK.RF_MASTER);
            Assert.AreEqual(1, AsoRequests.PostRequest(bag, AsoK.REQ_SEEK, C2Bag.Ints(), C2Bag.Doubles(5.0), C2Bag.Objects()));
            Assert.AreEqual(-1, AsoRequests.PostRequest(bag, AsoK.REQ_SEEK, C2Bag.Ints(), C2Bag.Doubles(double.NaN), C2Bag.Objects()));
            Assert.AreEqual(AsoK.RES_INVALID, C2Bag.I(bag)[AsoK.I_LAST_REFUSAL]);
        }

        [Test]
        public void PostRequest_AFullPendingTableIsBusy()
        {
            object[] bag = Viewer();
            for (int i = 0; i < AsoK.PENDING_CAP; i++) Assert.Greater(Seek(bag, i), 0);
            Assert.AreEqual(AsoK.PENDING_CAP, Pending(bag));
            Assert.AreEqual(-1, AsoRequests.PostRequest(bag, AsoK.REQ_SEEK, C2Bag.Ints(), C2Bag.Doubles(5.0), C2Bag.Objects()));
            Assert.AreEqual(AsoK.RES_BUSY, C2Bag.I(bag)[AsoK.I_LAST_REFUSAL]);
            Assert.AreEqual(AsoK.PENDING_CAP, C2Bag.I(bag)[AsoK.I_REQ_COUNTER]);
        }

        [Test]
        public void PostRequest_KeepsTheReservedInboxSlotsFree()
        {
            object[] bag = Viewer();
            int open = AsoK.INBOX_CAP - AsoK.INBOX_RESERVE;
            for (int i = 0; i < open; i++) Assert.IsTrue(AsoInbox.Post(bag, AsoK.EV_NET_BEAT, C2Bag.Ints(), C2Bag.Doubles(), C2Bag.Objects(), false));
            Assert.AreEqual(-1, AsoRequests.PostRequest(bag, AsoK.REQ_SEEK, C2Bag.Ints(), C2Bag.Doubles(5.0), C2Bag.Objects()));
            Assert.AreEqual(AsoK.RES_BUSY, C2Bag.I(bag)[AsoK.I_LAST_REFUSAL]);
            Assert.AreEqual(open, AsoInbox.Count(bag));
        }

        [Test]
        public void OnLocalRequest_StoresTheRequestAndSendsItToTheOwner()
        {
            object[] bag = Viewer();
            int reqId = Seek(bag, 12.5);
            Assert.AreEqual(1, Pending(bag));
            Assert.AreEqual(new[] { 0, 0, 0 }, C2Bag.Single(bag, AsoK.CMD_SEND_REQUEST), "slot 0, unconditional");
            Assert.AreEqual(reqId, P(bag, 0, AsoK.P_REQ_ID));
            Assert.AreEqual(AsoK.REQ_SEEK, P(bag, 0, AsoK.P_KIND));
            Assert.AreEqual(AsoK.P_WAIT_ACK, P(bag, 0, AsoK.P_STATE));
            Assert.AreEqual(1, P(bag, 0, AsoK.P_TRIES));
            Assert.AreEqual(Media, P(bag, 0, AsoK.P_ARG + 2));
            Assert.AreEqual(Disc, P(bag, 0, AsoK.P_ARG + 3));
            Assert.AreEqual(12.5, PD(bag, 0, AsoK.PD_ARG));
            Assert.AreEqual(AsoK.DEF_ACK_TIMEOUT, PD(bag, 0, AsoK.PD_WAIT));
            Assert.AreEqual(C2Bag.Local, PD(bag, 0, AsoK.PD_FIRST_SENT));
            Assert.AreEqual(0, C2Bag.D(bag)[AsoK.D_ANCHOR_MEDIA], "the requester never applies its own action");
        }

        [Test]
        public void OnLocalRequest_WithoutAFreeSlotReportsBusy()
        {
            object[] bag = Viewer();
            for (int i = 0; i < AsoK.PENDING_CAP; i++) Seek(bag, i);
            C2Bag.ClearCommands(bag);
            AsoRequests.OnLocalRequest(bag, C2Bag.Ints(AsoK.REQ_SEEK, 99, Media, Disc), C2Bag.Doubles(1.0), C2Bag.Objects());
            Assert.AreEqual(new[] { 99, AsoK.RES_BUSY, 0 }, C2Bag.Single(bag, AsoK.CMD_REQUEST_RESULT));
            Assert.AreEqual(AsoK.PENDING_CAP, Pending(bag));
        }

        [Test]
        public void OnAck_TheOwnersAnswerCompletesTheRequestWithItsResult()
        {
            object[] bag = Viewer();
            int reqId = Seek(bag, 12.5);
            C2Bag.ClearCommands(bag);
            AsoRequests.OnAck(bag, Owner, reqId, AsoK.RES_STALE);
            Assert.AreEqual(new[] { reqId, AsoK.RES_STALE, 1 }, C2Bag.Single(bag, AsoK.CMD_REQUEST_RESULT));
            Assert.AreEqual(0, Pending(bag));
            Assert.AreEqual(0, P(bag, 0, AsoK.P_REQ_ID));
            Assert.AreEqual(1, C2Bag.I(bag)[AsoK.I_HEARD_OTHERS]);
            Assert.AreEqual(C2Bag.Local, C2Bag.D(bag)[AsoK.D_LAST_OWNER_SIGNAL], "an answer from the owner is a sign of life");

            AsoRequests.OnAck(bag, Owner, reqId, AsoK.RES_OK);
            Assert.AreEqual(1, Results(bag).Count, "exactly one result per request");
        }

        [Test]
        public void OnAck_OnlyTheOwnersAnswerCompletesARequest()
        {
            object[] bag = Viewer();
            int reqId = Seek(bag, 12.5);
            C2Bag.ClearCommands(bag);
            AsoRequests.OnAck(bag, Other, reqId, AsoK.RES_OK);
            Assert.AreEqual(0, Results(bag).Count);
            Assert.AreEqual(1, Pending(bag));
            Assert.AreEqual(AsoK.NO_TIME, C2Bag.D(bag)[AsoK.D_LAST_OWNER_SIGNAL]);
            Assert.AreEqual(1, C2Bag.I(bag)[AsoK.I_HEARD_OTHERS]);
        }

        [TestCase(0)]
        [TestCase(-3)]
        [TestCase(4711)]
        public void OnAck_AnAnswerThatMatchesNoRequestChangesNoRequest(int reqId)
        {
            object[] bag = Viewer();
            Seek(bag, 12.5);
            C2Bag.ClearCommands(bag);
            AsoRequests.OnAck(bag, Other, reqId, AsoK.RES_NOT_OWNER);
            AsoRequests.OnAck(bag, Owner, reqId, AsoK.RES_OK);
            Assert.AreEqual(0, Results(bag).Count);
            Assert.AreEqual(1, Pending(bag));
            Assert.AreEqual(0, P(bag, 0, AsoK.P_NOT_OWNER));
            Assert.AreEqual(1, C2Bag.I(bag)[AsoK.I_HEARD_OTHERS], "reqId 0 is a viewer's 'you are not the owner I see'");
        }

        [Test]
        public void Retries_ARequestIsResentTwiceAndEndsAsATimeout()
        {
            object[] bag = Viewer();
            int reqId = Seek(bag, 12.5);
            int sends = 0;
            int results = 0;
            int takes = 0;
            double waited = 0.0;
            while (waited < AsoK.DEF_REQ_EXPIRY + 1.0)
            {
                Tick(bag, 0.5);
                waited += 0.5;
                if (Sends(bag).Count > 0)
                {
                    sends += Sends(bag).Count;
                    Assert.AreEqual(1, Sends(bag)[0][1], "a resend goes out only if the earlier copy has left");
                    Assert.AreEqual(sends, waited > 5.0 ? 2 : 1);
                }
                takes += C2Bag.Commands(bag, AsoK.CMD_TAKE_OWNERSHIP).Count;
                if (Results(bag).Count == 0) continue;
                results++;
                Assert.AreEqual(new[] { reqId, AsoK.RES_TIMEOUT, 3 }, Results(bag)[0]);
                Assert.AreEqual(AsoK.DEF_REQ_EXPIRY + 0.5, waited, 1e-6, "within REQ_EXPIRY plus one tick");
            }
            Assert.AreEqual(AsoK.DEF_REQ_RETRIES, sends);
            Assert.AreEqual(1, results);
            Assert.AreEqual(0, takes, "a missing answer never makes the requester take ownership");
            Assert.AreEqual(0, Pending(bag));
            Assert.AreEqual(0.0, C2Bag.D(bag)[AsoK.D_ANCHOR_MEDIA]);
        }

        [Test]
        public void Retries_NothingIsResentBeforeAckTimeout()
        {
            object[] bag = Viewer();
            Seek(bag, 12.5);
            Tick(bag, AsoK.DEF_ACK_TIMEOUT - 0.1);
            Assert.AreEqual(0, Sends(bag).Count);
            Tick(bag, 0.2);
            Assert.AreEqual(1, Sends(bag).Count);
            Assert.AreEqual(2, P(bag, 0, AsoK.P_TRIES));
        }

        [Test]
        public void NotOwnerDoesNotUseUpATryAndIsRetriedAfterHalfOneThenTwoSeconds()
        {
            object[] bag = Viewer();
            int reqId = Seek(bag, 12.5);
            double[] waits = { 0.5, 1.0, 2.0, 2.0, 2.0 };
            foreach (double wait in waits)
            {
                AsoRequests.OnAck(bag, Owner, reqId, AsoK.RES_NOT_OWNER);
                Assert.AreEqual(1, P(bag, 0, AsoK.P_NOT_OWNER));
                Assert.AreEqual(wait, PD(bag, 0, AsoK.PD_WAIT));
                Tick(bag, wait - 0.05);
                Assert.AreEqual(0, Sends(bag).Count);
                Tick(bag, 0.1);
                Assert.AreEqual(new[] { 0, 0, 0 }, C2Bag.Single(bag, AsoK.CMD_SEND_REQUEST));
            }
            Assert.AreEqual(1, P(bag, 0, AsoK.P_TRIES));
            Assert.AreEqual(1, Pending(bag));

            AsoRequests.OnAck(bag, Owner, reqId, AsoK.RES_OK);
            Assert.AreEqual(new[] { reqId, AsoK.RES_OK, 1 }, C2Bag.Single(bag, AsoK.CMD_REQUEST_RESULT));
        }

        [Test]
        public void NotOwnerFromAPlayerWhoIsNotTheOwnerAlsoBacksOff()
        {
            object[] bag = Viewer();
            int reqId = Seek(bag, 12.5);
            AsoRequests.OnAck(bag, Other, reqId, AsoK.RES_NOT_OWNER);
            Assert.AreEqual(1, P(bag, 0, AsoK.P_NOT_OWNER), "the ownership view of this client was stale when it sent");
            Assert.AreEqual(1, Pending(bag));
        }

        [Test]
        public void OnSendDeferred_TheTryIsGivenBackAndAtMostTwoResendsAreDeferred()
        {
            object[] bag = Viewer();
            Seek(bag, 12.5);
            for (int deferral = 1; deferral <= 2; deferral++)
            {
                Tick(bag, AsoK.DEF_ACK_TIMEOUT + 0.1);
                Assert.AreEqual(new[] { 0, 1, 0 }, C2Bag.Single(bag, AsoK.CMD_SEND_REQUEST));
                Assert.AreEqual(2, P(bag, 0, AsoK.P_TRIES));
                // The shell found the earlier copy still queued and held the resend back.
                AsoRequests.OnSendDeferred(bag, 0);
                Assert.AreEqual(1, P(bag, 0, AsoK.P_TRIES));
                Assert.AreEqual(deferral, P(bag, 0, AsoK.P_DEFERRALS));
            }
            Tick(bag, AsoK.DEF_ACK_TIMEOUT + 0.1);
            Assert.AreEqual(new[] { 0, 0, 0 }, C2Bag.Single(bag, AsoK.CMD_SEND_REQUEST), "the third resend is unconditional: a busy world cannot block it");
        }

        [TestCase(-1)]
        [TestCase(AsoK.PENDING_CAP)]
        [TestCase(3)]
        public void ASlotThatHoldsNoRequestIsIgnored(int slot)
        {
            object[] bag = Viewer();
            Seek(bag, 12.5);
            C2Bag.ClearCommands(bag);
            AsoRequests.OnSendDeferred(bag, slot);
            Assert.IsFalse(AsoRequests.Send(bag, slot, false));
            Assert.IsFalse(AsoRequests.ConfirmedByState(bag, slot));
            Assert.AreEqual(0, C2Bag.I(bag)[AsoK.I_CMD_COUNT]);
            Assert.AreEqual(1, P(bag, 0, AsoK.P_TRIES));
        }

        [Test]
        public void AnEnqueueStaysPendingUntilTheEntryIsVisibleInTheState()
        {
            object[] bag = Viewer();
            int reqId = EnqueueRequest(bag);
            int id = P(bag, 0, AsoK.P_ARG + 2);
            C2Bag.ClearCommands(bag);

            AsoRequests.OnAck(bag, Owner, reqId, AsoK.RES_OK);
            Assert.AreEqual(0, Results(bag).Count, "the acknowledgement only stops the resend timer");
            Assert.AreEqual(AsoK.P_WAIT_STATE, P(bag, 0, AsoK.P_STATE));
            Assert.AreEqual(AsoK.DEF_CONFIRM_WAIT, PD(bag, 0, AsoK.PD_WAIT));
            Assert.IsFalse(AsoRequests.ConfirmedByState(bag, 0));

            Tick(bag, 1.0);
            Assert.AreEqual(0, Results(bag).Count);

            // The queue serialisation arrives.
            AsoQueue.Enqueue(bag, id, C2Bag.Url(Video), VRCUrl.Empty, "t", Me, 0, VRCUrl.Empty, "");
            Assert.IsTrue(AsoRequests.ConfirmedByState(bag, 0));
            Tick(bag, 0.5);
            Assert.AreEqual(new[] { reqId, AsoK.RES_OK, 1 }, C2Bag.Single(bag, AsoK.CMD_REQUEST_RESULT));
            Assert.AreEqual(0, Pending(bag));
        }

        [Test]
        public void AnEnqueueWhoseAnswerWasLostCompletesFromTheStateAndNotAsATimeout()
        {
            object[] bag = Viewer();
            int reqId = EnqueueRequest(bag);
            int id = P(bag, 0, AsoK.P_ARG + 2);
            C2Bag.Pass(bag, AsoK.DEF_REQ_EXPIRY + 5.0);
            AsoQueue.Enqueue(bag, id, C2Bag.Url(Video), VRCUrl.Empty, "t", Me, 0, VRCUrl.Empty, "");
            Tick(bag, 0.5);
            Assert.AreEqual(AsoK.RES_OK, C2Bag.Single(bag, AsoK.CMD_REQUEST_RESULT)[1], "the user is not led to add the entry a second time");
            Assert.AreEqual(reqId, Results(bag)[0][0]);
        }

        [Test]
        public void AnEnqueueIsConfirmedWhenItsEntryIsTheCurrentMediaOrInTheHistory()
        {
            object[] bag = Viewer();
            EnqueueRequest(bag);
            int id = P(bag, 0, AsoK.P_ARG + 2);
            C2Bag.I(bag)[AsoK.I_ENTRY_ID] = id;
            Assert.IsTrue(AsoRequests.ConfirmedByState(bag, 0), "an enqueue into an idle player starts playing at once");
            C2Bag.I(bag)[AsoK.I_AUTH_SEQ] = 554;
            Assert.IsFalse(AsoRequests.ConfirmedByState(bag, 0), "a core of an older epoch does not count");
            C2Bag.I(bag)[AsoK.I_AUTH_SEQ] = 555;

            C2Bag.Playing(bag, Media, 600.0, 30.0);
            AsoQueue.PushHistory(bag, false);
            C2Bag.I(bag)[AsoK.I_ENTRY_ID] = 0;
            Assert.IsTrue(AsoRequests.ConfirmedByState(bag, 0), "it played and was left");
            C2Bag.I(bag)[AsoK.I_HAUTH_ID] = Other;
            Assert.IsFalse(AsoRequests.ConfirmedByState(bag, 0));
        }

        [Test]
        public void AnEnqueueAcknowledgedByAnAuthorityThatLeftIsSentToTheNextOne()
        {
            object[] bag = Viewer();
            int[] bi = C2Bag.I(bag);
            int reqId = EnqueueRequest(bag);
            int id = P(bag, 0, AsoK.P_ARG + 2);
            AsoRequests.OnAck(bag, Owner, reqId, AsoK.RES_OK);
            // The old authority's queue, with the entry, did arrive here. The new authority never received it.
            AsoQueue.Enqueue(bag, id, C2Bag.Url(Video), VRCUrl.Empty, "t", Me, 0, VRCUrl.Empty, "");

            bi[AsoK.I_OWNER_ID] = Other;
            bi[AsoK.I_KNOWN_AUTH_ID] = Other;
            bi[AsoK.I_KNOWN_AUTH_SEQ] = 777;
            AsoRequests.OnEpochChanged(bag);

            Assert.IsFalse(AsoRequests.ConfirmedByState(bag, 0), "a queue written by the previous authority proves nothing about the new one");
            Assert.AreEqual(AsoK.P_WAIT_ACK, P(bag, 0, AsoK.P_STATE));
            Assert.AreEqual(1, P(bag, 0, AsoK.P_TRIES));
            Assert.AreEqual(0, P(bag, 0, AsoK.P_NOT_OWNER));
            Assert.GreaterOrEqual(PD(bag, 0, AsoK.PD_WAIT), 0.5);
            Assert.LessOrEqual(PD(bag, 0, AsoK.PD_WAIT), 1.0);

            Tick(bag, 1.01);
            Assert.AreEqual(1, Sends(bag).Count, "the request is re-armed on the epoch change");
            Assert.AreEqual(0, Results(bag).Count);

            // The new authority applies it (the entry id makes that idempotent) and its queue arrives.
            AsoRequests.OnAck(bag, Other, reqId, AsoK.RES_DUPLICATE);
            Assert.AreEqual(AsoK.P_WAIT_STATE, P(bag, 0, AsoK.P_STATE));
            bi[AsoK.I_QAUTH_ID] = Other;
            Tick(bag, 0.5);
            Assert.AreEqual(new[] { reqId, AsoK.RES_OK, 2 }, C2Bag.Single(bag, AsoK.CMD_REQUEST_RESULT));
        }

        [Test]
        public void AnAcknowledgedEnqueueThatDoesNotShowUpIsSentAgainAndTheQueueIsAskedFor()
        {
            object[] bag = Viewer();
            int reqId = EnqueueRequest(bag);
            AsoRequests.OnAck(bag, Owner, reqId, AsoK.RES_OK);
            Tick(bag, AsoK.DEF_CONFIRM_WAIT - 0.1);
            Assert.AreEqual(0, C2Bag.I(bag)[AsoK.I_CMD_COUNT]);
            Tick(bag, 0.2);
            Assert.AreEqual(new[] { 0, 0, 0 }, C2Bag.Single(bag, AsoK.CMD_SEND_REQUEST));
            Assert.AreEqual(AsoK.SYNC_QUEUE, C2Bag.Single(bag, AsoK.CMD_SEND_SYNC_PLEASE)[0]);
            Assert.AreEqual(AsoK.P_WAIT_STATE, P(bag, 0, AsoK.P_STATE));
            Tick(bag, 1.0);
            Assert.AreEqual(0, C2Bag.I(bag)[AsoK.I_CMD_COUNT]);
        }

        [Test]
        public void ARefusedEnqueueCompletesWithItsRefusal()
        {
            object[] bag = Viewer();
            int reqId = EnqueueRequest(bag);
            C2Bag.ClearCommands(bag);
            AsoRequests.OnAck(bag, Owner, reqId, AsoK.RES_QUEUE_FULL);
            Assert.AreEqual(new[] { reqId, AsoK.RES_QUEUE_FULL, 1 }, C2Bag.Single(bag, AsoK.CMD_REQUEST_RESULT));
        }

        [Test]
        public void AQueueRemovalIsConfirmedByAnOkAnswerAndTheEntryBeingGone()
        {
            object[] bag = Viewer();
            int id = C2Bag.UserEntryId(Me, 7);
            AsoQueue.Enqueue(bag, id, C2Bag.Url(Video), VRCUrl.Empty, "t", Me, 0, VRCUrl.Empty, "");
            int reqId = Request(bag, AsoK.REQ_QUEUE_REMOVE, C2Bag.Ints(id));
            Assert.Greater(reqId, 0);
            Assert.IsFalse(AsoRequests.ConfirmedByState(bag, 0));

            AsoQueue.Remove(bag, id);
            Assert.IsFalse(AsoRequests.ConfirmedByState(bag, 0), "absent, but no answer yet: someone else may have removed it");
            C2Bag.ClearCommands(bag);
            AsoRequests.OnAck(bag, Owner, reqId, AsoK.RES_OK);
            Assert.AreEqual(0, Results(bag).Count);
            Assert.IsTrue(AsoRequests.ConfirmedByState(bag, 0));
            Tick(bag, 0.5);
            Assert.AreEqual(new[] { reqId, AsoK.RES_OK, 1 }, C2Bag.Single(bag, AsoK.CMD_REQUEST_RESULT));
        }

        [Test]
        public void AQueueRemovalOfAnEntryThatIsGoneCompletesAsStale()
        {
            object[] bag = Viewer();
            int reqId = Request(bag, AsoK.REQ_QUEUE_REMOVE, C2Bag.Ints(C2Bag.UserEntryId(Me, 7)));
            C2Bag.ClearCommands(bag);
            AsoRequests.OnAck(bag, Owner, reqId, AsoK.RES_STALE);
            Assert.AreEqual(new[] { reqId, AsoK.RES_STALE, 1 }, C2Bag.Single(bag, AsoK.CMD_REQUEST_RESULT));
        }

        [Test]
        public void ADuplicateAnswerToAResentSubtitleAddIsSuccess()
        {
            object[] bag = Viewer();
            C2Bag.I(bag)[AsoK.I_ADDED_BY] = Me;
            int reqId = Request(bag, AsoK.REQ_ADD_SUBTITLE, C2Bag.Ints(), null, C2Bag.Objects(C2Bag.Url("https://example.com/a.srt"), "en"));
            Assert.Greater(reqId, 0);
            C2Bag.ClearCommands(bag);
            AsoRequests.OnAck(bag, Owner, reqId, AsoK.RES_DUPLICATE);
            Assert.AreEqual(new[] { reqId, AsoK.RES_OK, 1 }, C2Bag.Single(bag, AsoK.CMD_REQUEST_RESULT), "the track is there, which is what was asked");
        }

        [Test]
        public void OnEpochChanged_RearmsEveryPendingRequest()
        {
            object[] bag = Viewer();
            Seek(bag, 1.0);
            Seek(bag, 2.0);
            Tick(bag, AsoK.DEF_ACK_TIMEOUT + 0.1);
            Tick(bag, AsoK.DEF_ACK_TIMEOUT + 0.1);
            Assert.AreEqual(3, P(bag, 0, AsoK.P_TRIES));
            AsoRequests.OnAck(bag, Owner, P(bag, 1, AsoK.P_REQ_ID), AsoK.RES_NOT_OWNER);

            AsoRequests.OnEpochChanged(bag);

            double now = C2Bag.D(bag)[AsoK.D_NOW_LOCAL];
            for (int slot = 0; slot < 2; slot++)
            {
                Assert.AreEqual(1, P(bag, slot, AsoK.P_TRIES));
                Assert.AreEqual(0, P(bag, slot, AsoK.P_NOT_OWNER));
                Assert.AreEqual(AsoK.P_WAIT_ACK, P(bag, slot, AsoK.P_STATE));
                Assert.AreEqual(now, PD(bag, slot, AsoK.PD_SENT));
                Assert.GreaterOrEqual(PD(bag, slot, AsoK.PD_WAIT), 0.5);
                Assert.Less(PD(bag, slot, AsoK.PD_WAIT), 1.0);
            }
            Assert.AreEqual(0, P(bag, 2, AsoK.P_TRIES), "an empty slot is left alone");
            Tick(bag, 1.01);
            Assert.AreEqual(2, Sends(bag).Count);
        }

        [Test]
        public void TheActingOwnersRequestIsHandledLocallyAndPutsNothingOnTheWire()
        {
            object[] bag = Acting();
            int reqId = Seek(bag, 100.0);
            Assert.AreEqual(100.0, C2Bag.D(bag)[AsoK.D_ANCHOR_MEDIA]);
            Assert.AreEqual(new[] { reqId, AsoK.RES_OK, 1 }, C2Bag.Single(bag, AsoK.CMD_REQUEST_RESULT));
            Assert.AreEqual(0, Sends(bag).Count);
            Assert.AreEqual(0, C2Bag.Commands(bag, AsoK.CMD_SEND_ACK).Count);
            Assert.AreEqual(0, Pending(bag));
        }

        [Test]
        public void TheActingOwnersRequestIsRefusedLikeAnyoneElses()
        {
            object[] bag = Acting();
            // Locked after the requester side let the request through: the authority's check is the one that decides.
            int reqId = AsoRequests.PostRequest(bag, AsoK.REQ_SEEK, C2Bag.Ints(), C2Bag.Doubles(100.0), C2Bag.Objects());
            C2Bag.I(bag)[AsoK.I_FLAGS] |= AsoK.F_LOCKED;
            int[] argI = new int[AsoK.ARG_I];
            double[] argD = new double[AsoK.ARG_D];
            object[] argO = new object[AsoK.ARG_O];
            AsoInbox.Take(bag, argI, argD, argO);
            AsoRequests.OnLocalRequest(bag, argI, argD, argO);
            Assert.AreEqual(new[] { reqId, AsoK.RES_LOCKED, 1 }, C2Bag.Single(bag, AsoK.CMD_REQUEST_RESULT));
            Assert.AreEqual(0.0, C2Bag.D(bag)[AsoK.D_ANCHOR_MEDIA]);
        }

        [Test]
        public void TheActingOwnersEnqueueCompletesFromItsOwnStateOnceThatWentOut()
        {
            object[] bag = Acting();
            int reqId = EnqueueRequest(bag);
            Assert.AreEqual(1, C2Bag.QueueIds(bag).Length);
            Assert.AreEqual(AsoK.P_WAIT_STATE, P(bag, 0, AsoK.P_STATE));
            Tick(bag, 0.5);
            Assert.AreEqual(0, Results(bag).Count, "the queue has not been serialised");

            AsoAuthority.Flush(bag);
            Assert.AreEqual(1, C2Bag.Commands(bag, AsoK.CMD_SERIALIZE_QUEUE).Count);
            AsoAuthority.OnPostSerialize(bag, AsoK.SYNC_QUEUE, true, 100);
            Tick(bag, 0.5);
            Assert.AreEqual(0, Results(bag).Count, "a taker of the ownership may not have received it yet");

            Tick(bag, C2Bag.CfgD(bag)[AsoK.CD_CLAIM_CONFIRM]);
            Assert.AreEqual(new[] { reqId, AsoK.RES_OK, 1 }, C2Bag.Single(bag, AsoK.CMD_REQUEST_RESULT));
        }

        [Test]
        public void TheOwnersEnqueueIsNotConfirmedInItsOwnStepByTheQueueThatWentOutBefore()
        {
            object[] bag = Acting();
            AsoAuthority.TouchQueue(bag);
            AsoAuthority.Flush(bag);
            AsoAuthority.OnPostSerialize(bag, AsoK.SYNC_QUEUE, true, 100);
            Tick(bag, 10.0);
            EnqueueRequest(bag);
            Tick(bag, 0.0);
            Assert.AreEqual(0, Results(bag).Count);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TheOwnersEnqueueIsConfirmedByTheFirstQueueThatWentOutWithIt(bool success)
        {
            object[] bag = Acting();
            int reqId = EnqueueRequest(bag);
            AsoAuthority.Flush(bag);
            AsoAuthority.OnPostSerialize(bag, AsoK.SYNC_QUEUE, success, 100);
            Tick(bag, 0.6);
            // The queue changes again before CLAIM_CONFIRM has passed: the newest write never has the time to settle.
            AsoAuthority.TouchQueue(bag);
            AsoAuthority.FinishWrites(bag);
            Tick(bag, 0.6);
            if (success) Assert.AreEqual(new[] { reqId, AsoK.RES_OK, 1 }, C2Bag.Single(bag, AsoK.CMD_REQUEST_RESULT));
            else Assert.AreEqual(0, Results(bag).Count, "that write reached nobody");
        }

        [Test]
        public void AnEnqueueOfAnAuthorityThatLostTheOwnershipIsNotConfirmedByItsOwnQueue()
        {
            object[] bag = Acting();
            int reqId = EnqueueRequest(bag);
            AsoAuthority.Flush(bag);
            AsoAuthority.OnPostSerialize(bag, AsoK.SYNC_QUEUE, true, 100);
            int[] bi = C2Bag.I(bag);
            bi[AsoK.I_ROLE] = AsoK.R_VIEWER;
            bi[AsoK.I_OWNER_ID] = Other;

            Tick(bag, 2.0);
            Assert.AreEqual(0, Results(bag).Count, "the serialisation may have left after the ownership did");
            Assert.AreEqual(1, Pending(bag));

            bi[AsoK.I_KNOWN_AUTH_ID] = Other;
            bi[AsoK.I_KNOWN_AUTH_SEQ] = 77;
            AsoRequests.OnEpochChanged(bag);
            Tick(bag, 1.1);
            Assert.AreEqual(1, Sends(bag).Count, "the next authority gets the request");
            Assert.AreEqual(reqId, P(bag, 0, AsoK.P_REQ_ID));
        }

        [TestCase(AsoK.R_CLAIM, 1, TestName = "ARequestByTheOwnerDuringTheClaimSecondWaitsAndIsThenHandledLocally")]
        [TestCase(AsoK.R_PASSIVE, 1, TestName = "ARequestByTheOwnerDuringAWakeHoldWaitsAndIsThenHandledLocally")]
        [TestCase(AsoK.R_AUTHORITY, 0, TestName = "ARequestByAnUnconfirmedOwnerWaitsAndIsThenHandledLocally")]
        public void OwnerNotActing(int role, int confirmed)
        {
            object[] bag = Acting();
            int[] bi = C2Bag.I(bag);
            bi[AsoK.I_ROLE] = role;
            bi[AsoK.I_CONFIRMED] = confirmed;
            C2Bag.D(bag)[AsoK.D_UNCONFIRMED_SINCE] = C2Bag.Local;

            int reqId = Seek(bag, 100.0);
            Assert.AreEqual(0, C2Bag.I(bag)[AsoK.I_CMD_COUNT], "nothing goes on the wire and nothing is lost");
            Assert.AreEqual(1, Pending(bag));
            Assert.AreEqual(1, P(bag, 0, AsoK.P_NOT_OWNER));
            Assert.AreEqual(0.5, PD(bag, 0, AsoK.PD_WAIT));

            // A six-second hold: the request waits with the backoff of a NOT_OWNER answer and uses no try.
            double held = 0.0;
            while (held < 6.0)
            {
                Tick(bag, 0.5);
                held += 0.5;
                Assert.AreEqual(0, C2Bag.I(bag)[AsoK.I_CMD_COUNT]);
            }
            Assert.AreEqual(1, P(bag, 0, AsoK.P_TRIES));
            Assert.AreEqual(2.0, PD(bag, 0, AsoK.PD_WAIT));
            Assert.AreEqual(0.0, C2Bag.D(bag)[AsoK.D_ANCHOR_MEDIA]);

            // It starts acting: BecomeAuthority or ResumeAuthority re-arms the requests, the confirmation sends them.
            bi[AsoK.I_ROLE] = AsoK.R_AUTHORITY;
            AsoRequests.OnEpochChanged(bag);
            bi[AsoK.I_CONFIRMED] = 1;
            C2Bag.ClearCommands(bag);
            Assert.IsTrue(AsoRequests.Send(bag, 0, false));
            Assert.AreEqual(new[] { reqId, AsoK.RES_OK, 1 }, C2Bag.Single(bag, AsoK.CMD_REQUEST_RESULT));
            Assert.AreEqual(100.0, C2Bag.D(bag)[AsoK.D_ANCHOR_MEDIA]);
            Assert.AreEqual(0, Pending(bag));
        }

        [Test]
        public void AnOwnerThatNeverActsReportsATimeoutAndSendsNothing()
        {
            object[] bag = Acting();
            C2Bag.I(bag)[AsoK.I_ROLE] = AsoK.R_PASSIVE;
            int reqId = Seek(bag, 100.0);
            int results = 0;
            for (double waited = 0.0; waited < AsoK.DEF_REQ_EXPIRY + 2.0; waited += 0.5)
            {
                Tick(bag, 0.5);
                Assert.AreEqual(0, Sends(bag).Count);
                if (Results(bag).Count == 0) continue;
                results++;
                Assert.AreEqual(new[] { reqId, AsoK.RES_TIMEOUT, 1 }, Results(bag)[0]);
            }
            Assert.AreEqual(1, results);
        }

        [Test]
        public void ARequestWaitingOnTheOwnerIsHandledByTheTickOnceItActs()
        {
            object[] bag = Acting();
            C2Bag.I(bag)[AsoK.I_ROLE] = AsoK.R_CLAIM;
            int reqId = Seek(bag, 100.0);
            C2Bag.I(bag)[AsoK.I_ROLE] = AsoK.R_AUTHORITY;
            Tick(bag, 0.4);
            Assert.AreEqual(0, Results(bag).Count);
            Tick(bag, 0.2);
            Assert.AreEqual(new[] { reqId, AsoK.RES_OK, 1 }, C2Bag.Single(bag, AsoK.CMD_REQUEST_RESULT));
        }

        [Test]
        public void EveryRequestEndsWithExactlyOneResult()
        {
            object[] bag = Viewer();
            int first = Seek(bag, 1.0);
            int second = Seek(bag, 2.0);
            int third = Seek(bag, 3.0);
            C2Bag.ClearCommands(bag);
            AsoRequests.OnAck(bag, Owner, second, AsoK.RES_OK);
            AsoRequests.OnAck(bag, Owner, second, AsoK.RES_OK);
            AsoRequests.OnAck(bag, Owner, first, AsoK.RES_RATE_LIMITED);
            C2Bag.Pass(bag, AsoK.DEF_REQ_EXPIRY + 1.0);
            AsoRequests.Retries(bag);
            AsoRequests.Retries(bag);
            List<int[]> results = Results(bag);
            Assert.AreEqual(3, results.Count);
            Assert.AreEqual(new[] { second, AsoK.RES_OK, 1 }, results[0]);
            Assert.AreEqual(new[] { first, AsoK.RES_RATE_LIMITED, 1 }, results[1]);
            Assert.AreEqual(new[] { third, AsoK.RES_TIMEOUT, 1 }, results[2]);
            Assert.AreEqual(0, Pending(bag));

            Assert.Greater(Seek(bag, 4.0), third, "a freed slot is used again with a new id");
            Assert.AreEqual(1, Pending(bag));
        }
    }
}
