using Asoyon.Core;
using NUnit.Framework;
using VRC.SDKBase;

namespace Asoyon.Tests
{
    public class AsoAuthorityEditTests
    {
        private const int Me = C2Bag.Me;
        private const int A = 6;
        private const int Media = 77;
        private const int Disc = 9001;
        private const double Lead = AsoK.DEF_DISC_LEAD;
        private const string Video = "https://example.com/video.mp4";

        private static object[] Instance()
        {
            object[] bag = C2Bag.New();
            C2Bag.Roster(bag, Me, A);
            C2Bag.Authority(bag);
            C2Bag.Playing(bag, Media, 600.0, 30.0);
            return bag;
        }

        private static object[] Loading(double remaining)
        {
            object[] bag = Instance();
            C2Bag.I(bag)[AsoK.I_PHASE] = AsoK.PHASE_LOADING;
            C2Bag.I(bag)[AsoK.I_FLAGS] |= AsoK.F_START_PENDING;
            C2Bag.D(bag)[AsoK.D_ANCHOR_SERVER] = C2Bag.Server - (AsoK.DEF_START_MAX_WAIT - remaining);
            C2Bag.D(bag)[AsoK.D_START_DELAY] = AsoK.DEF_START_MAX_WAIT;
            C2Bag.D(bag)[AsoK.D_ANCHOR_MEDIA] = 7.0;
            return bag;
        }

        private static double AnchorMedia(object[] bag) { return C2Bag.D(bag)[AsoK.D_ANCHOR_MEDIA]; }
        private static double AnchorServer(object[] bag) { return C2Bag.D(bag)[AsoK.D_ANCHOR_SERVER]; }
        private static double StartDelay(object[] bag) { return C2Bag.D(bag)[AsoK.D_START_DELAY]; }
        private static int DiscSeq(object[] bag) { return C2Bag.I(bag)[AsoK.I_DISC_SEQ]; }
        private static int Phase(object[] bag) { return C2Bag.I(bag)[AsoK.I_PHASE]; }
        private static bool Touched(object[] bag) { return C2Bag.I(bag)[AsoK.I_CORE_CHANGED] != 0; }

        private static void Range(object[] bag, double a, double b)
        {
            C2Bag.D(bag)[AsoK.D_AB_START] = a;
            C2Bag.D(bag)[AsoK.D_AB_END] = b;
        }

        private static void Repeat(object[] bag, int mode)
        {
            C2Bag.I(bag)[AsoK.I_FLAGS] = (C2Bag.I(bag)[AsoK.I_FLAGS] & ~AsoK.F_REPEAT_MASK) | (mode << AsoK.F_REPEAT_SHIFT);
        }

        private static int Enqueue(object[] bag, int seq, int by, string url, int flags = 0, string sub = "", string lang = "")
        {
            int id = C2Bag.UserEntryId(by, seq);
            Assert.AreEqual(AsoK.RES_OK, AsoQueue.Enqueue(bag, id, C2Bag.Url(url), VRCUrl.Empty, "title " + seq, by, flags, C2Bag.Url(sub), lang));
            return id;
        }

        [Test]
        public void StartMedia_WritesTheEntryAndAStartAtTheDeadline()
        {
            object[] bag = Instance();
            int[] bi = C2Bag.I(bag);
            double[] bd = C2Bag.D(bag);
            bi[AsoK.I_FLAGS] |= AsoK.F_PAUSED;
            Range(bag, 10.0, 20.0);
            bi[AsoK.I_FAIL_REASON] = AsoK.FAIL_TIMEOUT;
            C2Bag.Tally(bag, A, AsoK.REP_ENDED, 600000, Disc);
            C2Bag.SetRs(bag, A, AsoK.RS_ENDED_DISC, Disc);
            bd[AsoK.D_FIRST_READY_LOCAL] = 3.0;
            int id = Enqueue(bag, 1, A, "https://example.com/next.mp4", AsoK.BACKEND_AVPRO << AsoK.EF_BACKEND_SHIFT, "https://example.com/next.srt", "en");

            AsoAuthority.StartMedia(bag, AsoK.ENTRY_FROM_QUEUE, 0, 12.0);

            Assert.AreNotEqual(0, bi[AsoK.I_MEDIA_ID]);
            Assert.AreNotEqual(Media, bi[AsoK.I_MEDIA_ID]);
            Assert.AreEqual("https://example.com/next.mp4", C2Bag.MainUrl(bag));
            Assert.AreEqual("title 1", ((string[])bag[AsoK.BAG_S])[AsoK.S_TITLE]);
            Assert.AreEqual(id, bi[AsoK.I_ENTRY_ID]);
            Assert.AreEqual(A, bi[AsoK.I_ADDED_BY]);
            Assert.AreEqual(AsoK.PHASE_LOADING, Phase(bag));
            Assert.IsTrue(C2Bag.Flag(bag, AsoK.F_START_PENDING));
            Assert.IsFalse(C2Bag.Flag(bag, AsoK.F_PAUSED));
            Assert.IsFalse(C2Bag.Flag(bag, AsoK.F_LIVE_HINT));
            Assert.AreEqual(AsoK.BACKEND_AVPRO, (bi[AsoK.I_FLAGS] & AsoK.F_BACKEND_HINT_MASK) >> AsoK.F_BACKEND_HINT_SHIFT);
            Assert.AreEqual(0.0, bd[AsoK.D_DURATION]);
            Assert.AreEqual(AsoK.SRC_NONE, bi[AsoK.I_DURATION_SRC]);
            Assert.AreEqual(0.0, bd[AsoK.D_AB_END]);
            Assert.AreEqual(AsoK.FAIL_NONE, bi[AsoK.I_FAIL_REASON]);
            Assert.AreEqual(12.0, AnchorMedia(bag));
            Assert.AreEqual(C2Bag.Server, AnchorServer(bag));
            Assert.AreEqual(AsoK.DEF_START_MAX_WAIT, StartDelay(bag));
            Assert.AreEqual("https://example.com/next.srt", ((VRCUrl[])bag[AsoK.BAG_SUB_URL])[0].Get());
            Assert.AreEqual(new[] { "en" }, (string[])bag[AsoK.BAG_SUB_LANG]);
            Assert.AreEqual(new[] { A }, (int[])bag[AsoK.BAG_SUB_BY]);
            Assert.AreNotEqual(Disc, DiscSeq(bag));
            Assert.IsTrue(Touched(bag));
            Assert.AreEqual(C2Bag.Local, bd[AsoK.D_LOAD_START_LOCAL]);
            Assert.AreEqual(C2Bag.Local, bd[AsoK.D_EMPTY_SINCE]);
            Assert.AreEqual(AsoK.NO_TIME, bd[AsoK.D_FIRST_READY_LOCAL]);
            Assert.AreEqual(AsoK.REP_NONE, C2Bag.Rs(bag, A, AsoK.RS_TALLY_STATE));
            Assert.AreEqual(0, C2Bag.Rs(bag, A, AsoK.RS_ENDED_DISC));
        }

