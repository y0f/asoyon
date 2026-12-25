using System.Collections.Generic;
using Asoyon.Core;
using NUnit.Framework;
using VRC.SDKBase;

namespace Asoyon.Tests
{
    public class AsoAuthorityHandleTests
    {
        private const int Me = C2Bag.Me;
        private const int A = 6;
        private const int B = 7;
        private const int Media = 77;
        private const int Disc = 9001;
        private const string Video = "https://example.com/video.mp4";

        private static object[] Instance()
        {
            object[] bag = C2Bag.New();
            C2Bag.Roster(bag, Me, A, B);
            C2Bag.Authority(bag);
            C2Bag.Playing(bag, Media, 600.0, 30.0);
            return bag;
        }

        private static void Seek(object[] bag, int caller, int reqId, double seconds, int expectDisc = Disc, int flags = 0)
        {
            AsoAuthority.Handle(bag, caller, flags, AsoK.REQ_SEEK, reqId, C2Bag.Ints(Media, expectDisc), C2Bag.Doubles(seconds), C2Bag.Objects());
        }

        private static int Apply(object[] bag, int kind, int[] ints, double[] doubles = null, object[] objects = null, int caller = A)
        {
            return AsoAuthority.Apply(bag, caller, kind, ints, doubles ?? C2Bag.Doubles(), objects ?? C2Bag.Objects());
        }

        private static double AnchorMedia(object[] bag) { return C2Bag.D(bag)[AsoK.D_ANCHOR_MEDIA]; }
        private static int DiscSeq(object[] bag) { return C2Bag.I(bag)[AsoK.I_DISC_SEQ]; }
        private static bool Touched(object[] bag) { return C2Bag.I(bag)[AsoK.I_CORE_CHANGED] != 0; }

        private static int Enqueue(object[] bag, int seq, int by, string url = Video)
        {
            int id = C2Bag.UserEntryId(by, seq);
            Assert.AreEqual(AsoK.RES_OK, AsoQueue.Enqueue(bag, id, C2Bag.Url(url), VRCUrl.Empty, "title " + seq, by, 0, VRCUrl.Empty, ""));
            return id;
        }

        [TestCase(AsoK.R_VIEWER)]
        [TestCase(AsoK.R_CLAIM)]
        [TestCase(AsoK.R_PASSIVE)]
        public void AClientThatIsNotActingAnswersNotOwnerAndAppliesNothing(int role)
        {
            object[] bag = Instance();
            C2Bag.I(bag)[AsoK.I_ROLE] = role;
            Seek(bag, A, 1, 100.0);
            Assert.AreEqual(new[] { A, 1, AsoK.RES_NOT_OWNER }, C2Bag.Single(bag, AsoK.CMD_SEND_ACK));
            Assert.AreEqual(0.0, AnchorMedia(bag));
            Assert.AreEqual(0, C2Bag.Rs(bag, A, AsoK.RS_REQ_HIGH), "a refusal by a non-authority is not remembered");
        }

        [Test]
        public void EveryRequestGetsAnAnswerAlsoARefusal()
        {
            object[] bag = Instance();
            C2Bag.I(bag)[AsoK.I_FLAGS] |= AsoK.F_LOCKED;
            Seek(bag, A, 1, 100.0);
            Assert.AreEqual(new[] { A, 1, AsoK.RES_LOCKED }, C2Bag.Single(bag, AsoK.CMD_SEND_ACK));
            Assert.AreEqual(0.0, AnchorMedia(bag));
            Assert.IsFalse(Touched(bag));
        }

        [Test]
        public void AnAcceptedRequestIsAppliedAndAcknowledged()
        {
            object[] bag = Instance();
            Seek(bag, A, 1, 100.0);
            Assert.AreEqual(new[] { A, 1, AsoK.RES_OK }, C2Bag.Single(bag, AsoK.CMD_SEND_ACK));
            Assert.AreEqual(100.0, AnchorMedia(bag));
            Assert.AreEqual(1, C2Bag.Rs(bag, A, AsoK.RS_REQ_HIGH));
            Assert.AreEqual(1, C2Bag.Rs(bag, A, AsoK.RS_REQ_LOW));
            Assert.AreEqual(0, C2Bag.I(bag)[AsoK.I_IN_HANDLE]);
            Assert.AreEqual(0, C2Bag.I(bag)[AsoK.I_REQ_COLD]);
        }

        [Test]
        public void AResendIsAnsweredAgainAndAppliedOnce()
        {
            object[] bag = Instance();
            Seek(bag, A, 1, 100.0);
            int disc = DiscSeq(bag);
            C2Bag.Pass(bag, 3.0);
            Seek(bag, A, 1, 100.0);
            Seek(bag, A, 1, 100.0);
            Assert.AreEqual(new List<int> { AsoK.RES_OK, AsoK.RES_OK, AsoK.RES_OK }, C2Bag.Acks(bag, A));
            Assert.AreEqual(disc, DiscSeq(bag), "a second seek would make everyone jump and hold again");
            Assert.AreEqual(C2Bag.Server, C2Bag.D(bag)[AsoK.D_ANCHOR_SERVER]);
        }

        [Test]
        public void AStoredRefusalIsRepeatedToAResend()
        {
            object[] bag = Instance();
            C2Bag.I(bag)[AsoK.I_FLAGS] |= AsoK.F_LOCKED;
            Seek(bag, A, 1, 100.0);
            C2Bag.I(bag)[AsoK.I_FLAGS] &= ~AsoK.F_LOCKED;
            Seek(bag, A, 1, 100.0);
            Assert.AreEqual(new List<int> { AsoK.RES_LOCKED, AsoK.RES_LOCKED }, C2Bag.Acks(bag, A));
            Assert.AreEqual(0.0, AnchorMedia(bag));
        }

        [Test]
        public void TheDedupeTableIsPerCaller()
        {
            object[] bag = Instance();
            Seek(bag, A, 1, 100.0);
            Seek(bag, B, 1, 200.0, DiscSeq(bag));
            Assert.AreEqual(200.0, AnchorMedia(bag));
            Assert.AreEqual(new List<int> { AsoK.RES_OK }, C2Bag.Acks(bag, B));
        }

        [Test]
        public void AResendThatFellOutOfTheRingIsStaleAndNeverAppliedASecondTime()
        {
            object[] bag = Instance();
            for (int reqId = 1; reqId <= AsoK.DEDUPE_RING + 1; reqId++) Seek(bag, A, reqId, 10.0 * reqId);
            Assert.AreEqual(90.0, AnchorMedia(bag));
            int disc = DiscSeq(bag);
            C2Bag.ClearCommands(bag);

            // Request 9 overwrote the slot that request 1 shared with it.
            Seek(bag, A, 1, 10.0);
            Assert.AreEqual(new[] { A, 1, AsoK.RES_STALE }, C2Bag.Single(bag, AsoK.CMD_SEND_ACK));
            Assert.AreEqual(90.0, AnchorMedia(bag));
            Assert.AreEqual(disc, DiscSeq(bag));

            C2Bag.ClearCommands(bag);
            Seek(bag, A, 2, 20.0);
            Assert.AreEqual(new[] { A, 2, AsoK.RES_OK }, C2Bag.Single(bag, AsoK.CMD_SEND_ACK), "request 2 is still in its slot");
            Assert.AreEqual(90.0, AnchorMedia(bag));
        }

        [Test]
        public void EightRequestsReorderedSoThatTheOldestArrivesLastAreEachAppliedOnce()
        {
            object[] bag = Instance();
            Seek(bag, A, 1, 5.0);
            for (int reqId = 3; reqId <= 9; reqId++) Seek(bag, A, reqId, 10.0 * reqId);
            int before = DiscSeq(bag);

            Seek(bag, A, 2, 20.0);
            Assert.AreEqual(20.0, AnchorMedia(bag));
            Assert.AreNotEqual(before, DiscSeq(bag));
            int applied = DiscSeq(bag);

            Seek(bag, A, 2, 20.0);
            Seek(bag, A, 9, 90.0);
            Assert.AreEqual(applied, DiscSeq(bag), "the resends are answered from the table");
            Assert.AreEqual(9, C2Bag.Rs(bag, A, AsoK.RS_REQ_HIGH));
            List<int> acks = C2Bag.Acks(bag, A);
            Assert.AreEqual(11, acks.Count);
            Assert.IsTrue(acks.TrueForAll(r => r == AsoK.RES_OK));
        }

