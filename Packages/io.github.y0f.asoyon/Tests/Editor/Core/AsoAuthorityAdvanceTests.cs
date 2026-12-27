using System.Collections.Generic;
using Asoyon.Core;
using NUnit.Framework;
using VRC.SDKBase;

namespace Asoyon.Tests
{
    public class AsoAuthorityAdvanceTests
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

        private static int Enqueue(object[] bag, int seq, string url = null)
        {
            int id = C2Bag.UserEntryId(A, seq);
            Assert.AreEqual(AsoK.RES_OK, AsoQueue.Enqueue(bag, id, C2Bag.Url(url ?? Video + "?q" + seq), VRCUrl.Empty, "title " + seq, A, 0, VRCUrl.Empty, ""));
            return id;
        }

        private static int Next(object[] bag)
        {
            return AsoAuthority.Advance(bag, C2Bag.I(bag)[AsoK.I_MEDIA_ID], AsoK.REASON_END, 1);
        }

        private static int Previous(object[] bag)
        {
            return AsoAuthority.Advance(bag, C2Bag.I(bag)[AsoK.I_MEDIA_ID], AsoK.REASON_END, -1);
        }

        private static int Phase(object[] bag) { return C2Bag.I(bag)[AsoK.I_PHASE]; }
        private static int MediaId(object[] bag) { return C2Bag.I(bag)[AsoK.I_MEDIA_ID]; }

        private static void Tracks(object[] bag, int count)
        {
            string[] urls = new string[count];
            for (int i = 0; i < count; i++) urls[i] = "https://example.com/track" + i + ".mp4";
            C2Bag.Playlists(bag, urls);
            C2Bag.I(bag)[AsoK.I_LIST_INDEX] = 0;
            C2Bag.I(bag)[AsoK.I_TRACK_INDEX] = 0;
        }

        [Test]
        public void TwoSkipsIssuedAgainstTheSameMediaAdvanceByOne()
        {
            object[] bag = Instance();
            Tracks(bag, 5);
            Assert.AreEqual(AsoK.RES_OK, AsoAuthority.Advance(bag, Media, AsoK.REASON_END, 1));
            int started = MediaId(bag);
            Assert.AreEqual(1, C2Bag.I(bag)[AsoK.I_TRACK_INDEX]);
            Assert.AreEqual(AsoK.RES_STALE, AsoAuthority.Advance(bag, Media, AsoK.REASON_END, 1));
            Assert.AreEqual(AsoK.RES_STALE, AsoAuthority.Advance(bag, Media, AsoK.REASON_FAIL, 1));
            Assert.AreEqual(started, MediaId(bag));
            Assert.AreEqual(1, C2Bag.I(bag)[AsoK.I_TRACK_INDEX]);
            Assert.AreEqual(1, C2Bag.HistoryIds(bag).Length);
        }

        [Test]
        public void Advance_LogsTheReasonAndTheDirectionOnceForEachMediaItStarts()
        {
            object[] bag = ThreePlayed();
            C2Bag.ClearCommands(bag);
            Assert.AreEqual(AsoK.RES_OK, Previous(bag));
            AdvanceLogged(bag, AsoK.REASON_END, -1.0);
            Assert.AreEqual(AsoK.RES_OK, AsoAuthority.Advance(bag, MediaId(bag), AsoK.REASON_FAIL, 1));
            AdvanceLogged(bag, AsoK.REASON_FAIL, 1.0);
            Assert.AreEqual(AsoK.RES_STALE, AsoAuthority.Advance(bag, Media, AsoK.REASON_END, 1));
            Assert.AreEqual(AsoK.RES_OK, Next(bag));
            Assert.AreEqual(AsoK.PHASE_ENDED, Phase(bag));
            Assert.AreEqual(0, C2Bag.Commands(bag, AsoK.CMD_LOG).Count, "neither a stale request nor the end of the last media starts anything");
        }

        private static void AdvanceLogged(object[] bag, int reason, double direction)
        {
            Assert.AreEqual(new[] { AsoK.LOG_INFO, AsoK.LC_MEDIA_ADVANCE, reason }, C2Bag.Single(bag, AsoK.CMD_LOG));
            int[] cmd = (int[])bag[AsoK.BAG_CMD_I];
            for (int i = 0; i < C2Bag.I(bag)[AsoK.I_CMD_COUNT]; i++)
            {
                if (cmd[i * 4] == AsoK.CMD_LOG) Assert.AreEqual(direction, ((double[])bag[AsoK.BAG_CMD_D])[i]);
            }
            C2Bag.ClearCommands(bag);
        }