        [TestCase("rtsp://example.com/live", 0, TestName = "StartMedia_ALiveSchemeStartsPlayingAtOnce")]
        [TestCase("https://example.com/stream.m3u8", AsoK.EF_LIVE, TestName = "StartMedia_ALiveEntryStartsPlayingAtOnce")]
        public void StartMediaLive(string url, int entryFlags)
        {
            object[] bag = Instance();
            Enqueue(bag, 1, A, url, entryFlags);
            AsoAuthority.StartMedia(bag, AsoK.ENTRY_FROM_QUEUE, 0, 0.0);
            Assert.IsTrue(C2Bag.Flag(bag, AsoK.F_LIVE_HINT));
            Assert.IsFalse(C2Bag.Flag(bag, AsoK.F_START_PENDING));
            Assert.AreEqual(AsoK.PHASE_PLAYING, Phase(bag));
            Assert.AreEqual(-1.0, C2Bag.D(bag)[AsoK.D_DURATION]);
            Assert.AreEqual(AsoK.SRC_HINT, C2Bag.I(bag)[AsoK.I_DURATION_SRC]);
            Assert.AreEqual(0.0, StartDelay(bag));
        }

        [TestCase(-1.0)]
        [TestCase(double.NaN)]
        public void StartMedia_AStartOffsetThatIsNotPositiveIsZero(double offset)
        {
            object[] bag = Instance();
            Enqueue(bag, 1, A, Video);
            AsoAuthority.StartMedia(bag, AsoK.ENTRY_FROM_QUEUE, 0, offset);
            Assert.AreEqual(0.0, AnchorMedia(bag));
        }

        [Test]
        public void StartMedia_FromAPlaylistNamesTheTrack()
        {
            object[] bag = Instance();
            C2Bag.Playlists(bag, new[] { "https://example.com/a.mp4" }, new[] { "https://example.com/b.mp4", "https://example.com/c.mp4" });
            C2Bag.I(bag)[AsoK.I_LIST_INDEX] = 1;
            AsoAuthority.StartMedia(bag, AsoK.ENTRY_FROM_PLAYLIST, 1, 0.0);
            Assert.AreEqual("https://example.com/c.mp4", C2Bag.MainUrl(bag));
            Assert.AreEqual(1, C2Bag.I(bag)[AsoK.I_TRACK_INDEX]);
            Assert.AreEqual(AsoQueue.PlaylistEntryId(1, 1), C2Bag.I(bag)[AsoK.I_ENTRY_ID]);
            Assert.AreEqual(-1, C2Bag.I(bag)[AsoK.I_ADDED_BY]);
            Assert.AreEqual("track 3", ((string[])bag[AsoK.BAG_S])[AsoK.S_TITLE]);
            Assert.AreEqual(0, ((VRCUrl[])bag[AsoK.BAG_SUB_URL]).Length);
        }

        [Test]
        public void StartMedia_APlaylistTrackBringsItsSubtitleUrls()
        {
            object[] bag = Instance();
            C2Bag.Playlists(bag, new[] { "https://example.com/a.mp4", "https://example.com/b.mp4" });
            object[] content = (object[])bag[AsoK.BAG_CONTENT];
            content[9] = new[] { 0, 1, 3 };
            content[10] = new[] { "de", "en", "ja" };
            content[13] = new[] { C2Bag.Url("https://example.com/a.de.srt"), VRCUrl.Empty, C2Bag.Url("https://example.com/b.ja.srt") };
            C2Bag.I(bag)[AsoK.I_LIST_INDEX] = 0;
            AsoAuthority.StartMedia(bag, AsoK.ENTRY_FROM_PLAYLIST, 1, 0.0);
            Assert.AreEqual(new[] { "ja" }, (string[])bag[AsoK.BAG_SUB_LANG], "a baked track without a URL is not a synced subtitle URL");
            Assert.AreEqual("https://example.com/b.ja.srt", ((VRCUrl[])bag[AsoK.BAG_SUB_URL])[0].Get());
            Assert.AreEqual(new[] { -1 }, (int[])bag[AsoK.BAG_SUB_BY]);
        }

        [Test]
        public void StartMedia_TheCurrentEntryStartsAgainAsNewMedia()
        {
            object[] bag = Instance();
            int[] bi = C2Bag.I(bag);
            bi[AsoK.I_ENTRY_ID] = 31;
            bi[AsoK.I_ADDED_BY] = A;
            bi[AsoK.I_PHASE] = AsoK.PHASE_ENDED;
            bi[AsoK.I_FLAGS] |= AsoK.BACKEND_UNITY << AsoK.F_BACKEND_HINT_SHIFT;
            bag[AsoK.BAG_SUB_URL] = new[] { C2Bag.Url("https://example.com/a.srt") };
            bag[AsoK.BAG_SUB_LANG] = new[] { "en" };
            bag[AsoK.BAG_SUB_BY] = new[] { A };
            AsoAuthority.StartMedia(bag, AsoK.ENTRY_CURRENT, 0, 0.0);
            Assert.AreNotEqual(Media, bi[AsoK.I_MEDIA_ID]);
            Assert.AreEqual("https://example.com/current.mp4", C2Bag.MainUrl(bag));
            Assert.AreEqual(31, bi[AsoK.I_ENTRY_ID]);
            Assert.AreEqual(A, bi[AsoK.I_ADDED_BY]);
            Assert.AreEqual(AsoK.PHASE_LOADING, Phase(bag));
            Assert.AreEqual(AsoK.BACKEND_UNITY, (bi[AsoK.I_FLAGS] & AsoK.F_BACKEND_HINT_MASK) >> AsoK.F_BACKEND_HINT_SHIFT);
            Assert.AreEqual(1, ((VRCUrl[])bag[AsoK.BAG_SUB_URL]).Length);
        }