        [Test]
        public void ASlotIsOnlyOverwrittenByARequestIdAtLeastOneRingHigher()
        {
            object[] bag = Instance();
            Seek(bag, A, 10, 100.0);
            Seek(bag, A, 18, 180.0);
            Assert.AreEqual(18, C2Bag.Rs(bag, A, AsoK.RS_REQ_ID + 18 % AsoK.DEDUPE_RING));
            int disc = DiscSeq(bag);
            Seek(bag, A, 10, 100.0);
            Assert.AreEqual(disc, DiscSeq(bag));
            Assert.AreEqual(AsoK.RES_STALE, C2Bag.Acks(bag, A)[2]);
            Assert.AreEqual(18, C2Bag.Rs(bag, A, AsoK.RS_REQ_ID + 18 % AsoK.DEDUPE_RING), "the newer request keeps its slot");
        }

        [Test]
        public void AColdSeekIsAppliedOnlyAgainstTheStateItWasIssuedFor()
        {
            object[] bag = Instance();
            // The caller's first request is cold: this authority has no stored request to compare it with.
            Seek(bag, A, 40, 100.0, Disc - 1);
            Assert.AreEqual(new[] { A, 40, AsoK.RES_STALE }, C2Bag.Single(bag, AsoK.CMD_SEND_ACK));
            Assert.AreEqual(0.0, AnchorMedia(bag));

            C2Bag.ClearCommands(bag);
            Seek(bag, A, 41, 100.0, Disc);
            Assert.AreEqual(new[] { A, 41, AsoK.RES_OK }, C2Bag.Single(bag, AsoK.CMD_SEND_ACK));
            Assert.AreEqual(100.0, AnchorMedia(bag));
        }

        [Test]
        public void AWarmSeekIgnoresTheExpectationSoTwoQuickSeeksBothApply()
        {
            object[] bag = Instance();
            Seek(bag, A, 1, 100.0, Disc);
            Seek(bag, A, 2, 200.0, Disc);
            Assert.AreEqual(200.0, AnchorMedia(bag), "the second seek was issued before the first one's discSeq arrived");
            Seek(bag, B, 1, 300.0, Disc);
            Assert.AreEqual(200.0, AnchorMedia(bag), "another caller's first request is cold");
            Seek(bag, B, 2, 300.0, Disc);
            Assert.AreEqual(300.0, AnchorMedia(bag), "and warm from then on");
        }

        [Test]
        public void ARequestBelowTheFirstStoredIdIsColdAndInsideTheWindowOnly()
        {
            object[] bag = Instance();
            Seek(bag, A, 20, 100.0, Disc);
            Assert.AreEqual(20, C2Bag.Rs(bag, A, AsoK.RS_REQ_LOW));
            Seek(bag, A, 28, 110.0);
            int disc = DiscSeq(bag);
            C2Bag.ClearCommands(bag);

            // Below the first stored id, and issued against an old discSeq.
            Seek(bag, A, 12, 50.0, Disc);
            Assert.AreEqual(new[] { A, 12, AsoK.RES_STALE }, C2Bag.Single(bag, AsoK.CMD_SEND_ACK));
            Assert.AreEqual(disc, DiscSeq(bag));
            Assert.AreEqual(28, C2Bag.Rs(bag, A, AsoK.RS_REQ_ID + 12 % AsoK.DEDUPE_RING), "its slot holds a newer request");
            Assert.AreEqual(20, C2Bag.Rs(bag, A, AsoK.RS_REQ_LOW));
            Assert.AreEqual(28, C2Bag.Rs(bag, A, AsoK.RS_REQ_HIGH));

            // Outside the dedupe window, so it is refused even against the current discSeq.
            Seek(bag, A, 13, 50.0, disc);
            Assert.AreEqual(110.0, AnchorMedia(bag));
        }

        [Test]
        public void ARequestBelowTheFirstStoredIdIsAppliedOnceAndItsResendIsAnswered()
        {
            object[] bag = Instance();
            Seek(bag, A, 20, 100.0, Disc);
            Seek(bag, A, 19, 50.0, DiscSeq(bag));
            Assert.AreEqual(50.0, AnchorMedia(bag), "the same old request against the current state is exactly right to apply");
            Seek(bag, A, 21, 70.0);
            Seek(bag, A, 19, 50.0, DiscSeq(bag));
            Assert.AreEqual(70.0, AnchorMedia(bag));
            Assert.AreEqual(new List<int> { AsoK.RES_OK, AsoK.RES_OK, AsoK.RES_OK, AsoK.RES_OK }, C2Bag.Acks(bag, A));
        }

        [Test]
        public void ASeekResentToANewAuthorityIsNotAppliedTwice()
        {
            object[] bag = Instance();
            // The previous authority applied the first copy; this one has that state but an empty dedupe table.
            C2Bag.I(bag)[AsoK.I_DISC_SEQ] = Disc + 1;
            C2Bag.D(bag)[AsoK.D_ANCHOR_MEDIA] = 100.0;
            Seek(bag, A, 7, 100.0, Disc);
            Assert.AreEqual(new[] { A, 7, AsoK.RES_STALE }, C2Bag.Single(bag, AsoK.CMD_SEND_ACK));
            Assert.AreEqual(Disc + 1, DiscSeq(bag));
        }

        [Test]
        public void AColdSetPausedAndAColdQueueClearCarryTheirExpectation()
        {
            object[] bag = Instance();
            AsoAuthority.Handle(bag, A, 0, AsoK.REQ_SET_PAUSED, 5, C2Bag.Ints(Media, Disc - 1, 1), C2Bag.Doubles(), C2Bag.Objects());
            Assert.IsFalse(C2Bag.Flag(bag, AsoK.F_PAUSED), "SetPaused resent after another user's action");
            Assert.AreEqual(new List<int> { AsoK.RES_STALE }, C2Bag.Acks(bag, A));

            C2Bag.I(bag)[AsoK.I_QREV] = 600;
            int kept = Enqueue(bag, 1, A);
            AsoAuthority.Handle(bag, B, AsoK.RF_MASTER, AsoK.REQ_QUEUE_CLEAR, 9, C2Bag.Ints(599), C2Bag.Doubles(), C2Bag.Objects());
            Assert.AreEqual(new[] { kept }, C2Bag.QueueIds(bag), "QueueClear resent after entries were added");
            Assert.AreEqual(new List<int> { AsoK.RES_STALE }, C2Bag.Acks(bag, B));

            AsoAuthority.Handle(bag, B, AsoK.RF_MASTER, AsoK.REQ_QUEUE_CLEAR, 10, C2Bag.Ints(599), C2Bag.Doubles(), C2Bag.Objects());
            Assert.AreEqual(0, C2Bag.QueueIds(bag).Length, "a warm clear is applied");
        }

        [Test]
        public void AFloodingCallerGetsOneRateLimitAnswerPerWindow()
        {
            object[] bag = Instance();
            for (int reqId = 1; reqId <= AsoK.THROTTLE_COUNT; reqId++) Seek(bag, A, reqId, reqId);
            Assert.AreEqual(AsoK.THROTTLE_COUNT, C2Bag.Acks(bag, A).Count);
            Assert.AreEqual(10.0, AnchorMedia(bag));

            C2Bag.ClearCommands(bag);
            Seek(bag, A, 11, 11.0);
            Seek(bag, A, 12, 12.0);
            Seek(bag, A, 13, 13.0);
            Assert.AreEqual(new[] { A, 11, AsoK.RES_RATE_LIMITED }, C2Bag.Single(bag, AsoK.CMD_SEND_ACK), "the rest are dropped without an answer");
            Assert.AreEqual(10.0, AnchorMedia(bag));
            Assert.AreEqual(10, C2Bag.Rs(bag, A, AsoK.RS_REQ_HIGH), "a throttled request is not remembered, so its resend can still be applied");

            C2Bag.ClearCommands(bag);
            Seek(bag, B, 1, 50.0, DiscSeq(bag));
            Assert.AreEqual(50.0, AnchorMedia(bag), "another caller is not affected");

            C2Bag.Pass(bag, AsoK.THROTTLE_WINDOW);
            C2Bag.ClearCommands(bag);
            Seek(bag, A, 11, 11.0);
            Assert.AreEqual(new[] { A, 11, AsoK.RES_OK }, C2Bag.Single(bag, AsoK.CMD_SEND_ACK));
            Assert.AreEqual(11.0, AnchorMedia(bag));
        }