        [Test]
        public void Advance_WithNothingNextEndsAndLeavesTheAnchorAlone()
        {
            object[] bag = Instance();
            int[] bi = C2Bag.I(bag);
            bi[AsoK.I_FLAGS] |= AsoK.F_PAUSED | AsoK.F_START_PENDING;
            double anchor = C2Bag.D(bag)[AsoK.D_ANCHOR_SERVER];
            C2Bag.D(bag)[AsoK.D_ANCHOR_MEDIA] = 590.0;

            Assert.AreEqual(AsoK.RES_OK, Next(bag));

            Assert.AreEqual(AsoK.PHASE_ENDED, Phase(bag));
            Assert.AreEqual(Media, MediaId(bag), "the media stays, so a replay is possible");
            Assert.AreEqual(anchor, C2Bag.D(bag)[AsoK.D_ANCHOR_SERVER], "clients keep their last frame");
            Assert.AreEqual(590.0, C2Bag.D(bag)[AsoK.D_ANCHOR_MEDIA]);
            Assert.IsFalse(C2Bag.Flag(bag, AsoK.F_PAUSED));
            Assert.IsFalse(C2Bag.Flag(bag, AsoK.F_START_PENDING));
            Assert.AreNotEqual(Disc, bi[AsoK.I_DISC_SEQ]);
            Assert.AreNotEqual(0, bi[AsoK.I_CORE_CHANGED]);
            Assert.AreEqual(AsoK.FAIL_NONE, bi[AsoK.I_FAIL_REASON]);
            Assert.AreEqual(0, bi[AsoK.I_FAIL_STREAK]);
        }

        [Test]
        public void Advance_AFailureWithNothingNextIsFailedWithTheMostFrequentClass()
        {
            object[] bag = Instance();
            C2Bag.Roster(bag, Me, A, B, 8, 9);
            C2Bag.Tally(bag, Me, AsoK.REP_FAILED, AsoK.FAIL_TIMEOUT);
            C2Bag.Tally(bag, A, AsoK.REP_FAILED, AsoK.FAIL_BLOCKED);
            C2Bag.Tally(bag, B, AsoK.REP_FAILED, AsoK.FAIL_BLOCKED);
            C2Bag.Tally(bag, 8, AsoK.REP_FAILED, AsoK.FAIL_INVALID);
            C2Bag.Tally(bag, 9, AsoK.REP_FAILED, AsoK.FAIL_INVALID);
            C2Bag.SetRs(bag, 9, AsoK.RS_FLAGS, AsoK.RF_SUSPENDED);

            Assert.AreEqual(AsoK.RES_OK, AsoAuthority.Advance(bag, Media, AsoK.REASON_FAIL, 1));

            Assert.AreEqual(AsoK.PHASE_FAILED, Phase(bag));
            Assert.AreEqual(AsoK.FAIL_BLOCKED, C2Bag.I(bag)[AsoK.I_FAIL_REASON]);
            Assert.AreEqual(1, C2Bag.I(bag)[AsoK.I_FAIL_STREAK]);
            Assert.AreEqual(1, C2Bag.HistoryIds(bag).Length);
            Assert.AreNotEqual(0, ((byte[])bag[AsoK.BAG_H_FLAGS])[0] & AsoK.EF_FAILED, "an entry that nobody could play carries the failed flag");
        }

        [Test]
        public void Advance_TheFirstWaitingEntryIsMarkedAndStaysInTheQueueWhileItPlays()
        {
            object[] bag = Instance();
            int[] bi = C2Bag.I(bag);
            int first = Enqueue(bag, 1);
            int second = Enqueue(bag, 2);

            Assert.AreEqual(AsoK.RES_OK, Next(bag));
            Assert.AreEqual(first, bi[AsoK.I_ENTRY_ID]);
            Assert.AreEqual(first, bi[AsoK.I_QPLAYING_ID]);
            Assert.AreEqual(new[] { first, second }, C2Bag.QueueIds(bag));
            Assert.AreEqual(Video + "?q1", C2Bag.MainUrl(bag));
            Assert.AreEqual(A, bi[AsoK.I_ADDED_BY]);
            Assert.AreEqual(AsoK.PHASE_LOADING, Phase(bag));
            Assert.AreNotEqual(0, bi[AsoK.I_QUEUE_CHANGED]);

            Assert.AreEqual(AsoK.RES_OK, Next(bag));
            Assert.AreEqual(second, bi[AsoK.I_ENTRY_ID]);
            Assert.AreEqual(second, bi[AsoK.I_QPLAYING_ID]);
            Assert.AreEqual(new[] { second }, C2Bag.QueueIds(bag), "the entry that played is released when its media is left");

            Assert.AreEqual(AsoK.RES_OK, Next(bag));
            Assert.AreEqual(AsoK.PHASE_ENDED, Phase(bag));
            Assert.AreEqual(0, bi[AsoK.I_QPLAYING_ID]);
            Assert.AreEqual(0, C2Bag.QueueIds(bag).Length);
        }

        [Test]
        public void Advance_AQueueEntryStartsAtTheTimeInItsUrl()
        {
            object[] bag = Instance();
            Enqueue(bag, 1, Video + "?t=90");
            Next(bag);
            Assert.AreEqual(90.0, C2Bag.D(bag)[AsoK.D_ANCHOR_MEDIA]);
        }