        [TestCase(AsoK.ENTRY_FROM_QUEUE, 3)]
        [TestCase(AsoK.ENTRY_FROM_QUEUE, -1)]
        [TestCase(AsoK.ENTRY_FROM_HISTORY, 0)]
        [TestCase(AsoK.ENTRY_FROM_PLAYLIST, 0)]
        [TestCase(AsoK.ENTRY_FROM_ARGS, AsoK.STAGE_CAP)]
        [TestCase(99, 0)]
        public void StartMedia_AnEntryThatDoesNotExistStartsNothing(int source, int index)
        {
            object[] bag = Instance();
            Enqueue(bag, 1, A, Video);
            AsoAuthority.StartMedia(bag, source, index, 0.0);
            Assert.AreEqual(Media, C2Bag.I(bag)[AsoK.I_MEDIA_ID]);
            Assert.IsFalse(Touched(bag));
        }

        [Test]
        public void PullInStart_MovesAFarStartToReadyGrace()
        {
            object[] bag = Loading(8.0);
            AsoAuthority.PullInStart(bag);
            Assert.AreEqual(C2Bag.Server, AnchorServer(bag));
            Assert.AreEqual(AsoK.DEF_READY_GRACE, StartDelay(bag));
            Assert.AreEqual(7.0, AnchorMedia(bag));
            Assert.AreEqual(AsoK.PHASE_PLAYING, Phase(bag));
            Assert.IsFalse(C2Bag.Flag(bag, AsoK.F_START_PENDING));
            Assert.AreNotEqual(Disc, DiscSeq(bag));
            Assert.IsTrue(Touched(bag));
        }

        [Test]
        public void PullInStart_LeavesAStartThatIsAlreadyClose()
        {
            object[] bag = Loading(1.0);
            double anchor = AnchorServer(bag);
            AsoAuthority.PullInStart(bag);
            Assert.AreEqual(anchor, AnchorServer(bag));
            Assert.AreEqual(AsoK.DEF_START_MAX_WAIT, StartDelay(bag));
            Assert.AreEqual(Disc, DiscSeq(bag));
            Assert.AreEqual(AsoK.PHASE_PLAYING, Phase(bag));
            Assert.IsFalse(C2Bag.Flag(bag, AsoK.F_START_PENDING));
            Assert.IsTrue(Touched(bag));
        }

        [Test]
        public void PullInStart_DoesNothingOnceTheStartIsNoLongerPending()
        {
            object[] bag = Instance();
            AsoAuthority.PullInStart(bag);
            Assert.IsFalse(Touched(bag));
            Assert.AreEqual(Disc, DiscSeq(bag));
        }

        [Test]
        public void ExtendStart_RenewsTheDeadlineWithoutADiscontinuity()
        {
            object[] bag = Loading(0.2);
            AsoAuthority.ExtendStart(bag);
            Assert.AreEqual(C2Bag.Server, AnchorServer(bag));
            Assert.AreEqual(AsoK.DEF_START_MAX_WAIT, StartDelay(bag));
            Assert.AreEqual(7.0, AnchorMedia(bag));
            Assert.AreEqual(Disc, DiscSeq(bag));
            Assert.IsTrue(C2Bag.Flag(bag, AsoK.F_START_PENDING));
            Assert.AreEqual(AsoK.PHASE_LOADING, Phase(bag));
            Assert.IsTrue(Touched(bag));
        }

        [TestCase(1.0, 30.0)]
        [TestCase(1.5, 45.0)]
        public void Reanchor_KeepsThePositionUnderAFreshTimestamp(double speed, double position)
        {
            object[] bag = Instance();
            C2Bag.D(bag)[AsoK.D_SPEED] = speed;
            double before = AsoSync.SharedTarget(bag);
            AsoAuthority.Reanchor(bag);
            Assert.AreEqual(position, AnchorMedia(bag), 1e-9);
            Assert.AreEqual(C2Bag.Server, AnchorServer(bag));
            Assert.AreEqual(0.0, StartDelay(bag));
            Assert.AreEqual(before, AsoSync.SharedTarget(bag), 1e-9);
            Assert.AreEqual(Disc, DiscSeq(bag));
            Assert.IsTrue(Touched(bag));
        }

        [Test]
        public void Reanchor_KeepsTheTimeThatIsLeftBeforeAStart()
        {
            object[] bag = Loading(6.0);
            C2Bag.Pass(bag, 2.0);
            AsoAuthority.Reanchor(bag);
            Assert.AreEqual(C2Bag.Server + 2.0, AnchorServer(bag));
            Assert.AreEqual(4.0, StartDelay(bag), 1e-9);
            Assert.AreEqual(7.0, AnchorMedia(bag));
        }

        [Test]
        public void Reanchor_LeavesThePositionOfLiveMediaAlone()
        {
            object[] bag = Instance();
            C2Bag.D(bag)[AsoK.D_DURATION] = -1.0;
            C2Bag.D(bag)[AsoK.D_ANCHOR_MEDIA] = 5.0;
            AsoAuthority.Reanchor(bag);
            Assert.AreEqual(5.0, AnchorMedia(bag));
            Assert.AreEqual(C2Bag.Server, AnchorServer(bag));
        }

        [Test]
        public void Reanchor_FoldsTheAnchorIntoTheActiveLoop()
        {
            object[] bag = Instance();
            C2Bag.Playing(bag, Media, 10.0, 3005.0);
            Repeat(bag, AsoK.REPEAT_ONE);
            AsoAuthority.Reanchor(bag);
            Assert.AreEqual(5.0, AnchorMedia(bag), 1e-6);

            object[] ab = Instance();
            Range(ab, 20.0, 40.0);
            C2Bag.D(ab)[AsoK.D_ANCHOR_MEDIA] = 20.0;
            C2Bag.D(ab)[AsoK.D_ANCHOR_SERVER] = C2Bag.Server - 405.0;
            AsoAuthority.Reanchor(ab);
            Assert.AreEqual(25.0, AnchorMedia(ab), 1e-6);
        }