        [Test]
        public void AMalformedOrUnknownCallerHaltsNothing()
        {
            object[] bag = Instance();
            Seek(bag, A, 0, 100.0);
            Seek(bag, A, -9, 100.0);
            Seek(bag, A, int.MinValue, 100.0);
            Assert.AreEqual(new List<int> { AsoK.RES_INVALID, AsoK.RES_INVALID, AsoK.RES_INVALID }, C2Bag.Acks(bag, A));
            Seek(bag, 99, 1, 100.0);
            Assert.AreEqual(new List<int> { AsoK.RES_BUSY }, C2Bag.Acks(bag, 99), "a player beyond the roster has no record");
            Assert.AreEqual(0.0, AnchorMedia(bag));
        }

        [Test]
        public void ARequestFromAnotherClientConfirmsTheAuthority()
        {
            object[] bag = Instance();
            C2Bag.I(bag)[AsoK.I_CONFIRMED] = 0;
            Seek(bag, A, 1, 100.0);
            Assert.AreEqual(1, C2Bag.I(bag)[AsoK.I_CONFIRMED]);
            Assert.AreEqual(100.0, AnchorMedia(bag));
        }

        [Test]
        public void AnUnconfirmedAuthorityDoesNotApplyItsOwnRequest()
        {
            object[] bag = Instance();
            C2Bag.I(bag)[AsoK.I_CONFIRMED] = 0;
            Seek(bag, Me, 1, 100.0);
            Assert.AreEqual(0.0, AnchorMedia(bag));
            Assert.AreEqual(0, C2Bag.I(bag)[AsoK.I_CONFIRMED]);
            Assert.AreEqual(0, C2Bag.Rs(bag, Me, AsoK.RS_REQ_HIGH));
            Assert.AreEqual(0, C2Bag.Commands(bag, AsoK.CMD_SEND_ACK).Count);
        }

        [Test]
        public void TheAuthoritysOwnRequestPassesTheSameCheckAndTravelsAsNoEvent()
        {
            object[] bag = Instance();
            C2Bag.I(bag)[AsoK.I_FLAGS] |= AsoK.F_LOCKED;
            Seek(bag, Me, 1, 100.0);
            Assert.AreEqual(0.0, AnchorMedia(bag));
            Assert.AreEqual(AsoK.RES_LOCKED, C2Bag.Rs(bag, Me, AsoK.RS_REQ_RESULT + 1));
            Seek(bag, Me, 2, 100.0, Disc, AsoK.RF_MASTER);
            Assert.AreEqual(100.0, AnchorMedia(bag));
            Assert.AreEqual(0, C2Bag.Commands(bag, AsoK.CMD_SEND_ACK).Count);
        }

        [Test]
        public void OwnRequestsReleasedByTheConfirmationAreHandledAfterTheRequestThatConfirmed()
        {
            object[] bag = Instance();
            int[] bi = C2Bag.I(bag);
            bi[AsoK.I_CONFIRMED] = 0;
            // The owner asked for a speed change before it was confirmed, so the request waits in the pending table.
            AsoRequests.OnLocalRequest(bag, C2Bag.Ints(AsoK.REQ_SET_SPEED, 1, Media), C2Bag.Doubles(1.5), C2Bag.Objects());
            Assert.AreEqual(1, bi[AsoK.I_PENDING_COUNT]);
            Assert.AreEqual(1.0, C2Bag.D(bag)[AsoK.D_SPEED]);

            Seek(bag, A, 1, 100.0);

            Assert.AreEqual(new[] { A, 1, AsoK.RES_OK }, C2Bag.Single(bag, AsoK.CMD_SEND_ACK), "the request that confirmed kept its own caller, id and result");
            Assert.AreEqual(1, C2Bag.Rs(bag, A, AsoK.RS_REQ_HIGH));
            Assert.AreEqual(1.5, C2Bag.D(bag)[AsoK.D_SPEED]);
            Assert.AreEqual(100.0, AnchorMedia(bag), 1e-9);
            Assert.AreEqual(new[] { 1, AsoK.RES_OK, 1 }, C2Bag.Single(bag, AsoK.CMD_REQUEST_RESULT));
            Assert.AreEqual(0, bi[AsoK.I_PENDING_COUNT]);
            Assert.AreEqual(0, bi[AsoK.I_IN_HANDLE]);
            Assert.AreEqual(0, bi[AsoK.I_SEND_AFTER_HANDLE]);
        }

        [Test]
        public void Guards_ARequestIsStagedAndAppliedOnlyOnItsVerdict()
        {
            object[] bag = Instance();
            C2Bag.I(bag)[AsoK.I_GUARDS] = 1;
            Seek(bag, A, 1, 100.0);
            int slot = C2Bag.Single(bag, AsoK.CMD_RUN_GUARDS)[0];
            Assert.AreEqual(0, C2Bag.Commands(bag, AsoK.CMD_SEND_ACK).Count);
            Assert.AreEqual(0.0, AnchorMedia(bag));
            Assert.AreEqual(1, C2Bag.I(bag)[AsoK.I_STAGE_COUNT]);
            int[] st = (int[])bag[AsoK.BAG_STAGE_I];
            Assert.AreEqual(A, st[slot * AsoK.ST_STRIDE + AsoK.ST_CALLER]);
            Assert.AreEqual(AsoK.REQ_SEEK, st[slot * AsoK.ST_STRIDE + AsoK.ST_KIND]);
            Assert.AreEqual(1, st[slot * AsoK.ST_STRIDE + AsoK.ST_REQ_ID]);
            Assert.AreEqual(100.0, ((double[])bag[AsoK.BAG_STAGE_D])[slot * AsoK.SD_STRIDE + AsoK.SD_ARG]);

            AsoAuthority.OnVerdict(bag, slot, AsoK.RES_OK);
            Assert.AreEqual(new[] { A, 1, AsoK.RES_OK }, C2Bag.Single(bag, AsoK.CMD_SEND_ACK));
            Assert.AreEqual(100.0, AnchorMedia(bag));
            Assert.AreEqual(0, C2Bag.I(bag)[AsoK.I_STAGE_COUNT]);

            AsoAuthority.OnVerdict(bag, slot, AsoK.RES_OK);
            Assert.AreEqual(1, C2Bag.Commands(bag, AsoK.CMD_SEND_ACK).Count, "a verdict for an empty slot does nothing");
        }

        [TestCase(AsoK.RES_HOOK)]
        [TestCase(AsoK.RES_FILTER)]
        public void Guards_ARefusingVerdictIsTheAnswerAndIsRemembered(int verdict)
        {
            object[] bag = Instance();
            C2Bag.I(bag)[AsoK.I_GUARDS] = 1;
            Seek(bag, A, 1, 100.0);
            AsoAuthority.OnVerdict(bag, C2Bag.Single(bag, AsoK.CMD_RUN_GUARDS)[0], verdict);
            Assert.AreEqual(0.0, AnchorMedia(bag));
            Seek(bag, A, 1, 100.0);
            Assert.AreEqual(new List<int> { verdict, verdict }, C2Bag.Acks(bag, A));
            Assert.AreEqual(1, C2Bag.Commands(bag, AsoK.CMD_RUN_GUARDS).Count, "the resend does not run the guards again");
        }

        [Test]
        public void Guards_RunAfterThePermissionCheck()
        {
            object[] bag = Instance();
            C2Bag.I(bag)[AsoK.I_GUARDS] = 1;
            C2Bag.I(bag)[AsoK.I_FLAGS] |= AsoK.F_LOCKED;
            Seek(bag, A, 1, 100.0);
            Assert.AreEqual(0, C2Bag.Commands(bag, AsoK.CMD_RUN_GUARDS).Count);
            Assert.AreEqual(new List<int> { AsoK.RES_LOCKED }, C2Bag.Acks(bag, A));
        }

        [Test]
        public void Guards_AVerdictForAClientThatStoppedActingIsNotOwner()
        {
            object[] bag = Instance();
            C2Bag.I(bag)[AsoK.I_GUARDS] = 1;
            Seek(bag, A, 1, 100.0);
            C2Bag.I(bag)[AsoK.I_ROLE] = AsoK.R_CLAIM;
            AsoAuthority.OnVerdict(bag, C2Bag.Single(bag, AsoK.CMD_RUN_GUARDS)[0], AsoK.RES_OK);
            Assert.AreEqual(new List<int> { AsoK.RES_NOT_OWNER }, C2Bag.Acks(bag, A));
            Assert.AreEqual(0.0, AnchorMedia(bag));
            Assert.AreEqual(0, C2Bag.I(bag)[AsoK.I_STAGE_COUNT]);
            Assert.AreEqual(0, C2Bag.Rs(bag, A, AsoK.RS_REQ_HIGH));
        }