        [Test]
        public void AMarkOnAnotherEntrySurvivesAndThatEntryPlaysNextBeforeAnyWaitingOne()
        {
            object[] bag = Instance();
            int[] bi = C2Bag.I(bag);
            int waiting = Enqueue(bag, 1);
            int owed = Enqueue(bag, 2);
            // After a takeover: the queue marks `owed` as started, but this core never played it.
            bi[AsoK.I_QPLAYING_ID] = owed;
            bi[AsoK.I_ENTRY_ID] = 0;

            AsoAuthority.LeaveCurrent(bag, false, false);
            Assert.AreEqual(owed, bi[AsoK.I_QPLAYING_ID]);
            Assert.AreEqual(new[] { waiting, owed }, C2Bag.QueueIds(bag));

            Assert.AreEqual(AsoK.RES_OK, Next(bag));
            Assert.AreEqual(owed, bi[AsoK.I_ENTRY_ID], "it cannot be skipped by the first waiting entry");
            Assert.AreEqual(owed, bi[AsoK.I_QPLAYING_ID]);
            Assert.AreEqual(new[] { waiting, owed }, C2Bag.QueueIds(bag));

            Assert.AreEqual(AsoK.RES_OK, Next(bag));
            Assert.AreEqual(waiting, bi[AsoK.I_ENTRY_ID], "and it is played exactly once");
            Assert.AreEqual(new[] { waiting }, C2Bag.QueueIds(bag));
        }

        [Test]
        public void AMarkThatNamesAnEntryThatIsGoneIsCleared()
        {
            object[] bag = Instance();
            int[] bi = C2Bag.I(bag);
            int waiting = Enqueue(bag, 1);
            bi[AsoK.I_QPLAYING_ID] = 4711;
            Assert.AreEqual(AsoK.RES_OK, Next(bag));
            Assert.AreEqual(waiting, bi[AsoK.I_ENTRY_ID]);
            Assert.AreEqual(waiting, bi[AsoK.I_QPLAYING_ID]);
        }

        [Test]
        public void LeaveCurrent_PushesTheHistoryOncePerMedia()
        {
            object[] bag = Instance();
            int[] bi = C2Bag.I(bag);
            AsoAuthority.LeaveCurrent(bag, false, false);
            Assert.AreEqual(1, C2Bag.HistoryIds(bag).Length);
            Assert.AreEqual(Media, bi[AsoK.I_HLAST_MEDIA_ID]);
            Assert.AreNotEqual(0, bi[AsoK.I_HISTORY_CHANGED]);

            bi[AsoK.I_HISTORY_CHANGED] = 0;
            AsoAuthority.LeaveCurrent(bag, false, false);
            Assert.AreEqual(1, C2Bag.HistoryIds(bag).Length);
            Assert.AreEqual(0, bi[AsoK.I_HISTORY_CHANGED]);
        }

        [TestCase(AsoK.PHASE_IDLE)]
        [TestCase(AsoK.PHASE_ENDED)]
        [TestCase(AsoK.PHASE_FAILED)]
        public void LeaveCurrent_MediaThatIsNotLoadingOrPlayingIsNotPushed(int phase)
        {
            object[] bag = Instance();
            C2Bag.I(bag)[AsoK.I_PHASE] = phase;
            AsoAuthority.LeaveCurrent(bag, false, false);
            Assert.AreEqual(0, C2Bag.HistoryIds(bag).Length);
        }

        [Test]
        public void LeaveCurrent_KeepingTheQueueRecordsTheMediaAndLeavesTheMark()
        {
            object[] bag = Instance();
            int[] bi = C2Bag.I(bag);
            int playing = Enqueue(bag, 1);
            bi[AsoK.I_ENTRY_ID] = playing;
            bi[AsoK.I_QPLAYING_ID] = playing;
            AsoAuthority.LeaveCurrent(bag, false, true);
            Assert.AreEqual(1, C2Bag.HistoryIds(bag).Length);
            Assert.AreEqual(playing, bi[AsoK.I_QPLAYING_ID]);
            Assert.AreEqual(new[] { playing }, C2Bag.QueueIds(bag));
            Assert.AreEqual(0, bi[AsoK.I_QUEUE_CHANGED]);
        }

        [Test]
        public void Advance_ThePlaylistContinuesWhenTheQueueIsEmpty()
        {
            object[] bag = Instance();
            int[] bi = C2Bag.I(bag);
            Tracks(bag, 3);
            int queued = Enqueue(bag, 1);

            Next(bag);
            Assert.AreEqual(queued, bi[AsoK.I_ENTRY_ID], "the queue has priority over the playlist");
            Assert.AreEqual(0, bi[AsoK.I_TRACK_INDEX]);

            Next(bag);
            Assert.AreEqual(1, bi[AsoK.I_TRACK_INDEX]);
            Assert.AreEqual("https://example.com/track1.mp4", C2Bag.MainUrl(bag));
            Assert.AreEqual(AsoQueue.PlaylistEntryId(0, 1), bi[AsoK.I_ENTRY_ID]);
            Assert.AreEqual(-1, bi[AsoK.I_ADDED_BY]);
            Assert.AreEqual(0, bi[AsoK.I_QPLAYING_ID]);

            Next(bag);
            Assert.AreEqual(2, bi[AsoK.I_TRACK_INDEX]);
            Next(bag);
            Assert.AreEqual(AsoK.PHASE_ENDED, Phase(bag), "the end of the list without repeat-all");
            Assert.AreEqual(2, bi[AsoK.I_TRACK_INDEX]);
        }