        [Test]
        public void Reanchor_WorksAcrossTheWrapOfTheServerClock()
        {
            object[] bag = Instance();
            C2Bag.D(bag)[AsoK.D_ANCHOR_SERVER] = 2147483.0;
            C2Bag.D(bag)[AsoK.D_NOW_SERVER] = -2147483.0;
            AsoAuthority.Reanchor(bag);
            Assert.AreEqual(1.296, AnchorMedia(bag), 1e-6);
            Assert.AreEqual(-2147483.0, AnchorServer(bag), "the stored timestamp is the observed clock value, never a sum");
        }

        [TestCase(600.0, 100.0, 100.0)]
        [TestCase(600.0, 1000.0, 599.0)]
        [TestCase(600.0, -5.0, 0.0)]
        [TestCase(0.5, 3.0, 0.0)]
        [TestCase(0.0, 1000.0, 1000.0)]
        [TestCase(0.0, -5.0, 0.0)]
        public void EditSeek_ClampsAndFutureDatesTheAnchor(double duration, double requested, double expected)
        {
            object[] bag = Instance();
            C2Bag.D(bag)[AsoK.D_DURATION] = duration;
            AsoAuthority.EditSeek(bag, requested);
            Assert.AreEqual(expected, AnchorMedia(bag));
            Assert.AreEqual(C2Bag.Server, AnchorServer(bag));
            Assert.AreEqual(Lead, StartDelay(bag));
            Assert.AreNotEqual(Disc, DiscSeq(bag));
            Assert.IsTrue(Touched(bag));
            Assert.AreEqual(expected, AsoSync.SharedTarget(bag), "clients hold at the target until the start time");
        }

        [Test]
        public void EditSeek_WhilePausedStaysPausedWithoutALead()
        {
            object[] bag = Instance();
            AsoAuthority.EditPause(bag);
            AsoAuthority.EditSeek(bag, 200.0);
            Assert.AreEqual(200.0, AnchorMedia(bag));
            Assert.AreEqual(0.0, StartDelay(bag));
            Assert.IsTrue(C2Bag.Flag(bag, AsoK.F_PAUSED));
        }

        [Test]
        public void EditSeek_BeforeTheStartKeepsTheStartTime()
        {
            object[] bag = Loading(6.0);
            AsoAuthority.EditSeek(bag, 200.0);
            Assert.AreEqual(200.0, AnchorMedia(bag));
            Assert.AreEqual(6.0, StartDelay(bag), 1e-9);
            Assert.AreEqual(C2Bag.Server, AnchorServer(bag));
            Assert.AreEqual(AsoK.PHASE_LOADING, Phase(bag));
            Assert.IsTrue(C2Bag.Flag(bag, AsoK.F_START_PENDING));
        }

        [Test]
        public void EditSeek_InEndedReplays()
        {
            object[] bag = Instance();
            C2Bag.I(bag)[AsoK.I_PHASE] = AsoK.PHASE_ENDED;
            C2Bag.I(bag)[AsoK.I_FLAGS] |= AsoK.F_PAUSED;
            AsoAuthority.EditSeek(bag, 50.0);
            Assert.AreEqual(AsoK.PHASE_PLAYING, Phase(bag));
            Assert.IsFalse(C2Bag.Flag(bag, AsoK.F_PAUSED));
            Assert.AreEqual(Lead, StartDelay(bag));
            Assert.AreEqual(50.0, AnchorMedia(bag));
        }

        [Test]
        public void EditSeek_FoldsTheTargetIntoTheRange()
        {
            object[] bag = Instance();
            Range(bag, 20.0, 40.0);
            AsoAuthority.EditSeek(bag, 50.0);
            Assert.AreEqual(30.0, AnchorMedia(bag), 1e-9);
        }

        [TestCase(0.25)]
        [TestCase(-5.0)]
        [TestCase(19.999)]
        public void EditSeek_BeforeAStartsAtA(double requested)
        {
            object[] bag = Instance();
            Range(bag, 20.0, 40.0);
            AsoAuthority.EditSeek(bag, requested);
            Assert.AreEqual(20.0, AnchorMedia(bag));
            Assert.AreEqual(Lead, StartDelay(bag));
        }

        [Test]
        public void StartMedia_APlaylistTrackBringsAtMostSubUrlMaxSubtitleUrls()
        {
            object[] bag = Instance();
            C2Bag.Playlists(bag, new[] { "https://example.com/a.mp4" });
            object[] content = (object[])bag[AsoK.BAG_CONTENT];
            int baked = AsoK.SUB_URL_MAX + 3;
            string[] langs = new string[baked];
            VRCUrl[] urls = new VRCUrl[baked];
            for (int i = 0; i < baked; i++)
            {
                langs[i] = "l" + i;
                urls[i] = i == 1 ? VRCUrl.Empty : C2Bag.Url("https://example.com/a." + i + ".srt");
            }
            content[9] = new[] { 0, baked };
            content[10] = langs;
            content[13] = urls;
            C2Bag.I(bag)[AsoK.I_LIST_INDEX] = 0;
            AsoAuthority.StartMedia(bag, AsoK.ENTRY_FROM_PLAYLIST, 0, 0.0);
            Assert.AreEqual(new[] { "l0", "l2", "l3", "l4" }, (string[])bag[AsoK.BAG_SUB_LANG]);
            Assert.AreEqual(AsoK.SUB_URL_MAX, ((VRCUrl[])bag[AsoK.BAG_SUB_URL]).Length);
            Assert.AreEqual("https://example.com/a.4.srt", ((VRCUrl[])bag[AsoK.BAG_SUB_URL])[3].Get());
            Assert.AreEqual(new[] { -1, -1, -1, -1 }, (int[])bag[AsoK.BAG_SUB_BY]);
        }

        [Test]
        public void EditPause_WritesTheSharedPositionWithoutTheAuthoritysOffset()
        {
            object[] bag = Instance();
            C2Bag.D(bag)[AsoK.D_USER_OFFSET] = 3.0;
            C2Bag.D(bag)[AsoK.D_SAMPLE_POS] = 34.2;
            AsoAuthority.EditPause(bag);
            Assert.AreEqual(30.0, AnchorMedia(bag), 1e-9);
            Assert.AreEqual(C2Bag.Server, AnchorServer(bag));
            Assert.AreEqual(0.0, StartDelay(bag));
            Assert.IsTrue(C2Bag.Flag(bag, AsoK.F_PAUSED));
            Assert.AreNotEqual(Disc, DiscSeq(bag));
            C2Bag.Pass(bag, 100.0);
            Assert.AreEqual(30.0, AsoSync.SharedTarget(bag), 1e-9);
        }