        [Test]
        public void Guards_AStagedColdRequestIsStillCold()
        {
            object[] bag = Instance();
            C2Bag.I(bag)[AsoK.I_GUARDS] = 1;
            Seek(bag, A, 1, 100.0, Disc - 1);
            AsoAuthority.OnVerdict(bag, C2Bag.Single(bag, AsoK.CMD_RUN_GUARDS)[0], AsoK.RES_OK);
            Assert.AreEqual(new List<int> { AsoK.RES_STALE }, C2Bag.Acks(bag, A));
            Assert.AreEqual(0, C2Bag.I(bag)[AsoK.I_REQ_COLD]);
        }

        [Test]
        public void Guards_AFullStageTableAnswersBusyAndRecoversFromLostVerdicts()
        {
            object[] bag = Instance();
            C2Bag.I(bag)[AsoK.I_GUARDS] = 1;
            for (int reqId = 1; reqId <= AsoK.STAGE_CAP; reqId++) Seek(bag, A, reqId, 10.0);
            Assert.AreEqual(AsoK.STAGE_CAP, C2Bag.Commands(bag, AsoK.CMD_RUN_GUARDS).Count);
            Seek(bag, A, 5, 10.0);
            Assert.AreEqual(new List<int> { AsoK.RES_BUSY }, C2Bag.Acks(bag, A));
            Assert.AreEqual(0, C2Bag.Rs(bag, A, AsoK.RS_REQ_HIGH), "busy is not remembered: the resend is handled");

            C2Bag.Pass(bag, 6.0);
            C2Bag.ClearCommands(bag);
            Seek(bag, A, 5, 10.0);
            int slot = C2Bag.Single(bag, AsoK.CMD_RUN_GUARDS)[0];
            Assert.AreEqual(AsoK.STAGE_CAP, C2Bag.I(bag)[AsoK.I_STAGE_COUNT]);
            int[] st = (int[])bag[AsoK.BAG_STAGE_I];
            Assert.AreEqual(5, st[slot * AsoK.ST_STRIDE + AsoK.ST_REQ_ID], "the record of a lost verdict is reused");
            Assert.AreEqual(0, C2Bag.Acks(bag, A).Count);

            C2Bag.Pass(bag, 1.0);
            C2Bag.ClearCommands(bag);
            Seek(bag, A, 6, 10.0);
            int next = C2Bag.Single(bag, AsoK.CMD_RUN_GUARDS)[0];
            Assert.AreNotEqual(slot, next, "the record that was just staged is not stale");
            Assert.AreEqual(5, st[slot * AsoK.ST_STRIDE + AsoK.ST_REQ_ID]);
            AsoAuthority.OnVerdict(bag, slot, AsoK.RES_OK);
            Assert.AreEqual(new List<int> { AsoK.RES_OK }, C2Bag.Acks(bag, A));
            Assert.AreEqual(AsoK.STAGE_CAP - 1, C2Bag.I(bag)[AsoK.I_STAGE_COUNT]);
        }

        [Test]
        public void Guards_AStagedPlayUrlStartsFromItsStageRecord()
        {
            object[] bag = Instance();
            C2Bag.I(bag)[AsoK.I_GUARDS] = 1;
            AsoAuthority.Handle(bag, A, 0, AsoK.REQ_PLAY_URL, 1, C2Bag.Ints(Media, AsoK.EF_LIVE), C2Bag.Doubles(-1.0),
                                 C2Bag.Objects(C2Bag.Url("https://example.com/next.m3u8"), C2Bag.Url("https://example.com/next-mobile.m3u8")));
            int slot = C2Bag.Single(bag, AsoK.CMD_RUN_GUARDS)[0];
            object[] so = (object[])bag[AsoK.BAG_STAGE_O];
            Assert.AreEqual("https://example.com/next.m3u8", ((VRCUrl)so[slot * AsoK.SO_STRIDE]).Get(), "the shell reads the URLs for the filters from here");

            object[] direct = Instance();
            C2Bag.I(direct)[AsoK.I_GUARDS] = 1;
            AsoAuthority.Handle(direct, A, 0, AsoK.REQ_PLAY_URL, 1, C2Bag.Ints(Media, AsoK.EF_LIVE), C2Bag.Doubles(-1.0),
                                 C2Bag.Objects(C2Bag.Url("https://example.com/next.m3u8"), C2Bag.Url("https://example.com/next-mobile.m3u8")));
            AsoAuthority.StartMedia(direct, AsoK.ENTRY_FROM_ARGS, slot, 4.0);
            Assert.AreEqual("https://example.com/next.m3u8", C2Bag.MainUrl(direct));
            Assert.AreEqual(A, C2Bag.I(direct)[AsoK.I_ADDED_BY]);
            Assert.IsTrue(C2Bag.Flag(direct, AsoK.F_LIVE_HINT));

            AsoAuthority.OnVerdict(bag, slot, AsoK.RES_OK);
            Assert.AreEqual("https://example.com/next.m3u8", C2Bag.MainUrl(bag));
            Assert.AreEqual("https://example.com/next-mobile.m3u8", ((VRCUrl[])bag[AsoK.BAG_U])[AsoK.U_ALT].Get());
            Assert.IsNull(so[slot * AsoK.SO_STRIDE], "the record is released");
        }

        [TestCase(AsoK.REQ_PLAY_URL)]
        [TestCase(AsoK.REQ_PLAY_ENTRY)]
        [TestCase(AsoK.REQ_PLAY_TRACK)]
        [TestCase(AsoK.REQ_SET_PAUSED)]
        [TestCase(AsoK.REQ_SEEK)]
        [TestCase(AsoK.REQ_SET_SPEED)]
        [TestCase(AsoK.REQ_SET_AB)]
        [TestCase(AsoK.REQ_ADVANCE)]
        [TestCase(AsoK.REQ_STOP)]
        [TestCase(AsoK.REQ_RELOAD_ALL)]
        [TestCase(AsoK.REQ_SET_VIDEO_MODE)]
        [TestCase(AsoK.REQ_SET_BACKEND_HINT)]
        [TestCase(AsoK.REQ_ADD_SUBTITLE)]
        [TestCase(AsoK.REQ_REMOVE_SUBTITLE)]
        [TestCase(AsoK.REQ_SET_TITLE)]
        public void ARequestIssuedAgainstOtherMediaIsStale(int kind)
        {
            object[] bag = Instance();
            int[] before = (int[])C2Bag.I(bag).Clone();
            double[] beforeD = (double[])C2Bag.D(bag).Clone();
            object[] objects = C2Bag.Objects(C2Bag.Url(Video), VRCUrl.Empty, "t", VRCUrl.Empty, "");
            // With an entry id the title is not for the current media.
            int[] ints = C2Bag.Ints(Media + 1, kind == AsoK.REQ_SET_TITLE ? 0 : 1, 1);
            Assert.AreEqual(AsoK.RES_STALE, Apply(bag, kind, ints, C2Bag.Doubles(1.5, 9.0), objects));
            Assert.AreEqual(before, C2Bag.I(bag));
            Assert.AreEqual(beforeD, C2Bag.D(bag));
        }