        [Test]
        public void Advance_RepeatAllWrapsThePlaylist()
        {
            object[] bag = Instance();
            int[] bi = C2Bag.I(bag);
            Tracks(bag, 2);
            bi[AsoK.I_TRACK_INDEX] = 1;
            bi[AsoK.I_FLAGS] |= AsoK.REPEAT_ALL << AsoK.F_REPEAT_SHIFT;
            Assert.AreEqual(AsoK.RES_OK, Next(bag));
            Assert.AreEqual(0, bi[AsoK.I_TRACK_INDEX]);
            Assert.AreEqual(AsoK.PHASE_LOADING, Phase(bag));
        }

        private static void RepeatAll(object[] bag)
        {
            C2Bag.I(bag)[AsoK.I_FLAGS] |= AsoK.REPEAT_ALL << AsoK.F_REPEAT_SHIFT;
        }

        [Test]
        public void Advance_RepeatAllStartsASingleVideoAgain()
        {
            object[] bag = Instance();
            RepeatAll(bag);
            string url = C2Bag.MainUrl(bag);
            Assert.AreEqual(AsoK.RES_OK, Next(bag));
            Assert.AreEqual(AsoK.PHASE_LOADING, Phase(bag));
            Assert.AreNotEqual(Media, MediaId(bag));
            Assert.AreEqual(url, C2Bag.MainUrl(bag));
            Assert.AreEqual(0, C2Bag.HistoryIds(bag).Length, "one video that goes round does not fill the history");
        }

        [Test]
        public void Advance_RepeatAllPlaysTheQueueRound()
        {
            object[] bag = Instance();
            int[] bi = C2Bag.I(bag);
            C2Bag.Cfg(bag)[AsoK.CI_QUEUE_PER_PLAYER] = 2;
            int first = Enqueue(bag, 1);
            int second = Enqueue(bag, 2);
            Next(bag);
            RepeatAll(bag);

            Next(bag);
            int[] ids = C2Bag.QueueIds(bag);
            Assert.AreEqual(second, bi[AsoK.I_ENTRY_ID]);
            Assert.AreEqual(2, ids.Length);
            Assert.AreEqual(second, ids[0]);
            Assert.AreNotEqual(first, ids[1], "an id in the history is not used again");

            Next(bag);
            Assert.AreEqual(ids[1], bi[AsoK.I_ENTRY_ID]);
            Assert.AreEqual(Video + "?q1", C2Bag.MainUrl(bag));
            Assert.AreEqual(A, bi[AsoK.I_ADDED_BY]);
            Assert.AreEqual(2, C2Bag.QueueIds(bag).Length);
        }

        [Test]
        public void Advance_RepeatAllPlaysTheOnlyQueueEntryAgain()
        {
            object[] bag = Instance();
            Enqueue(bag, 1);
            Next(bag);
            RepeatAll(bag);
            Next(bag);
            Assert.AreEqual(AsoK.PHASE_LOADING, Phase(bag));
            Assert.AreEqual(Video + "?q1", C2Bag.MainUrl(bag));
            Assert.AreEqual(1, C2Bag.QueueIds(bag).Length);
            Assert.AreEqual(C2Bag.QueueIds(bag)[0], C2Bag.I(bag)[AsoK.I_QPLAYING_ID]);
        }

        [TestCase(AsoK.REASON_SKIP)]
        [TestCase(AsoK.REASON_FAIL)]
        public void Advance_RepeatAllDoesNotKeepWhatWasSkippedOrFailed(int reason)
        {
            object[] bag = Instance();
            RepeatAll(bag);
            Enqueue(bag, 1);
            AsoAuthority.Advance(bag, MediaId(bag), reason, 1);
            Assert.AreEqual(Video + "?q1", C2Bag.MainUrl(bag));
            AsoAuthority.Advance(bag, MediaId(bag), reason, 1);
            Assert.AreEqual(0, C2Bag.QueueIds(bag).Length);
            Assert.AreEqual(reason == AsoK.REASON_FAIL ? AsoK.PHASE_FAILED : AsoK.PHASE_ENDED, Phase(bag));
        }

        // One round from the track on screen, whether shuffle goes on during it or it is picked with shuffle on.
        [Test]
        public void Advance_AShuffledPlaylistPlaysEveryTrackFromTheCurrentOne([Values(false, true)] bool picked, [Values(0, 4, 9)] int track)
        {
            for (int rng = 1; rng <= 50; rng++)
            {
                object[] bag = Instance();
                Tracks(bag, 10);
                C2Bag.I(bag)[AsoK.I_RNG] = rng;
                if (picked) AsoAuthority.EditShuffle(bag, true);
                Assert.AreEqual(AsoK.RES_OK, AsoAuthority.Apply(bag, A, AsoK.REQ_PLAY_TRACK, C2Bag.Ints(Media, 0, track), C2Bag.Doubles(), C2Bag.Objects()));
                if (!picked) AsoAuthority.EditShuffle(bag, true);
                bool[] played = new bool[10];
                played[track] = true;
                for (int i = 1; i < 10; i++)
                {
                    Next(bag);
                    int now = C2Bag.I(bag)[AsoK.I_TRACK_INDEX];
                    Assert.IsFalse(played[now], "rng " + rng + ": the playlist stops after " + i + " of 10 tracks");
                    played[now] = true;
                }
                Next(bag);
                Assert.AreEqual(AsoK.PHASE_ENDED, Phase(bag), "rng " + rng);
            }
        }