        [Test]
        public void EditPause_OfLiveMediaChangesOnlyTheFlag()
        {
            object[] bag = Instance();
            C2Bag.D(bag)[AsoK.D_DURATION] = -1.0;
            double anchor = AnchorServer(bag);
            AsoAuthority.EditPause(bag);
            Assert.AreEqual(anchor, AnchorServer(bag));
            Assert.AreEqual(0.0, AnchorMedia(bag));
            Assert.IsTrue(C2Bag.Flag(bag, AsoK.F_PAUSED));
            Assert.AreNotEqual(Disc, DiscSeq(bag));

            AsoAuthority.EditResume(bag);
            Assert.AreEqual(anchor, AnchorServer(bag));
            Assert.IsFalse(C2Bag.Flag(bag, AsoK.F_PAUSED));
        }

        [Test]
        public void EditResume_ContinuesFromThePausePositionAfterTheLead()
        {
            object[] bag = Instance();
            AsoAuthority.EditPause(bag);
            int paused = DiscSeq(bag);
            C2Bag.Pass(bag, 50.0);
            AsoAuthority.EditResume(bag);
            Assert.AreEqual(30.0, AnchorMedia(bag), 1e-9);
            Assert.AreEqual(C2Bag.Server + 50.0, AnchorServer(bag));
            Assert.AreEqual(Lead, StartDelay(bag));
            Assert.IsFalse(C2Bag.Flag(bag, AsoK.F_PAUSED));
            Assert.AreNotEqual(paused, DiscSeq(bag));
            Assert.AreEqual(30.0, AsoSync.SharedTarget(bag), 1e-9, "everyone holds until the start time");
            C2Bag.Pass(bag, Lead + 1.0);
            Assert.AreEqual(31.0, AsoSync.SharedTarget(bag), 1e-9);
        }

        [TestCase(0.0, 0.0, 0.0)]
        [TestCase(20.0, 40.0, 20.0)]
        public void EditResume_InEndedReplaysFromTheStartOfTheMediaOrTheRange(double a, double b, double expected)
        {
            object[] bag = Instance();
            C2Bag.I(bag)[AsoK.I_PHASE] = AsoK.PHASE_ENDED;
            C2Bag.D(bag)[AsoK.D_ANCHOR_MEDIA] = 599.0;
            Range(bag, a, b);
            AsoAuthority.EditResume(bag);
            Assert.AreEqual(AsoK.PHASE_PLAYING, Phase(bag));
            Assert.AreEqual(expected, AnchorMedia(bag));
            Assert.AreEqual(Lead, StartDelay(bag));
            Assert.AreEqual(C2Bag.Server, AnchorServer(bag));
        }

        [Test]
        public void EditSpeed_KeepsThePositionAndIsNotFutureDated()
        {
            object[] bag = Instance();
            AsoAuthority.EditSpeed(bag, 2.0);
            Assert.AreEqual(2.0, C2Bag.D(bag)[AsoK.D_SPEED]);
            Assert.AreEqual(30.0, AnchorMedia(bag), 1e-9);
            Assert.AreEqual(0.0, StartDelay(bag));
            Assert.AreNotEqual(Disc, DiscSeq(bag));
            Assert.IsTrue(Touched(bag));
            C2Bag.Pass(bag, 5.0);
            Assert.AreEqual(40.0, AsoSync.SharedTarget(bag), 1e-9);
        }

        [Test]
        public void EditSpeed_OnABackendThatLoadsAgainHoldsTheRoomAtThePosition()
        {
            object[] bag = Instance();
            int[] bi = C2Bag.I(bag);
            int viewer = C2Bag.Me + 1;
            C2Bag.Roster(bag, C2Bag.Me, viewer);
            C2Bag.Tally(bag, C2Bag.Me, AsoK.REP_READY, 600000);
            C2Bag.Tally(bag, viewer, AsoK.REP_READY, 600000);
            C2Bag.D(bag)[AsoK.D_FIRST_READY_LOCAL] = 3.0;
            bi[AsoK.I_SAMPLE_FLAGS] |= AsoK.SAMPLE_SPEED_FIXED;
            AsoAuthority.EditSpeed(bag, 2.0);
            Assert.AreEqual(AsoK.PHASE_LOADING, bi[AsoK.I_PHASE]);
            Assert.IsTrue(C2Bag.Flag(bag, AsoK.F_START_PENDING));
            Assert.AreEqual(AsoK.DEF_START_MAX_WAIT, StartDelay(bag));
            Assert.AreEqual(AsoK.REP_NONE, C2Bag.Rs(bag, viewer, AsoK.RS_TALLY_STATE), "its ready report was for the old load");
            Assert.AreEqual(AsoK.NO_TIME, C2Bag.D(bag)[AsoK.D_FIRST_READY_LOCAL]);
            C2Bag.Pass(bag, 5.0);
            Assert.AreEqual(30.0, AsoSync.SharedTarget(bag), 1e-9);
        }

        [Test]
        public void EditSpeed_InAPauseWaitsForNobody()
        {
            object[] bag = Instance();
            C2Bag.I(bag)[AsoK.I_SAMPLE_FLAGS] |= AsoK.SAMPLE_SPEED_FIXED;
            C2Bag.I(bag)[AsoK.I_FLAGS] |= AsoK.F_PAUSED;
            AsoAuthority.EditSpeed(bag, 2.0);
            Assert.AreEqual(AsoK.PHASE_PLAYING, C2Bag.I(bag)[AsoK.I_PHASE]);
            Assert.IsFalse(C2Bag.Flag(bag, AsoK.F_START_PENDING));
        }

        [Test]
        public void EditRepeat_FoldsUnderTheOldLoopBeforeTheModeChanges()
        {
            object[] bag = Instance();
            C2Bag.Playing(bag, Media, 10.0, 3005.0);
            Repeat(bag, AsoK.REPEAT_ONE);
            AsoAuthority.EditRepeat(bag, AsoK.REPEAT_NONE);
            Assert.AreEqual(5.0, AnchorMedia(bag), 1e-6, "leaving the loop continues from the position on screen");
            Assert.AreEqual(AsoK.REPEAT_NONE, (C2Bag.I(bag)[AsoK.I_FLAGS] & AsoK.F_REPEAT_MASK) >> AsoK.F_REPEAT_SHIFT);
            Assert.AreNotEqual(Disc, DiscSeq(bag));

            AsoAuthority.EditRepeat(bag, AsoK.REPEAT_ALL);
            Assert.AreEqual(AsoK.REPEAT_ALL, (C2Bag.I(bag)[AsoK.I_FLAGS] & AsoK.F_REPEAT_MASK) >> AsoK.F_REPEAT_SHIFT);
            Assert.IsTrue(C2Bag.Flag(bag, AsoK.F_BOOTED), "the other flags are kept");
        }