        [Test]
        public void Apply_PlayUrlLeavesTheCurrentMediaAndStartsTheRequest()
        {
            object[] bag = Instance();
            C2Bag.I(bag)[AsoK.I_HIST_CURSOR] = -1;
            object[] urls = C2Bag.Objects(C2Bag.Url("https://example.com/next.mp4"), C2Bag.Url("https://example.com/next-mobile.mp4"));
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_PLAY_URL, C2Bag.Ints(Media, 0xF8 | (AsoK.BACKEND_UNITY << 1)), C2Bag.Doubles(42.0), urls));
            int[] bi = C2Bag.I(bag);
            Assert.AreNotEqual(Media, bi[AsoK.I_MEDIA_ID]);
            Assert.AreEqual("https://example.com/next.mp4", C2Bag.MainUrl(bag));
            Assert.AreEqual(A, bi[AsoK.I_ADDED_BY]);
            Assert.AreEqual(0, bi[AsoK.I_ENTRY_ID]);
            Assert.AreEqual(42.0, AnchorMedia(bag));
            Assert.AreEqual(AsoK.PHASE_LOADING, bi[AsoK.I_PHASE]);
            Assert.AreEqual(AsoK.BACKEND_UNITY, (bi[AsoK.I_FLAGS] & AsoK.F_BACKEND_HINT_MASK) >> AsoK.F_BACKEND_HINT_SHIFT, "bits 3 to 7 of the entry flags are cleared");
            Assert.AreEqual(1, C2Bag.HistoryIds(bag).Length);
            Assert.AreEqual(Media, bi[AsoK.I_HLAST_MEDIA_ID]);
        }

        [TestCase(-1.0, 90.0, TestName = "Apply_PlayUrlTakesTheStartFromTheUrlWhenTheRequestNamesNone")]
        [TestCase(0.0, 0.0, TestName = "Apply_PlayUrlTheRequestsStartWinsOverTheUrl")]
        [TestCase(15.0, 15.0, TestName = "Apply_PlayUrlAtAPosition")]
        public void PlayUrlStart(double requested, double expected)
        {
            object[] bag = Instance();
            object[] urls = C2Bag.Objects(C2Bag.Url("https://example.com/next.mp4?t=90"), VRCUrl.Empty);
            Apply(bag, AsoK.REQ_PLAY_URL, C2Bag.Ints(Media, 0), C2Bag.Doubles(requested), urls);
            Assert.AreEqual(expected, AnchorMedia(bag));
        }

        [Test]
        public void Apply_PlayTrackSetsTheListAndTheTrack()
        {
            object[] bag = Instance();
            C2Bag.Playlists(bag, new[] { "https://example.com/a.mp4", "https://example.com/b.mp4" });
            C2Bag.I(bag)[AsoK.I_HIST_CURSOR] = 3;
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_PLAY_TRACK, C2Bag.Ints(Media, 0, 1)));
            Assert.AreEqual(0, C2Bag.I(bag)[AsoK.I_LIST_INDEX]);
            Assert.AreEqual(1, C2Bag.I(bag)[AsoK.I_TRACK_INDEX]);
            Assert.AreEqual("https://example.com/b.mp4", C2Bag.MainUrl(bag));
            Assert.AreEqual(-1, C2Bag.I(bag)[AsoK.I_HIST_CURSOR]);
        }

        [Test]
        public void Apply_PlayEntryMarksTheQueueEntryAndStartsIt()
        {
            object[] bag = Instance();
            int[] bi = C2Bag.I(bag);
            int playing = Enqueue(bag, 1, A, Video + "?1");
            int waiting = Enqueue(bag, 2, A, Video + "?2");
            int wanted = Enqueue(bag, 3, B, Video + "?3");
            bi[AsoK.I_ENTRY_ID] = playing;
            bi[AsoK.I_QPLAYING_ID] = playing;

            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_PLAY_ENTRY, C2Bag.Ints(Media, wanted)));

            Assert.AreEqual(new[] { waiting, wanted }, C2Bag.QueueIds(bag), "the entry that played is released, the started one stays under its mark");
            Assert.AreEqual(wanted, bi[AsoK.I_QPLAYING_ID]);
            Assert.AreEqual(wanted, bi[AsoK.I_ENTRY_ID]);
            Assert.AreEqual(Video + "?3", C2Bag.MainUrl(bag));
            Assert.AreEqual(B, bi[AsoK.I_ADDED_BY]);
            Assert.AreNotEqual(0, bi[AsoK.I_QUEUE_CHANGED]);
        }

        [Test]
        public void Apply_PlayEntryOfThePlayingEntryStartsItAgainWhereItIs()
        {
            object[] bag = Instance();
            int[] bi = C2Bag.I(bag);
            int playing = Enqueue(bag, 1, A);
            bi[AsoK.I_ENTRY_ID] = playing;
            bi[AsoK.I_QPLAYING_ID] = playing;
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_PLAY_ENTRY, C2Bag.Ints(Media, playing)));
            Assert.AreEqual(new[] { playing }, C2Bag.QueueIds(bag));
            Assert.AreEqual(playing, bi[AsoK.I_QPLAYING_ID]);
            Assert.AreNotEqual(Media, bi[AsoK.I_MEDIA_ID]);
        }

        [Test]
        public void Apply_PlayEntryReplaysAHistoryEntryThatStaysWhereItIs()
        {
            object[] bag = Instance();
            int[] bi = C2Bag.I(bag);
            int old = C2Bag.UserEntryId(B, 4);
            bi[AsoK.I_ENTRY_ID] = old;
            bi[AsoK.I_ADDED_BY] = B;
            ((VRCUrl[])bag[AsoK.BAG_U])[AsoK.U_MAIN] = C2Bag.Url(Video + "?old");
            AsoAuthority.EditStop(bag);
            Assert.AreEqual(new[] { old }, C2Bag.HistoryIds(bag));
            C2Bag.Playing(bag, Media + 1, 600.0, 5.0);

            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_PLAY_ENTRY, C2Bag.Ints(Media + 1, old)));

            Assert.AreEqual(Video + "?old", C2Bag.MainUrl(bag));
            Assert.AreEqual(old, bi[AsoK.I_ENTRY_ID]);
            Assert.AreEqual(B, bi[AsoK.I_ADDED_BY]);
            Assert.AreEqual(2, C2Bag.HistoryIds(bag).Length, "the media that was left is pushed; the replayed entry stays");
            Assert.AreEqual(old, C2Bag.HistoryIds(bag)[1]);
            Assert.AreEqual(-1, bi[AsoK.I_HIST_CURSOR]);
        }

        [Test]
        public void Apply_PlayEntryOfAnEntryThatDoesNotExistIsStale()
        {
            object[] bag = Instance();
            Assert.AreEqual(AsoK.RES_STALE, Apply(bag, AsoK.REQ_PLAY_ENTRY, C2Bag.Ints(Media, 4711)));
            Assert.AreEqual(Media, C2Bag.I(bag)[AsoK.I_MEDIA_ID]);
            Assert.AreEqual(0, C2Bag.HistoryIds(bag).Length);
        }

        [Test]
        public void Apply_EnqueueIsIdempotentByItsEntryId()
        {
            object[] bag = Instance();
            int id = C2Bag.UserEntryId(A, 1);
            object[] entry = C2Bag.Objects(C2Bag.Url(Video), VRCUrl.Empty, "  a title  ", VRCUrl.Empty, "");
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_ENQUEUE, C2Bag.Ints(id, 0), null, entry));
            Assert.AreEqual(new[] { id }, C2Bag.QueueIds(bag));
            Assert.AreEqual(A, ((int[])bag[AsoK.BAG_Q_BY])[0]);
            Assert.AreNotEqual(0, C2Bag.I(bag)[AsoK.I_QUEUE_CHANGED]);
            Assert.AreEqual(Media, C2Bag.I(bag)[AsoK.I_MEDIA_ID], "media is playing: the entry waits");

            C2Bag.I(bag)[AsoK.I_QUEUE_CHANGED] = 0;
            Assert.AreEqual(AsoK.RES_DUPLICATE, Apply(bag, AsoK.REQ_ENQUEUE, C2Bag.Ints(id, 0), null, entry));
            Assert.AreEqual(1, C2Bag.QueueIds(bag).Length);
            Assert.AreEqual(0, C2Bag.I(bag)[AsoK.I_QUEUE_CHANGED]);
        }

        [Test]
        public void Apply_EnqueueCapsTheTitleAndTheLanguage()
        {
            object[] bag = Instance();
            object[] entry = C2Bag.Objects(C2Bag.Url(Video), null, new string('t', 200), C2Bag.Url("https://example.com/a.srt"), new string('l', 40));
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_ENQUEUE, C2Bag.Ints(C2Bag.UserEntryId(A, 1), 0xFF), null, entry));
            Assert.AreEqual(AsoK.TITLE_MAX, ((string[])bag[AsoK.BAG_Q_TITLE])[0].Length);
            Assert.AreEqual(AsoK.LANG_MAX, ((string[])bag[AsoK.BAG_Q_SUBLANG])[0].Length);
            Assert.AreEqual(AsoK.EF_REQUEST_MASK, ((byte[])bag[AsoK.BAG_Q_FLAGS])[0]);
            Assert.AreEqual("", ((VRCUrl[])bag[AsoK.BAG_Q_ALT])[0].Get());
        }

        [TestCase(AsoK.PHASE_IDLE)]
        [TestCase(AsoK.PHASE_ENDED)]
        [TestCase(AsoK.PHASE_FAILED)]
        public void Apply_EnqueueStartsPlayingAtOnceWhenNothingPlays(int phase)
        {
            object[] bag = Instance();
            int[] bi = C2Bag.I(bag);
            bi[AsoK.I_PHASE] = phase;
            if (phase == AsoK.PHASE_IDLE) bi[AsoK.I_MEDIA_ID] = 0;
            int id = C2Bag.UserEntryId(A, 1);
            object[] entry = C2Bag.Objects(C2Bag.Url(Video + "?new"), VRCUrl.Empty, "t", VRCUrl.Empty, "");
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_ENQUEUE, C2Bag.Ints(id, 0), null, entry));
            Assert.AreEqual(AsoK.PHASE_LOADING, bi[AsoK.I_PHASE]);
            Assert.AreEqual(Video + "?new", C2Bag.MainUrl(bag));
            Assert.AreEqual(id, bi[AsoK.I_ENTRY_ID]);
            Assert.AreEqual(id, bi[AsoK.I_QPLAYING_ID]);
            Assert.AreEqual(new[] { id }, C2Bag.QueueIds(bag), "the entry stays in the queue while it plays");
            Assert.AreEqual(0, C2Bag.HistoryIds(bag).Length, "media that was already over is not pushed again");
        }

        [Test]
        public void Apply_QueueOperationsTouchTheQueueOnlyWhenTheyChangeIt()
        {
            object[] bag = Instance();
            int[] bi = C2Bag.I(bag);
            int first = Enqueue(bag, 1, A, Video + "?1");
            int second = Enqueue(bag, 2, A, Video + "?2");

            Assert.AreEqual(AsoK.RES_STALE, Apply(bag, AsoK.REQ_QUEUE_REMOVE, C2Bag.Ints(4711)));
            Assert.AreEqual(AsoK.RES_STALE, Apply(bag, AsoK.REQ_QUEUE_MOVE, C2Bag.Ints(4711, 0)));
            Assert.AreEqual(0, bi[AsoK.I_QUEUE_CHANGED]);

            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_QUEUE_MOVE, C2Bag.Ints(first, 0)));
            Assert.AreEqual(new[] { second, first }, C2Bag.QueueIds(bag));
            Assert.AreNotEqual(0, bi[AsoK.I_QUEUE_CHANGED]);

            bi[AsoK.I_QUEUE_CHANGED] = 0;
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_QUEUE_REMOVE, C2Bag.Ints(second)));
            Assert.AreEqual(new[] { first }, C2Bag.QueueIds(bag));
            Assert.AreNotEqual(0, bi[AsoK.I_QUEUE_CHANGED]);

            bi[AsoK.I_QUEUE_CHANGED] = 0;
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_QUEUE_CLEAR, C2Bag.Ints(0)));
            Assert.AreEqual(0, C2Bag.QueueIds(bag).Length);
            Assert.AreNotEqual(0, bi[AsoK.I_QUEUE_CHANGED]);
            Assert.IsFalse(Touched(bag), "a queue edit does not resend the core");
        }

        private static IEnumerable<TestCaseData> NoOps()
        {
            yield return new TestCaseData(AsoK.REQ_SET_PAUSED, C2Bag.Ints(Media, Disc, 0), C2Bag.Doubles()).SetName("NoOp_PlayDuringPlayback");
            yield return new TestCaseData(AsoK.REQ_SET_SPEED, C2Bag.Ints(Media), C2Bag.Doubles(1.0)).SetName("NoOp_TheCurrentSpeed");
            yield return new TestCaseData(AsoK.REQ_SET_REPEAT, C2Bag.Ints(AsoK.REPEAT_NONE), C2Bag.Doubles()).SetName("NoOp_TheCurrentRepeatMode");
            yield return new TestCaseData(AsoK.REQ_SET_SHUFFLE, C2Bag.Ints(0), C2Bag.Doubles()).SetName("NoOp_TheCurrentShuffle");
            yield return new TestCaseData(AsoK.REQ_SET_AB, C2Bag.Ints(Media), C2Bag.Doubles(0.0, 0.0)).SetName("NoOp_ClearingARangeThatIsOff");
            yield return new TestCaseData(AsoK.REQ_SET_AB, C2Bag.Ints(Media), C2Bag.Doubles(9.0, 3.0)).SetName("NoOp_AnInvertedRangeWhileNoneIsSet");
            yield return new TestCaseData(AsoK.REQ_SET_LOCKED, C2Bag.Ints(0), C2Bag.Doubles()).SetName("NoOp_UnlockWhileUnlocked");
            yield return new TestCaseData(AsoK.REQ_SET_VIDEO_MODE, C2Bag.Ints(Media, 0, 0), C2Bag.Doubles()).SetName("NoOp_TheCurrentVideoMode");
            yield return new TestCaseData(AsoK.REQ_SET_BACKEND_HINT, C2Bag.Ints(Media, 0), C2Bag.Doubles()).SetName("NoOp_TheCurrentBackendHint");
            yield return new TestCaseData(AsoK.REQ_GRANT, C2Bag.Ints(A, 0), C2Bag.Doubles()).SetName("NoOp_RevokingAGrantThatIsNotThere");
            yield return new TestCaseData(AsoK.REQ_SET_TITLE, C2Bag.Ints(Media), C2Bag.Doubles()).SetName("NoOp_TheCurrentTitle");
        }

        [TestCaseSource(nameof(NoOps))]
        public void NoOpRule(int kind, int[] ints, double[] doubles)
        {
            object[] bag = Instance();
            double anchor = C2Bag.D(bag)[AsoK.D_ANCHOR_SERVER];
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, kind, ints, doubles, C2Bag.Objects("")));
            Assert.IsFalse(Touched(bag));
            Assert.AreEqual(Disc, DiscSeq(bag));
            Assert.AreEqual(anchor, C2Bag.D(bag)[AsoK.D_ANCHOR_SERVER]);
        }

        [Test]
        public void SetPausedIsAbsolute()
        {
            object[] bag = Instance();
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_SET_PAUSED, C2Bag.Ints(Media, Disc, 1)));
            Assert.IsTrue(C2Bag.Flag(bag, AsoK.F_PAUSED));
            int disc = DiscSeq(bag);
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_SET_PAUSED, C2Bag.Ints(Media, disc, 1)));
            Assert.AreEqual(disc, DiscSeq(bag), "two users who press pause change nothing");
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_SET_PAUSED, C2Bag.Ints(Media, disc, 0)));
            Assert.IsFalse(C2Bag.Flag(bag, AsoK.F_PAUSED));
        }

        [Test]
        public void Apply_PlayInEndedReplaysAndPauseInEndedChangesNothing()
        {
            object[] bag = Instance();
            C2Bag.I(bag)[AsoK.I_PHASE] = AsoK.PHASE_ENDED;
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_SET_PAUSED, C2Bag.Ints(Media, Disc, 1)));
            Assert.AreEqual(AsoK.PHASE_ENDED, C2Bag.I(bag)[AsoK.I_PHASE]);
            Assert.IsFalse(Touched(bag));
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_SET_PAUSED, C2Bag.Ints(Media, Disc, 0)));
            Assert.AreEqual(AsoK.PHASE_PLAYING, C2Bag.I(bag)[AsoK.I_PHASE]);
            Assert.AreEqual(0.0, AnchorMedia(bag));
        }

        [Test]
        public void Apply_ASpeedChangeWithinTwoSecondsOfThePreviousOneIsRateLimited()
        {
            object[] bag = Instance();
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_SET_SPEED, C2Bag.Ints(Media), C2Bag.Doubles(1.5)));
            C2Bag.Pass(bag, 1.9);
            Assert.AreEqual(AsoK.RES_RATE_LIMITED, Apply(bag, AsoK.REQ_SET_SPEED, C2Bag.Ints(Media), C2Bag.Doubles(2.0)));
            Assert.AreEqual(1.5, C2Bag.D(bag)[AsoK.D_SPEED]);
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_SET_SPEED, C2Bag.Ints(Media), C2Bag.Doubles(1.5)), "the current speed is a no-op, not a change");
            C2Bag.Pass(bag, 0.2);
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_SET_SPEED, C2Bag.Ints(Media), C2Bag.Doubles(2.0)));
            Assert.AreEqual(2.0, C2Bag.D(bag)[AsoK.D_SPEED]);
        }

        [Test]
        public void Apply_SetABAppliesTheEditAndPassesItsRefusal()
        {
            object[] bag = Instance();
            Assert.AreEqual(AsoK.RES_INVALID, Apply(bag, AsoK.REQ_SET_AB, C2Bag.Ints(Media), C2Bag.Doubles(10.0, 10.2)));
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_SET_AB, C2Bag.Ints(Media), C2Bag.Doubles(10.0, 50.0)));
            Assert.AreEqual(50.0, C2Bag.D(bag)[AsoK.D_AB_END]);
            int disc = DiscSeq(bag);
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_SET_AB, C2Bag.Ints(Media), C2Bag.Doubles(10.0, 50.0)));
            Assert.AreEqual(disc, DiscSeq(bag), "the current range is a no-op");
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_SET_AB, C2Bag.Ints(Media), C2Bag.Doubles(5.0, 5.0)));
            Assert.AreEqual(0.0, C2Bag.D(bag)[AsoK.D_AB_END]);
            Assert.AreEqual(0.0, C2Bag.D(bag)[AsoK.D_AB_START]);
        }

        [Test]
        public void Apply_RepeatShuffleAndLockAreWritten()
        {
            object[] bag = Instance();
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_SET_REPEAT, C2Bag.Ints(AsoK.REPEAT_ALL)));
            Assert.AreEqual(AsoK.REPEAT_ALL, (C2Bag.I(bag)[AsoK.I_FLAGS] & AsoK.F_REPEAT_MASK) >> AsoK.F_REPEAT_SHIFT);
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_SET_SHUFFLE, C2Bag.Ints(1)));
            Assert.IsTrue(C2Bag.Flag(bag, AsoK.F_SHUFFLE));
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_SET_LOCKED, C2Bag.Ints(1)));
            Assert.IsTrue(C2Bag.Flag(bag, AsoK.F_LOCKED));
            Assert.IsTrue(Touched(bag));
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_SET_LOCKED, C2Bag.Ints(0)));
            Assert.IsFalse(C2Bag.Flag(bag, AsoK.F_LOCKED));
            Assert.IsTrue(C2Bag.Flag(bag, AsoK.F_SHUFFLE));
        }

        [Test]
        public void Apply_VideoModeAndBackendHintWriteTheirBits()
        {
            object[] bag = Instance();
            int[] bi = C2Bag.I(bag);
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_SET_VIDEO_MODE, C2Bag.Ints(Media, 3 | 8, 2)));
            Assert.AreEqual(3, (bi[AsoK.I_FLAGS] & AsoK.F_STEREO_MASK) >> AsoK.F_STEREO_SHIFT);
            Assert.IsTrue(C2Bag.Flag(bag, AsoK.F_STEREO_FULL));
            Assert.AreEqual(2, (bi[AsoK.I_FLAGS] & AsoK.F_PROJECTION_MASK) >> AsoK.F_PROJECTION_SHIFT);
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_SET_BACKEND_HINT, C2Bag.Ints(Media, AsoK.BACKEND_AVPRO)));
            Assert.AreEqual(AsoK.BACKEND_AVPRO, (bi[AsoK.I_FLAGS] & AsoK.F_BACKEND_HINT_MASK) >> AsoK.F_BACKEND_HINT_SHIFT);
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_SET_VIDEO_MODE, C2Bag.Ints(Media, 0, 0)));
            Assert.AreEqual(0, bi[AsoK.I_FLAGS] & (AsoK.F_STEREO_MASK | AsoK.F_STEREO_FULL | AsoK.F_PROJECTION_MASK));
            Assert.AreEqual(AsoK.BACKEND_AVPRO, (bi[AsoK.I_FLAGS] & AsoK.F_BACKEND_HINT_MASK) >> AsoK.F_BACKEND_HINT_SHIFT);
            Assert.IsTrue(C2Bag.Flag(bag, AsoK.F_BOOTED));
            Assert.AreEqual(Disc, DiscSeq(bag));
            Assert.AreEqual(Media, bi[AsoK.I_MEDIA_ID], "a hint is a source change, not new media");
        }

        [Test]
        public void Apply_GrantAddsAndRemovesAPlayerInTheRoster()
        {
            object[] bag = Instance();
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_GRANT, C2Bag.Ints(A, 1)));
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_GRANT, C2Bag.Ints(B, 1)));
            Assert.AreEqual(new[] { A, B }, (int[])bag[AsoK.BAG_GRANTS]);
            Assert.IsTrue(Touched(bag));
            C2Bag.I(bag)[AsoK.I_CORE_CHANGED] = 0;
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_GRANT, C2Bag.Ints(A, 1)));
            Assert.IsFalse(Touched(bag), "a resent grant changes nothing");
            Assert.AreEqual(AsoK.RES_STALE, Apply(bag, AsoK.REQ_GRANT, C2Bag.Ints(99, 1)), "a player who left is not granted");
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_GRANT, C2Bag.Ints(A, 0)));
            Assert.AreEqual(new[] { B }, (int[])bag[AsoK.BAG_GRANTS]);
        }

        [Test]
        public void Apply_AtMostSixteenGrants()
        {
            object[] bag = Instance();
            int[] ids = new int[AsoK.GRANT_MAX + 2];
            for (int i = 0; i < ids.Length; i++) ids[i] = 100 + i;
            C2Bag.Roster(bag, ids);
            for (int i = 0; i < AsoK.GRANT_MAX; i++) Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_GRANT, C2Bag.Ints(100 + i, 1)));
            Assert.AreEqual(AsoK.RES_QUEUE_FULL, Apply(bag, AsoK.REQ_GRANT, C2Bag.Ints(100 + AsoK.GRANT_MAX, 1)));
            Assert.AreEqual(AsoK.GRANT_MAX, ((int[])bag[AsoK.BAG_GRANTS]).Length);
        }

        [Test]
        public void Apply_AddSubtitleRefusesADuplicateAndAFifthTrack()
        {
            object[] bag = Instance();
            for (int i = 0; i < AsoK.SUB_URL_MAX; i++)
            {
                object[] track = C2Bag.Objects(C2Bag.Url("https://example.com/" + i + ".srt"), new string('x', 30));
                Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_ADD_SUBTITLE, C2Bag.Ints(Media), null, track, B));
            }
            Assert.AreEqual(AsoK.SUB_URL_MAX, ((VRCUrl[])bag[AsoK.BAG_SUB_URL]).Length);
            Assert.AreEqual(AsoK.LANG_MAX, ((string[])bag[AsoK.BAG_SUB_LANG])[0].Length);
            Assert.AreEqual(new[] { B, B, B, B }, (int[])bag[AsoK.BAG_SUB_BY]);
            C2Bag.I(bag)[AsoK.I_CORE_CHANGED] = 0;

            object[] again = C2Bag.Objects(C2Bag.Url("https://example.com/2.srt"), "en");
            Assert.AreEqual(AsoK.RES_DUPLICATE, Apply(bag, AsoK.REQ_ADD_SUBTITLE, C2Bag.Ints(Media), null, again));
            object[] fifth = C2Bag.Objects(C2Bag.Url("https://example.com/5.srt"), "en");
            Assert.AreEqual(AsoK.RES_QUEUE_FULL, Apply(bag, AsoK.REQ_ADD_SUBTITLE, C2Bag.Ints(Media), null, fifth));
            Assert.AreEqual(AsoK.SUB_URL_MAX, ((VRCUrl[])bag[AsoK.BAG_SUB_URL]).Length);
            Assert.IsFalse(Touched(bag));
        }

        [Test]
        public void Apply_RemoveSubtitleNamesTheUrlByItsHashSoAResendRemovesNothingElse()
        {
            object[] bag = Instance();
            string[] tracks = { "https://example.com/a.srt", "https://example.com/b.srt", "https://example.com/c.srt" };
            foreach (string track in tracks) Apply(bag, AsoK.REQ_ADD_SUBTITLE, C2Bag.Ints(Media), null, C2Bag.Objects(C2Bag.Url(track), "x"));
            int[] remove = C2Bag.Ints(Media, 0, AsoUrl.Hash(tracks[0]));

            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_REMOVE_SUBTITLE, remove));
            Assert.AreEqual(tracks[1], ((VRCUrl[])bag[AsoK.BAG_SUB_URL])[0].Get());
            Assert.AreEqual(2, ((string[])bag[AsoK.BAG_SUB_LANG]).Length);
            Assert.AreEqual(2, ((int[])bag[AsoK.BAG_SUB_BY]).Length);

            // The tracks moved up, so index 0 of the resend holds another URL.
            Assert.AreEqual(AsoK.RES_STALE, Apply(bag, AsoK.REQ_REMOVE_SUBTITLE, remove));
            Assert.AreEqual(2, ((VRCUrl[])bag[AsoK.BAG_SUB_URL]).Length);
            Assert.AreEqual(AsoK.RES_STALE, Apply(bag, AsoK.REQ_REMOVE_SUBTITLE, C2Bag.Ints(Media, 3, 0)), "an empty index");
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_REMOVE_SUBTITLE, C2Bag.Ints(Media, 1, AsoUrl.Hash(tracks[2]))));
            Assert.AreEqual(tracks[1], ((VRCUrl[])bag[AsoK.BAG_SUB_URL])[0].Get());
            Assert.AreEqual(1, ((VRCUrl[])bag[AsoK.BAG_SUB_URL]).Length);
        }

        [Test]
        public void Apply_SetTitleCleansAndCapsTheText()
        {
            object[] bag = Instance();
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_SET_TITLE, C2Bag.Ints(Media), null, C2Bag.Objects(new string('t', 300))));
            Assert.AreEqual(AsoK.TITLE_MAX, ((string[])bag[AsoK.BAG_S])[AsoK.S_TITLE].Length);
            Assert.IsTrue(Touched(bag));
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_SET_TITLE, C2Bag.Ints(Media), null, C2Bag.Objects(null, null)));
            Assert.AreEqual("", ((string[])bag[AsoK.BAG_S])[AsoK.S_TITLE]);
        }

        private static int Untitled(object[] bag, int seq)
        {
            int id = C2Bag.UserEntryId(A, seq);
            Assert.AreEqual(AsoK.RES_OK, AsoQueue.Enqueue(bag, id, C2Bag.Url(Video), VRCUrl.Empty, "", A, 0, VRCUrl.Empty, ""));
            return id;
        }

        private static int SetQueueTitle(object[] bag, int id, string title)
        {
            C2Bag.I(bag)[AsoK.I_QUEUE_CHANGED] = 0;
            return Apply(bag, AsoK.REQ_SET_TITLE, C2Bag.Ints(Media + 1, id), null, C2Bag.Objects(title));
        }

        private static string QueueTitle(object[] bag, int id) { return ((string[])bag[AsoK.BAG_Q_TITLE])[AsoQueue.IndexOf(bag, id)]; }
        private static bool QueueTouched(object[] bag) { return C2Bag.I(bag)[AsoK.I_QUEUE_CHANGED] != 0; }

        [Test]
        public void Apply_SetTitleOfAWaitingEntryIsDoneOnce()
        {
            object[] bag = Instance();
            int first = Untitled(bag, 1), second = Untitled(bag, 2);
            Assert.AreEqual(AsoK.RES_INVALID, SetQueueTitle(bag, second, " "));
            Assert.AreEqual(AsoK.RES_OK, SetQueueTitle(bag, second, new string('t', 300)));
            Assert.AreEqual(new string('t', AsoK.TITLE_MAX), QueueTitle(bag, second));
            Assert.AreEqual("", QueueTitle(bag, first));
            Assert.IsTrue(QueueTouched(bag));
            Assert.IsFalse(Touched(bag));
            Assert.AreEqual("", ((string[])bag[AsoK.BAG_S])[AsoK.S_TITLE]);

            Assert.AreEqual(AsoK.RES_DUPLICATE, SetQueueTitle(bag, second, "another"));
            Assert.AreEqual(new string('t', AsoK.TITLE_MAX), QueueTitle(bag, second));
            Assert.IsFalse(QueueTouched(bag));
            Assert.AreEqual(AsoK.RES_STALE, SetQueueTitle(bag, second + 1, "gone"));
            Assert.IsFalse(QueueTouched(bag));

            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_PLAY_ENTRY, C2Bag.Ints(Media, second)));
            Assert.AreEqual(new string('t', AsoK.TITLE_MAX), ((string[])bag[AsoK.BAG_S])[AsoK.S_TITLE], "the entry takes its title along");
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_PLAY_ENTRY, C2Bag.Ints(C2Bag.I(bag)[AsoK.I_MEDIA_ID], first)));
            Assert.AreEqual(AsoK.RES_STALE, SetQueueTitle(bag, first, "too late"), "the playing entry no longer waits");
            Assert.AreEqual("", QueueTitle(bag, first));
        }

        [Test]
        public void Apply_SetTitleOfAWaitingEntryKeepsTheLimitsOfTheQueue()
        {
            object[] bag = Instance();
            int id = Untitled(bag, 1);
            Untitled(bag, 2);
            Untitled(bag, 3);
            Untitled(bag, 4);
            Untitled(bag, 5);
            int full = AsoQueue.Bytes(bag) + AsoQueue.SyncBytes("title");
            C2Bag.Cfg(bag)[AsoK.CI_QUEUE_BYTES] = full - 1;
            Assert.AreEqual(AsoK.RES_QUEUE_BYTES, SetQueueTitle(bag, id, "title"));
            Assert.AreEqual("", QueueTitle(bag, id));
            Assert.IsFalse(QueueTouched(bag));
            C2Bag.Cfg(bag)[AsoK.CI_QUEUE_BYTES] = full;
            Assert.AreEqual(AsoK.RES_OK, SetQueueTitle(bag, id, "title"));

            bag = Instance();
            id = Untitled(bag, 1);
            int one = AsoQueue.Bytes(bag) + AsoQueue.SyncBytes("title");
            C2Bag.Cfg(bag)[AsoK.CI_QUEUE_BYTES] = 4 * one - 1;
            Assert.AreEqual(AsoK.RES_QUEUE_BYTES, SetQueueTitle(bag, id, "title"), "one entry may take a quarter");
            C2Bag.Cfg(bag)[AsoK.CI_QUEUE_BYTES] = 4 * one;
            Assert.AreEqual(AsoK.RES_OK, SetQueueTitle(bag, id, "title"));
        }

        // Whoever picks a link wants it tried, also by a client that saw it fail a moment ago.
        [TestCase(AsoK.REQ_PLAY_URL, true)]
        [TestCase(AsoK.REQ_ENQUEUE, false)]
        public void Apply_AStartByAPersonRenewsTheReloadStamp(int kind, bool whilePlaying)
        {
            object[] bag = Instance();
            object[] urls = C2Bag.Objects(C2Bag.Url("https://example.com/again.mp4"), C2Bag.Url(""), "");
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, kind, C2Bag.Ints(kind == AsoK.REQ_ENQUEUE ? C2Bag.UserEntryId(A, 1) : Media), C2Bag.Doubles(-1.0), urls));
            Assert.AreEqual(whilePlaying, C2Bag.I(bag)[AsoK.I_RELOAD_SEQ] != 0, "an entry that waits starts nothing");
            if (whilePlaying) return;

            bag = Instance();
            C2Bag.I(bag)[AsoK.I_PHASE] = AsoK.PHASE_ENDED;
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, kind, C2Bag.Ints(C2Bag.UserEntryId(A, 1)), C2Bag.Doubles(-1.0), urls));
            Assert.AreNotEqual(0, C2Bag.I(bag)[AsoK.I_RELOAD_SEQ], "an entry that starts at once");
        }

        [Test]
        public void Apply_StopAndReloadAll()
        {
            object[] bag = Instance();
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_RELOAD_ALL, C2Bag.Ints(Media)));
            Assert.AreNotEqual(0, C2Bag.I(bag)[AsoK.I_RELOAD_SEQ]);
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_STOP, C2Bag.Ints(Media)));
            Assert.AreEqual(AsoK.PHASE_IDLE, C2Bag.I(bag)[AsoK.I_PHASE]);
            C2Bag.I(bag)[AsoK.I_CORE_CHANGED] = 0;
            int disc = DiscSeq(bag);
            Assert.AreEqual(AsoK.RES_OK, Apply(bag, AsoK.REQ_STOP, C2Bag.Ints(0)));
            Assert.AreEqual(disc, DiscSeq(bag), "a second stop changes nothing");
            Assert.IsFalse(Touched(bag));
        }

        [TestCase(0)]
        [TestCase(24)]
        [TestCase(-1)]
        public void Apply_AnUnknownKindIsInvalid(int kind)
        {
            object[] bag = Instance();
            Assert.AreEqual(AsoK.RES_INVALID, Apply(bag, kind, C2Bag.Ints(Media)));
            Assert.IsFalse(Touched(bag));
        }
    }
}