        // The play button after a stop picks the stopped track.
        [Test]
        public void Advance_AShuffledRoundGoesOnAfterAStop()
        {
            for (int rng = 1; rng <= 50; rng++)
            {
                object[] bag = Instance();
                Tracks(bag, 10);
                C2Bag.I(bag)[AsoK.I_RNG] = rng;
                AsoAuthority.EditShuffle(bag, true);
                Assert.AreEqual(AsoK.RES_OK, AsoAuthority.Apply(bag, A, AsoK.REQ_PLAY_TRACK, C2Bag.Ints(C2Bag.I(bag)[AsoK.I_MEDIA_ID], 0, 3), C2Bag.Doubles(), C2Bag.Objects()));
                HashSet<int> played = new HashSet<int> { 3 };
                for (int i = 1; i < 10; i++)
                {
                    if (i == 5)
                    {
                        Assert.AreEqual(AsoK.RES_OK, AsoAuthority.Apply(bag, A, AsoK.REQ_STOP, C2Bag.Ints(C2Bag.I(bag)[AsoK.I_MEDIA_ID]), C2Bag.Doubles(), C2Bag.Objects()));
                        Assert.AreEqual(AsoK.PHASE_IDLE, Phase(bag));
                        Assert.AreEqual(AsoK.RES_OK, AsoAuthority.Apply(bag, A, AsoK.REQ_PLAY_TRACK, C2Bag.Ints(C2Bag.I(bag)[AsoK.I_MEDIA_ID], 0, C2Bag.I(bag)[AsoK.I_TRACK_INDEX]), C2Bag.Doubles(), C2Bag.Objects()));
                    }
                    Next(bag);
                    Assert.IsTrue(played.Add(C2Bag.I(bag)[AsoK.I_TRACK_INDEX]), "rng " + rng + ": a track plays twice");
                }
                Next(bag);
                Assert.AreEqual(AsoK.PHASE_ENDED, Phase(bag), "rng " + rng);
            }
        }

        [Test]
        public void Advance_EveryShuffledRoundOfRepeatAllPlaysEveryTrack([Values(2, 3, 5, 10)] int count)
        {
            for (int rng = 1; rng <= 50; rng++)
            {
                object[] bag = Instance();
                Tracks(bag, count);
                C2Bag.I(bag)[AsoK.I_RNG] = rng;
                RepeatAll(bag);
                AsoAuthority.EditShuffle(bag, true);
                Assert.AreEqual(AsoK.RES_OK, AsoAuthority.Apply(bag, A, AsoK.REQ_PLAY_TRACK, C2Bag.Ints(C2Bag.I(bag)[AsoK.I_MEDIA_ID], 0, 0), C2Bag.Doubles(), C2Bag.Objects()));
                int last = -1;
                for (int round = 0; round < 20; round++)
                {
                    HashSet<int> played = new HashSet<int>();
                    for (int i = 0; i < count; i++)
                    {
                        int now = C2Bag.I(bag)[AsoK.I_TRACK_INDEX];
                        Assert.AreNotEqual(last, now, "rng " + rng + ": a track plays twice in a row");
                        Assert.IsTrue(played.Add(now), "rng " + rng + ", round " + round + ": a track is missing");
                        last = now;
                        Next(bag);
                    }
                }
            }
        }

        [Test]
        public void Autoplay_AShuffledPlaylistDrawsItsOrder()
        {
            bool[] first = new bool[10];
            for (int rng = 1; rng <= 200; rng++)
            {
                object[] bag = Instance();
                Tracks(bag, 10);
                C2Bag.Cfg(bag)[AsoK.CI_AUTOPLAY] = 2;
                C2Bag.Cfg(bag)[AsoK.CI_AUTOPLAY_LIST] = 0;
                C2Bag.I(bag)[AsoK.I_RNG] = rng;
                C2Bag.I(bag)[AsoK.I_FLAGS] |= AsoK.F_SHUFFLE;
                C2Bag.I(bag)[AsoK.I_PHASE] = AsoK.PHASE_IDLE;
                AsoAuthority.Autoplay(bag);
                first[C2Bag.I(bag)[AsoK.I_TRACK_INDEX]] = true;
            }
            CollectionAssert.DoesNotContain(first, false, "every track can be the first");
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(5)]
        public void Advance_AShuffledPlaylistOnRepeatAllNeverRunsOut(int tracks)
        {
            object[] bag = Instance();
            int[] bi = C2Bag.I(bag);
            Tracks(bag, tracks);
            bi[AsoK.I_FLAGS] |= AsoK.F_SHUFFLE | (AsoK.REPEAT_ALL << AsoK.F_REPEAT_SHIFT);
            bi[AsoK.I_SHUFFLE_SEED] = 0x1234567;
            int[] played = new int[tracks];
            int reseeds = 0;
            for (int i = 0; i < 6 * tracks; i++)
            {
                int before = bi[AsoK.I_TRACK_INDEX];
                int seed = bi[AsoK.I_SHUFFLE_SEED];
                Assert.AreEqual(AsoK.RES_OK, Next(bag));
                Assert.AreEqual(AsoK.PHASE_LOADING, Phase(bag), "advance " + i);
                int track = bi[AsoK.I_TRACK_INDEX];
                Assert.GreaterOrEqual(track, 0);
                Assert.Less(track, tracks);
                Assert.AreNotEqual(before, track, "no track twice in a row");
                Assert.AreEqual("https://example.com/track" + track + ".mp4", C2Bag.MainUrl(bag));
                played[track]++;
                if (bi[AsoK.I_SHUFFLE_SEED] != seed) reseeds++;
            }
            foreach (int count in played) Assert.Greater(count, 0);
            Assert.GreaterOrEqual(reseeds, 4, "every pass ends with a new order");
        }