        [Test]
        public void EditShuffle_DrawsASeedAndIsNoDiscontinuity()
        {
            object[] bag = Instance();
            AsoAuthority.EditShuffle(bag, true);
            Assert.IsTrue(C2Bag.Flag(bag, AsoK.F_SHUFFLE));
            int seed = C2Bag.I(bag)[AsoK.I_SHUFFLE_SEED];
            Assert.AreNotEqual(0, seed);
            Assert.AreEqual(Disc, DiscSeq(bag));
            Assert.IsTrue(Touched(bag));

            AsoAuthority.EditShuffle(bag, false);
            Assert.IsFalse(C2Bag.Flag(bag, AsoK.F_SHUFFLE));
            Assert.AreEqual(seed, C2Bag.I(bag)[AsoK.I_SHUFFLE_SEED]);
        }

        [Test]
        public void EditAB_AroundThePositionOnScreenMovesNobody()
        {
            object[] bag = Instance();
            Assert.AreEqual(AsoK.RES_OK, AsoAuthority.EditAB(bag, 20.0, 40.0));
            Assert.AreEqual(30.0, AnchorMedia(bag), 1e-9);
            Assert.AreEqual(0.0, StartDelay(bag));
            Assert.AreEqual(20.0, C2Bag.D(bag)[AsoK.D_AB_START]);
            Assert.AreEqual(40.0, C2Bag.D(bag)[AsoK.D_AB_END]);
            Assert.AreNotEqual(Disc, DiscSeq(bag));
        }

        [TestCase(100.0, 200.0, TestName = "EditAB_APositionBeforeTheRangeJumpsToA")]
        [TestCase(10.0, 30.0, TestName = "EditAB_APositionAtBJumpsToA")]
        [TestCase(5.0, 25.0, TestName = "EditAB_APositionBeyondBJumpsToAAndIsNotFoldedIntoTheNewRange")]
        public void EditABOutside(double a, double b)
        {
            object[] bag = Instance();
            Assert.AreEqual(AsoK.RES_OK, AsoAuthority.EditAB(bag, a, b));
            Assert.AreEqual(a, AnchorMedia(bag));
            Assert.AreEqual(C2Bag.Server, AnchorServer(bag));
            Assert.AreEqual(Lead, StartDelay(bag));
            Assert.GreaterOrEqual(AnchorMedia(bag), C2Bag.D(bag)[AsoK.D_AB_START]);
            Assert.Less(AnchorMedia(bag), C2Bag.D(bag)[AsoK.D_AB_END]);
        }

        [Test]
        public void EditAB_StoresTheBoundsAsTheFloatEveryClientWillHold()
        {
            object[] bag = Instance();
            double a = 34.2189549934119;
            Assert.AreEqual(AsoK.RES_OK, AsoAuthority.EditAB(bag, a, a + 21.0));
            double[] bd = C2Bag.D(bag);
            Assert.AreEqual(AsoNum.ToFloatSat(a), bd[AsoK.D_AB_START]);
            Assert.AreEqual(AsoNum.ToFloatSat(a + 21.0), bd[AsoK.D_AB_END]);
            Assert.AreEqual(bd[AsoK.D_AB_START], AnchorMedia(bag), "the anchor is A as it is synced, so it is inside the range on every client");
        }

        [Test]
        public void EditSpeed_StoresTheSpeedAsTheFloatEveryClientWillHold()
        {
            object[] bag = Instance();
            AsoAuthority.EditSpeed(bag, 1.1);
            Assert.AreEqual((double)1.1f, C2Bag.D(bag)[AsoK.D_SPEED]);
        }

        [Test]
        public void EditAB_BNeverLiesBeyondTheKnownEnd()
        {
            object[] bag = Instance();
            Assert.AreEqual(AsoK.RES_OK, AsoAuthority.EditAB(bag, 500.0, 9999.0));
            Assert.AreEqual(600.0, C2Bag.D(bag)[AsoK.D_AB_END]);

            object[] unknown = Instance();
            C2Bag.D(unknown)[AsoK.D_DURATION] = 0.0;
            Assert.AreEqual(AsoK.RES_OK, AsoAuthority.EditAB(unknown, 500.0, 9999.0));
            Assert.AreEqual(9999.0, C2Bag.D(unknown)[AsoK.D_AB_END]);
        }

        [TestCase(10.0, 10.5, TestName = "EditAB_ARangeShorterThanAbMinIsInvalid")]
        [TestCase(599.5, 700.0, TestName = "EditAB_ARangeThatTheKnownEndCutsBelowAbMinIsInvalid")]
        [TestCase(700.0, 800.0, TestName = "EditAB_ARangeBeyondTheKnownEndIsInvalid")]
        public void EditABInvalid(double a, double b)
        {
            object[] bag = Instance();
            double anchor = AnchorServer(bag);
            Assert.AreEqual(AsoK.RES_INVALID, AsoAuthority.EditAB(bag, a, b));
            Assert.AreEqual(anchor, AnchorServer(bag));
            Assert.AreEqual(0.0, C2Bag.D(bag)[AsoK.D_AB_END]);
            Assert.AreEqual(Disc, DiscSeq(bag));
            Assert.IsFalse(Touched(bag));
        }

        [Test]
        public void EditAB_ExactlyAbMinIsAccepted()
        {
            object[] bag = Instance();
            Assert.AreEqual(AsoK.RES_OK, AsoAuthority.EditAB(bag, 10.0, 10.0 + AsoK.DEF_AB_MIN));
        }

        [Test]
        public void EditAB_WhilePausedJumpsToAWithoutALead()
        {
            object[] bag = Instance();
            AsoAuthority.EditPause(bag);
            AsoAuthority.EditAB(bag, 100.0, 200.0);
            Assert.AreEqual(100.0, AnchorMedia(bag));
            Assert.AreEqual(0.0, StartDelay(bag));
        }