        [Test]
        public void Advance_APlaylistOfDeadLinksIsNotWalkedForEver()
        {
            object[] bag = Instance();
            int[] bi = C2Bag.I(bag);
            Tracks(bag, 20);
            bi[AsoK.I_FLAGS] |= AsoK.REPEAT_ALL << AsoK.F_REPEAT_SHIFT;
            for (int i = 0; i < 4; i++)
            {
                Assert.AreEqual(AsoK.RES_OK, AsoAuthority.Advance(bag, MediaId(bag), AsoK.REASON_FAIL, 1));
                Assert.AreEqual(AsoK.PHASE_LOADING, Phase(bag), "failure " + (i + 1));
            }
            Assert.AreEqual(4, bi[AsoK.I_FAIL_STREAK]);
            Assert.AreEqual(AsoK.RES_OK, AsoAuthority.Advance(bag, MediaId(bag), AsoK.REASON_FAIL, 1));
            Assert.AreEqual(AsoK.PHASE_FAILED, Phase(bag), "the fifth failure in a row stops the walk");
            Assert.AreEqual(4, bi[AsoK.I_TRACK_INDEX]);
        }

        [Test]
        public void Advance_AShortPlaylistStopsAfterOneFailedPass()
        {
            object[] bag = Instance();
            Tracks(bag, 2);
            C2Bag.I(bag)[AsoK.I_FLAGS] |= AsoK.REPEAT_ALL << AsoK.F_REPEAT_SHIFT;
            AsoAuthority.Advance(bag, MediaId(bag), AsoK.REASON_FAIL, 1);
            Assert.AreEqual(AsoK.PHASE_LOADING, Phase(bag));
            AsoAuthority.Advance(bag, MediaId(bag), AsoK.REASON_FAIL, 1);
            Assert.AreEqual(AsoK.PHASE_FAILED, Phase(bag));
        }

        [Test]
        public void Advance_AnOrdinaryEndResetsTheFailStreakAndAQueueEntryIgnoresIt()
        {
            object[] bag = Instance();
            int[] bi = C2Bag.I(bag);
            Tracks(bag, 20);
            bi[AsoK.I_FAIL_STREAK] = 9;
            Enqueue(bag, 1);
            AsoAuthority.Advance(bag, MediaId(bag), AsoK.REASON_FAIL, 1);
            Assert.AreEqual(AsoK.PHASE_LOADING, Phase(bag), "a queued entry is always tried");
            Assert.AreEqual(10, bi[AsoK.I_FAIL_STREAK]);
            Next(bag);
            Assert.AreEqual(0, bi[AsoK.I_FAIL_STREAK]);
            Assert.AreEqual(AsoK.PHASE_LOADING, Phase(bag));
        }

        [Test]
        public void Advance_NextInEndedTwiceKeepsTheHistoryEntryOnce()
        {
            object[] bag = Instance();
            Next(bag);
            Assert.AreEqual(AsoK.PHASE_ENDED, Phase(bag));
            Assert.AreEqual(1, C2Bag.HistoryIds(bag).Length);
            Assert.AreEqual(AsoK.RES_OK, Next(bag));
            Assert.AreEqual(AsoK.RES_OK, Next(bag));
            Assert.AreEqual(1, C2Bag.HistoryIds(bag).Length);
            Assert.AreEqual(AsoK.PHASE_ENDED, Phase(bag));
        }

        [Test]
        public void Advance_ASecondNextAtTheEndChangesNothing()
        {
            object[] bag = Instance();
            int[] bi = C2Bag.I(bag);
            Next(bag);
            Assert.AreEqual(AsoK.PHASE_ENDED, Phase(bag));
            int disc = bi[AsoK.I_DISC_SEQ];
            bi[AsoK.I_CORE_CHANGED] = 0;

            Assert.AreEqual(AsoK.RES_OK, Next(bag), "the media id stays, so a resent cold Advance passes expectMediaId");

            Assert.AreEqual(disc, bi[AsoK.I_DISC_SEQ]);
            Assert.AreEqual(0, bi[AsoK.I_CORE_CHANGED], "no second write for one request");
        }

        [Test]
        public void Advance_PreviousWithoutAnEarlierEntryIsUnsupportedBeforeAnythingChanges()
        {
            object[] bag = Instance();
            C2Bag.Cfg(bag)[AsoK.CI_HISTORY_CAP] = 0;
            int[] before = (int[])C2Bag.I(bag).Clone();
            Assert.AreEqual(AsoK.RES_UNSUPPORTED, Previous(bag));
            Assert.AreEqual(before, C2Bag.I(bag));

            object[] first = Instance();
            Assert.AreEqual(AsoK.RES_UNSUPPORTED, Previous(first), "the first media of the instance has nothing before it");
            Assert.AreEqual(0, C2Bag.HistoryIds(first).Length);
            Assert.AreEqual(Media, MediaId(first));
        }

        // Plays three URLs in a row; the history then holds the first two, newest first.
        private static object[] ThreePlayed()
        {
            object[] bag = Instance();
            for (int i = 1; i <= 3; i++)
            {
                object[] urls = C2Bag.Objects(C2Bag.Url(Video + "?" + i), VRCUrl.Empty);
                Assert.AreEqual(AsoK.RES_OK, AsoAuthority.Apply(bag, A, AsoK.REQ_PLAY_URL, C2Bag.Ints(MediaId(bag), 0), C2Bag.Doubles(-1.0), urls));
                C2Bag.Pass(bag, 20.0);
            }
            return bag;
        }

        [Test]
        public void Advance_PreviousWalksBackThroughTheHistoryAndNextWalksForwardAgain()
        {
            object[] bag = ThreePlayed();
            int[] bi = C2Bag.I(bag);
            Assert.AreEqual(3, C2Bag.HistoryIds(bag).Length);

            Assert.AreEqual(AsoK.RES_OK, Previous(bag));
            Assert.AreEqual(Video + "?2", C2Bag.MainUrl(bag));
            Assert.AreEqual(1, bi[AsoK.I_HIST_CURSOR]);
            Assert.AreEqual(4, C2Bag.HistoryIds(bag).Length, "the media that was playing is recorded");
            Assert.AreEqual(0.0, C2Bag.D(bag)[AsoK.D_ANCHOR_MEDIA]);

            Assert.AreEqual(AsoK.RES_OK, Previous(bag));
            Assert.AreEqual(Video + "?1", C2Bag.MainUrl(bag), "the second press goes one further back");
            Assert.AreEqual(2, bi[AsoK.I_HIST_CURSOR]);
            Assert.AreEqual(4, C2Bag.HistoryIds(bag).Length, "media started by Previous is not pushed when it is left");

            Assert.AreEqual(AsoK.RES_OK, Next(bag));
            Assert.AreEqual(Video + "?2", C2Bag.MainUrl(bag));
            Assert.AreEqual(1, bi[AsoK.I_HIST_CURSOR]);
            Assert.AreEqual(AsoK.RES_OK, Next(bag));
            Assert.AreEqual(Video + "?3", C2Bag.MainUrl(bag));
            Assert.AreEqual(0, bi[AsoK.I_HIST_CURSOR]);
            Assert.AreEqual(4, C2Bag.HistoryIds(bag).Length);

            Assert.AreEqual(AsoK.RES_OK, Next(bag));
            Assert.AreEqual(-1, bi[AsoK.I_HIST_CURSOR], "the cursor reached the newest entry: an ordinary advance");
            Assert.AreEqual(AsoK.PHASE_ENDED, Phase(bag));
        }

        [Test]
        public void Advance_PreviousAtTheOldestEntryIsUnsupported()
        {
            object[] bag = ThreePlayed();
            Assert.AreEqual(AsoK.RES_OK, Previous(bag));
            Assert.AreEqual(AsoK.RES_OK, Previous(bag));
            Assert.AreEqual(AsoK.RES_OK, Previous(bag));
            Assert.AreEqual("https://example.com/current.mp4", C2Bag.MainUrl(bag));
            int oldest = MediaId(bag);
            Assert.AreEqual(AsoK.RES_UNSUPPORTED, Previous(bag));
            Assert.AreEqual(oldest, MediaId(bag));
        }

        private static string HistoryUrl(object[] bag, int index) { return ((VRCUrl[])bag[AsoK.BAG_H_MAIN])[index].Get(); }

        [Test]
        public void Advance_PreviousPlaysTheEntryThatItsOwnPushEvicts()
        {
            object[] bag = Instance();
            int[] bi = C2Bag.I(bag);
            C2Bag.Cfg(bag)[AsoK.CI_HISTORY_CAP] = 1;
            object[] urls = C2Bag.Objects(C2Bag.Url(Video + "?1"), VRCUrl.Empty);
            Assert.AreEqual(AsoK.RES_OK, AsoAuthority.Apply(bag, A, AsoK.REQ_PLAY_URL, C2Bag.Ints(Media, 0), C2Bag.Doubles(-1.0), urls));
            Assert.AreEqual("https://example.com/current.mp4", HistoryUrl(bag, 0));
            int playing = MediaId(bag);

            Assert.AreEqual(AsoK.RES_OK, Previous(bag));
            Assert.AreEqual("https://example.com/current.mp4", C2Bag.MainUrl(bag));
            Assert.AreNotEqual(playing, MediaId(bag));
            Assert.AreEqual(AsoK.PHASE_LOADING, Phase(bag));
            Assert.AreEqual(1, C2Bag.HistoryIds(bag).Length);
            Assert.AreEqual(Video + "?1", HistoryUrl(bag, 0));
            Assert.AreEqual(0, bi[AsoK.I_HIST_CURSOR], "the entry is gone from the history: the cursor rests on the oldest one");

            int oldest = MediaId(bag);
            Assert.AreEqual(AsoK.RES_UNSUPPORTED, Previous(bag));
            Assert.AreEqual(oldest, MediaId(bag));
            Assert.AreEqual(Video + "?1", HistoryUrl(bag, 0));

            Assert.AreEqual(AsoK.RES_OK, Next(bag));
            Assert.AreEqual(-1, bi[AsoK.I_HIST_CURSOR]);
            Assert.AreEqual(AsoK.PHASE_ENDED, Phase(bag));
            Assert.AreEqual(Video + "?1", HistoryUrl(bag, 0), "media started by Previous is not pushed when it is left");
        }