        [Test]
        public void EditAB_BeforeTheStartKeepsTheStartTime()
        {
            object[] bag = Loading(6.0);
            AsoAuthority.EditAB(bag, 100.0, 200.0);
            Assert.AreEqual(100.0, AnchorMedia(bag));
            Assert.AreEqual(6.0, StartDelay(bag), 1e-9);
        }

        [Test]
        public void EditAB_ClearingTheRangeAfterTwentyPassesContinuesFromThePositionOnScreen()
        {
            object[] bag = Instance();
            Range(bag, 20.0, 40.0);
            C2Bag.D(bag)[AsoK.D_ANCHOR_MEDIA] = 20.0;
            C2Bag.D(bag)[AsoK.D_ANCHOR_SERVER] = C2Bag.Server - 405.0;
            double onScreen = AsoSync.SharedTarget(bag);
            Assert.AreEqual(AsoK.RES_OK, AsoAuthority.EditAB(bag, 0.0, 0.0));
            Assert.AreEqual(25.0, onScreen, 1e-6);
            Assert.AreEqual(onScreen, AnchorMedia(bag), 1e-6);
            Assert.AreEqual(0.0, C2Bag.D(bag)[AsoK.D_AB_END]);
            Assert.AreEqual(onScreen, AsoSync.SharedTarget(bag), 1e-6);
        }

        [Test]
        public void EditStop_LeavesTheMediaAndClearsTheCore()
        {
            object[] bag = Instance();
            int[] bi = C2Bag.I(bag);
            int id = Enqueue(bag, 1, A, Video);
            int waiting = Enqueue(bag, 2, A, Video + "?2");
            bi[AsoK.I_ENTRY_ID] = id;
            bi[AsoK.I_QPLAYING_ID] = id;
            bi[AsoK.I_FLAGS] |= AsoK.F_PAUSED;
            bi[AsoK.I_HIST_CURSOR] = 2;
            bag[AsoK.BAG_SUB_URL] = new[] { C2Bag.Url("https://example.com/a.srt") };

            AsoAuthority.EditStop(bag);

            Assert.AreEqual(AsoK.PHASE_IDLE, Phase(bag));
            Assert.AreEqual(0, bi[AsoK.I_MEDIA_ID]);
            Assert.AreEqual("", C2Bag.MainUrl(bag));
            Assert.AreEqual("", ((string[])bag[AsoK.BAG_S])[AsoK.S_TITLE]);
            Assert.AreEqual(0, bi[AsoK.I_ENTRY_ID]);
            Assert.AreEqual(0, ((VRCUrl[])bag[AsoK.BAG_SUB_URL]).Length);
            Assert.IsFalse(C2Bag.Flag(bag, AsoK.F_PAUSED));
            Assert.AreEqual(-1, bi[AsoK.I_HIST_CURSOR]);
            Assert.AreEqual(0, bi[AsoK.I_QPLAYING_ID]);
            Assert.AreEqual(new[] { waiting }, C2Bag.QueueIds(bag), "the entry that played is gone, a waiting entry stays and a stop starts nothing");
            Assert.AreNotEqual(Disc, DiscSeq(bag));
            Assert.IsTrue(Touched(bag));
            Assert.AreNotEqual(0, bi[AsoK.I_QUEUE_CHANGED]);
        }

        [Test]
        public void EditStop_PushesTheMediaToTheHistoryOnce()
        {
            object[] bag = Instance();
            AsoAuthority.EditStop(bag);
            Assert.AreEqual(1, C2Bag.HistoryIds(bag).Length);
            Assert.AreEqual(Media, C2Bag.I(bag)[AsoK.I_HLAST_MEDIA_ID]);
            Assert.AreNotEqual(0, C2Bag.I(bag)[AsoK.I_HISTORY_CHANGED]);
        }

        [Test]
        public void EditStop_AMarkOnAnotherEntryIsClearedAndThatEntryWaitsAgain()
        {
            object[] bag = Instance();
            int other = Enqueue(bag, 1, A, Video);
            C2Bag.I(bag)[AsoK.I_QPLAYING_ID] = other;
            AsoAuthority.EditStop(bag);
            Assert.AreEqual(0, C2Bag.I(bag)[AsoK.I_QPLAYING_ID]);
            Assert.AreEqual(new[] { other }, C2Bag.QueueIds(bag));
            Assert.AreNotEqual(0, C2Bag.I(bag)[AsoK.I_QUEUE_CHANGED]);
            Assert.AreEqual(AsoK.PHASE_IDLE, Phase(bag));
        }

        [Test]
        public void EditReloadAll_RenewsTheReloadStampAndLeavesPlayingMediaAlone()
        {
            object[] bag = Instance();
            AsoAuthority.EditReloadAll(bag);
            Assert.AreNotEqual(0, C2Bag.I(bag)[AsoK.I_RELOAD_SEQ]);
            Assert.AreEqual(Media, C2Bag.I(bag)[AsoK.I_MEDIA_ID]);
            Assert.AreEqual(Disc, DiscSeq(bag));
            Assert.IsTrue(Touched(bag));
        }

        // HasNext has to foresee what the skip itself does, so both are asked for every combination.
        [Test]
        public void HasNext_TellsWhatASkipAfterAFailureWouldDo()
        {
            for (int mask = 0; mask < 64; mask++)
            {
                object[] bag = Instance();
                int[] bi = C2Bag.I(bag);
                if ((mask & 1) != 0) Enqueue(bag, 1, A, Video);
                if ((mask & 2) != 0)
                {
                    C2Bag.Playlists(bag, new[] { Video + "?1", Video + "?2", Video + "?3" });
                    bi[AsoK.I_LIST_INDEX] = 0;
                    bi[AsoK.I_TRACK_INDEX] = (mask & 4) != 0 ? 2 : 0;
                }
                if ((mask & 8) != 0) bi[AsoK.I_FLAGS] |= AsoK.REPEAT_ALL << AsoK.F_REPEAT_SHIFT;
                if ((mask & 16) != 0) bi[AsoK.I_FLAGS] |= AsoK.F_SHUFFLE;
                bi[AsoK.I_FAIL_STREAK] = (mask & 32) != 0 ? 2 : 0;
                int stamp = bi[AsoK.I_CORE_CHANGED];
                bool next = AsoAuthority.HasNext(bag);
                Assert.AreEqual(stamp, bi[AsoK.I_CORE_CHANGED], "asking changes nothing");
                AsoAuthority.Advance(bag, Media, AsoK.REASON_FAIL, 1);
                Assert.AreEqual(Phase(bag) != AsoK.PHASE_FAILED, next, "case " + mask);
            }
        }

        [TestCase(AsoK.PHASE_ENDED)]
        [TestCase(AsoK.PHASE_FAILED)]
        public void EditReloadAll_StartsMediaThatIsOverAgain(int phase)
        {
            object[] bag = Instance();
            C2Bag.I(bag)[AsoK.I_PHASE] = phase;
            C2Bag.I(bag)[AsoK.I_FAIL_REASON] = AsoK.FAIL_TIMEOUT;
            AsoAuthority.EditReloadAll(bag);
            Assert.AreNotEqual(Media, C2Bag.I(bag)[AsoK.I_MEDIA_ID]);
            Assert.AreEqual(AsoK.PHASE_LOADING, Phase(bag));
            Assert.AreEqual("https://example.com/current.mp4", C2Bag.MainUrl(bag));
            Assert.AreEqual(0.0, AnchorMedia(bag));
            Assert.AreEqual(AsoK.FAIL_NONE, C2Bag.I(bag)[AsoK.I_FAIL_REASON]);
        }

        private static object[] Fresh()
        {
            object[] bag = C2Bag.New();
            C2Bag.Roster(bag, Me);
            C2Bag.Authority(bag);
            return bag;
        }

        [Test]
        public void Autoplay_StartsTheDefaultUrl()
        {
            object[] bag = Fresh();
            C2Bag.Cfg(bag)[AsoK.CI_AUTOPLAY] = 1;
            bag[AsoK.BAG_CFG_URL] = new[] { C2Bag.Url("https://example.com/lobby.mp4?t=90"), C2Bag.Url("https://example.com/lobby-mobile.mp4") };
            AsoAuthority.Autoplay(bag);
            Assert.AreEqual(AsoK.PHASE_LOADING, Phase(bag));
            Assert.AreEqual("https://example.com/lobby.mp4?t=90", C2Bag.MainUrl(bag));
            Assert.AreEqual("https://example.com/lobby-mobile.mp4", ((VRCUrl[])bag[AsoK.BAG_U])[AsoK.U_ALT].Get());
            Assert.AreEqual(-1, C2Bag.I(bag)[AsoK.I_ADDED_BY]);
            Assert.AreEqual(0, C2Bag.I(bag)[AsoK.I_ENTRY_ID]);
            Assert.AreEqual(90.0, AnchorMedia(bag));
        }

        [Test]
        public void Autoplay_StartsTheFirstTrackOfThePlaylist()
        {
            object[] bag = Fresh();
            C2Bag.Playlists(bag, new[] { "https://example.com/a.mp4" }, new[] { "https://example.com/b.mp4", "https://example.com/c.mp4" });
            C2Bag.Cfg(bag)[AsoK.CI_AUTOPLAY] = 2;
            C2Bag.Cfg(bag)[AsoK.CI_AUTOPLAY_LIST] = 1;
            AsoAuthority.Autoplay(bag);
            Assert.AreEqual("https://example.com/b.mp4", C2Bag.MainUrl(bag));
            Assert.AreEqual(1, C2Bag.I(bag)[AsoK.I_LIST_INDEX]);
            Assert.AreEqual(0, C2Bag.I(bag)[AsoK.I_TRACK_INDEX]);
        }

        [TestCase(0, 0)]
        [TestCase(1, 0)]
        [TestCase(2, 0)]
        [TestCase(2, 5)]
        [TestCase(2, -1)]
        [TestCase(7, 0)]
        public void Autoplay_WithNothingConfiguredStartsNothing(int mode, int list)
        {
            object[] bag = Fresh();
            C2Bag.Cfg(bag)[AsoK.CI_AUTOPLAY] = mode;
            C2Bag.Cfg(bag)[AsoK.CI_AUTOPLAY_LIST] = list;
            AsoAuthority.Autoplay(bag);
            Assert.AreEqual(AsoK.PHASE_IDLE, Phase(bag));
            Assert.AreEqual(0, C2Bag.I(bag)[AsoK.I_MEDIA_ID]);
        }

        [Test]
        public void Autoplay_DoesNotReplaceMedia()
        {
            object[] bag = Instance();
            C2Bag.Cfg(bag)[AsoK.CI_AUTOPLAY] = 1;
            bag[AsoK.BAG_CFG_URL] = new[] { C2Bag.Url("https://example.com/lobby.mp4"), VRCUrl.Empty };
            AsoAuthority.Autoplay(bag);
            Assert.AreEqual(Media, C2Bag.I(bag)[AsoK.I_MEDIA_ID]);
        }

        [Test]
        public void Disc_RenewsTheStampAndForgetsEveryStickyEndVote()
        {
            object[] bag = Instance();
            C2Bag.SetRs(bag, A, AsoK.RS_ENDED_DISC, Disc);
            AsoAuthority.Disc(bag);
            Assert.AreNotEqual(Disc, DiscSeq(bag));
            Assert.AreNotEqual(0, DiscSeq(bag));
            Assert.AreEqual(0, C2Bag.Rs(bag, A, AsoK.RS_ENDED_DISC));
        }

        [Test]
        public void EveryEditThatMovesTheAnchorRenewsDiscSeqSoOldEndVotesDoNotCount()
        {
            object[] bag = Instance();
            int last = Disc;
            AsoAuthority.EditSeek(bag, 10.0);
            Assert.AreNotEqual(last, DiscSeq(bag));
            last = DiscSeq(bag);
            AsoAuthority.EditSpeed(bag, 1.5);
            Assert.AreNotEqual(last, DiscSeq(bag));
            last = DiscSeq(bag);
            AsoAuthority.EditAB(bag, 5.0, 50.0);
            Assert.AreNotEqual(last, DiscSeq(bag));
            last = DiscSeq(bag);
            AsoAuthority.EditRepeat(bag, AsoK.REPEAT_ONE);
            Assert.AreNotEqual(last, DiscSeq(bag));
            last = DiscSeq(bag);
            AsoAuthority.EditPause(bag);
            Assert.AreNotEqual(last, DiscSeq(bag));
            last = DiscSeq(bag);
            AsoAuthority.EditResume(bag);
            Assert.AreNotEqual(last, DiscSeq(bag));
        }
    }
}