        [Test]
        public void Advance_PreviousWithAHistoryOfTwoKeepsItsEntry()
        {
            object[] bag = Instance();
            int[] bi = C2Bag.I(bag);
            C2Bag.Cfg(bag)[AsoK.CI_HISTORY_CAP] = 2;
            for (int i = 1; i <= 2; i++)
            {
                object[] urls = C2Bag.Objects(C2Bag.Url(Video + "?" + i), VRCUrl.Empty);
                Assert.AreEqual(AsoK.RES_OK, AsoAuthority.Apply(bag, A, AsoK.REQ_PLAY_URL, C2Bag.Ints(MediaId(bag), 0), C2Bag.Doubles(-1.0), urls));
            }
            Assert.AreEqual(AsoK.RES_OK, Previous(bag));
            Assert.AreEqual(Video + "?1", C2Bag.MainUrl(bag));
            Assert.AreEqual(1, bi[AsoK.I_HIST_CURSOR]);
            Assert.AreEqual(Video + "?2", HistoryUrl(bag, 0));
            Assert.AreEqual(Video + "?1", HistoryUrl(bag, 1));
            Assert.AreEqual(AsoK.RES_UNSUPPORTED, Previous(bag), "the push evicted the oldest entry");
            Assert.AreEqual(AsoK.RES_OK, Next(bag));
            Assert.AreEqual(Video + "?2", C2Bag.MainUrl(bag));
            Assert.AreEqual(0, bi[AsoK.I_HIST_CURSOR]);
        }

        [Test]
        public void Advance_PreviousKeepsWhatTheHistoryEntryCarries()
        {
            object[] bag = Instance();
            C2Bag.Cfg(bag)[AsoK.CI_HISTORY_CAP] = 1;
            int id = Enqueue(bag, 1, Video + "?t=40");
            Assert.AreEqual(AsoK.RES_OK, Next(bag));
            Assert.AreEqual(AsoK.RES_OK, Next(bag));
            Assert.AreEqual(AsoK.PHASE_ENDED, Phase(bag));
            object[] urls = C2Bag.Objects(C2Bag.Url(Video + "?2"), VRCUrl.Empty);
            Assert.AreEqual(AsoK.RES_OK, AsoAuthority.Apply(bag, B, AsoK.REQ_PLAY_URL, C2Bag.Ints(MediaId(bag), 0), C2Bag.Doubles(-1.0), urls));
            Assert.AreEqual(id, C2Bag.HistoryIds(bag)[0]);

            Assert.AreEqual(AsoK.RES_OK, Previous(bag));
            Assert.AreEqual(Video + "?t=40", C2Bag.MainUrl(bag));
            Assert.AreEqual(id, C2Bag.I(bag)[AsoK.I_ENTRY_ID]);
            Assert.AreEqual(A, C2Bag.I(bag)[AsoK.I_ADDED_BY]);
            Assert.AreEqual("title 1", ((string[])bag[AsoK.BAG_S])[AsoK.S_TITLE]);
            Assert.AreEqual(0.0, C2Bag.D(bag)[AsoK.D_ANCHOR_MEDIA], "a history entry starts at 0");
        }

        [Test]
        public void Advance_AnyOtherPlayResetsTheHistoryCursor()
        {
            object[] bag = ThreePlayed();
            Previous(bag);
            Assert.AreEqual(1, C2Bag.I(bag)[AsoK.I_HIST_CURSOR]);
            object[] urls = C2Bag.Objects(C2Bag.Url(Video + "?fresh"), VRCUrl.Empty);
            AsoAuthority.Apply(bag, A, AsoK.REQ_PLAY_URL, C2Bag.Ints(MediaId(bag), 0), C2Bag.Doubles(-1.0), urls);
            Assert.AreEqual(-1, C2Bag.I(bag)[AsoK.I_HIST_CURSOR]);
        }

        [Test]
        public void Advance_PreviousFromEndedGoesToTheMediaBeforeTheOneThatEnded()
        {
            object[] bag = ThreePlayed();
            Next(bag);
            Assert.AreEqual(AsoK.PHASE_ENDED, Phase(bag));
            Assert.AreEqual(4, C2Bag.HistoryIds(bag).Length);
            Assert.AreEqual(AsoK.RES_OK, Previous(bag));
            Assert.AreEqual(Video + "?2", C2Bag.MainUrl(bag));
            Assert.AreEqual(4, C2Bag.HistoryIds(bag).Length);
        }

        [Test]
        public void Advance_FromIdleWithNothingToPlayStaysIdle()
        {
            object[] bag = C2Bag.New();
            C2Bag.Roster(bag, Me);
            C2Bag.Authority(bag);
            Assert.AreEqual(AsoK.RES_OK, AsoAuthority.Advance(bag, 0, AsoK.REASON_END, 1));
            Assert.AreEqual(AsoK.PHASE_IDLE, Phase(bag));
        }
    }
}
