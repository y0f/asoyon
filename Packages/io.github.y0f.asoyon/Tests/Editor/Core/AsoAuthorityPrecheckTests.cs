using Asoyon.Core;
using NUnit.Framework;
using VRC.SDKBase;

namespace Asoyon.Tests
{
    // The checks run in this order: arguments, permission, URLs, media support.
    public class AsoAuthorityPrecheckTests
    {
        private const int Me = C2Bag.Me;
        private const int A = 6;
        private const int Media = 77;
        private const string Video = "https://example.com/video.mp4";

        private static object[] Instance()
        {
            object[] bag = C2Bag.New();
            C2Bag.Roster(bag, Me, A);
            C2Bag.Authority(bag);
            C2Bag.Playing(bag, Media, 600.0, 30.0);
            C2Bag.Playlists(bag, new[] { "https://example.com/1.mp4", "https://example.com/2.mp4" });
            return bag;
        }

        private static int Pre(object[] bag, int kind, int[] ints, double[] doubles = null, object[] objects = null, int caller = A, int flags = 0)
        {
            return AsoAuthority.Precheck(bag, kind, ints, doubles ?? C2Bag.Doubles(), objects ?? C2Bag.Objects(), caller, flags);
        }

        private static void Lock(object[] bag) { C2Bag.I(bag)[AsoK.I_FLAGS] |= AsoK.F_LOCKED; }

        [TestCase(AsoK.REQ_SET_REPEAT, -1, 0, 0, AsoK.RES_INVALID)]
        [TestCase(AsoK.REQ_SET_REPEAT, AsoK.REPEAT_NONE, 0, 0, AsoK.RES_OK)]
        [TestCase(AsoK.REQ_SET_REPEAT, AsoK.REPEAT_ALL, 0, 0, AsoK.RES_OK)]
        [TestCase(AsoK.REQ_SET_REPEAT, 3, 0, 0, AsoK.RES_INVALID)]
        [TestCase(AsoK.REQ_SET_SHUFFLE, 0, 0, 0, AsoK.RES_OK)]
        [TestCase(AsoK.REQ_SET_SHUFFLE, 1, 0, 0, AsoK.RES_OK)]
        [TestCase(AsoK.REQ_SET_SHUFFLE, 2, 0, 0, AsoK.RES_INVALID)]
        [TestCase(AsoK.REQ_SET_SHUFFLE, -1, 0, 0, AsoK.RES_INVALID)]
        [TestCase(AsoK.REQ_SET_PAUSED, Media, 0, 1, AsoK.RES_OK)]
        [TestCase(AsoK.REQ_SET_PAUSED, Media, 0, 2, AsoK.RES_INVALID)]
        [TestCase(AsoK.REQ_ADVANCE, Media, 1, 0, AsoK.RES_OK)]
        [TestCase(AsoK.REQ_ADVANCE, Media, -1, 0, AsoK.RES_OK)]
        [TestCase(AsoK.REQ_ADVANCE, Media, 0, 0, AsoK.RES_INVALID)]
        [TestCase(AsoK.REQ_ADVANCE, Media, 2, 0, AsoK.RES_INVALID)]
        [TestCase(AsoK.REQ_SET_VIDEO_MODE, Media, 0, 0, AsoK.RES_OK)]
        [TestCase(AsoK.REQ_SET_VIDEO_MODE, Media, 4, 2, AsoK.RES_OK)]
        [TestCase(AsoK.REQ_SET_VIDEO_MODE, Media, 12, 1, AsoK.RES_OK)]
        [TestCase(AsoK.REQ_SET_VIDEO_MODE, Media, 5, 0, AsoK.RES_INVALID)]
        [TestCase(AsoK.REQ_SET_VIDEO_MODE, Media, 13, 0, AsoK.RES_INVALID)]
        [TestCase(AsoK.REQ_SET_VIDEO_MODE, Media, 16, 0, AsoK.RES_INVALID)]
        [TestCase(AsoK.REQ_SET_VIDEO_MODE, Media, -1, 0, AsoK.RES_INVALID)]
        [TestCase(AsoK.REQ_SET_VIDEO_MODE, Media, 0, 3, AsoK.RES_INVALID)]
        [TestCase(AsoK.REQ_SET_VIDEO_MODE, Media, 0, -1, AsoK.RES_INVALID)]
        [TestCase(AsoK.REQ_SET_BACKEND_HINT, Media, AsoK.BACKEND_AVPRO, 0, AsoK.RES_OK)]
        [TestCase(AsoK.REQ_SET_BACKEND_HINT, Media, AsoK.BACKEND_SIM, 0, AsoK.RES_INVALID)]
        [TestCase(AsoK.REQ_SET_BACKEND_HINT, Media, -1, 0, AsoK.RES_INVALID)]
        [TestCase(AsoK.REQ_PLAY_ENTRY, Media, 0, 0, AsoK.RES_INVALID)]
        [TestCase(AsoK.REQ_PLAY_ENTRY, Media, 123, 0, AsoK.RES_OK)]
        [TestCase(AsoK.REQ_QUEUE_REMOVE, 0, 0, 0, AsoK.RES_INVALID)]
        [TestCase(AsoK.REQ_PLAY_TRACK, Media, 0, 0, AsoK.RES_OK)]
        [TestCase(AsoK.REQ_PLAY_TRACK, Media, 0, 1, AsoK.RES_OK)]
        [TestCase(AsoK.REQ_PLAY_TRACK, Media, 0, 2, AsoK.RES_INVALID)]
        [TestCase(AsoK.REQ_PLAY_TRACK, Media, 0, -1, AsoK.RES_INVALID)]
        [TestCase(AsoK.REQ_PLAY_TRACK, Media, 1, 0, AsoK.RES_INVALID)]
        [TestCase(AsoK.REQ_PLAY_TRACK, Media, -1, 0, AsoK.RES_INVALID)]
        [TestCase(AsoK.REQ_PLAY_TRACK, Media, int.MaxValue, 0, AsoK.RES_INVALID)]
        [TestCase(AsoK.REQ_PLAY_TRACK, Media, int.MinValue, 0, AsoK.RES_INVALID)]
        [TestCase(AsoK.REQ_PLAY_TRACK, Media, 0, int.MaxValue, AsoK.RES_INVALID)]
        [TestCase(AsoK.REQ_STOP, Media, 0, 0, AsoK.RES_OK)]
        [TestCase(0, 0, 0, 0, AsoK.RES_INVALID)]
        [TestCase(24, 0, 0, 0, AsoK.RES_INVALID)]
        [TestCase(-5, 0, 0, 0, AsoK.RES_INVALID)]
        public void EveryEnumAndIndexIsInRange(int kind, int a0, int a1, int a2, int expected)
        {
            Assert.AreEqual(expected, Pre(Instance(), kind, C2Bag.Ints(a0, a1, a2)));
        }

        [TestCase(AsoK.REQ_SEEK, double.NaN, 0.0, AsoK.RES_INVALID)]
        [TestCase(AsoK.REQ_SEEK, double.PositiveInfinity, 0.0, AsoK.RES_INVALID)]
        [TestCase(AsoK.REQ_SEEK, double.NegativeInfinity, 0.0, AsoK.RES_INVALID)]
        [TestCase(AsoK.REQ_SEEK, 12.5, 0.0, AsoK.RES_OK)]
        [TestCase(AsoK.REQ_SEEK, -3.0, 0.0, AsoK.RES_OK)]
        [TestCase(AsoK.REQ_SEEK, 1.0e9, 0.0, AsoK.RES_OK)]
        [TestCase(AsoK.REQ_SET_SPEED, double.NaN, 0.0, AsoK.RES_INVALID)]
        [TestCase(AsoK.REQ_SET_SPEED, double.PositiveInfinity, 0.0, AsoK.RES_INVALID)]
        [TestCase(AsoK.REQ_SET_SPEED, 0.2, 0.0, AsoK.RES_INVALID)]
        [TestCase(AsoK.REQ_SET_SPEED, 0.0, 0.0, AsoK.RES_INVALID)]
        [TestCase(AsoK.REQ_SET_SPEED, -1.0, 0.0, AsoK.RES_INVALID)]
        [TestCase(AsoK.REQ_SET_SPEED, 0.25, 0.0, AsoK.RES_OK)]
        [TestCase(AsoK.REQ_SET_SPEED, 2.0, 0.0, AsoK.RES_OK)]
        [TestCase(AsoK.REQ_SET_SPEED, 2.01, 0.0, AsoK.RES_INVALID)]
        [TestCase(AsoK.REQ_SET_AB, double.NaN, 5.0, AsoK.RES_INVALID)]
        [TestCase(AsoK.REQ_SET_AB, 1.0, double.PositiveInfinity, AsoK.RES_INVALID)]
        [TestCase(AsoK.REQ_SET_AB, -1.0, 5.0, AsoK.RES_INVALID)]
        [TestCase(AsoK.REQ_SET_AB, 2.0, 5.0, AsoK.RES_OK)]
        [TestCase(AsoK.REQ_SET_AB, 5.0, 2.0, AsoK.RES_OK)]
        [TestCase(AsoK.REQ_SET_AB, -1.0, -1.0, AsoK.RES_OK)]
        public void EveryFloatIsFiniteAndInRange(int kind, double d0, double d1, int expected)
        {
            Assert.AreEqual(expected, Pre(Instance(), kind, C2Bag.Ints(Media), C2Bag.Doubles(d0, d1)));
        }

        [Test]
        public void TheSpeedLimitsToleratingFloatRoundingAreTheConfiguredOnes()
        {
            object[] bag = Instance();
            C2Bag.CfgD(bag)[AsoK.CD_SPEED_MIN] = 0.5;
            C2Bag.CfgD(bag)[AsoK.CD_SPEED_MAX] = 1.1;
            Assert.AreEqual(AsoK.RES_INVALID, Pre(bag, AsoK.REQ_SET_SPEED, C2Bag.Ints(Media), C2Bag.Doubles(0.25)));
            Assert.AreEqual(AsoK.RES_OK, Pre(bag, AsoK.REQ_SET_SPEED, C2Bag.Ints(Media), C2Bag.Doubles((float)1.1)));
            Assert.AreEqual(AsoK.RES_INVALID, Pre(bag, AsoK.REQ_SET_SPEED, C2Bag.Ints(Media), C2Bag.Doubles(1.2)));
        }

        [TestCase(0, 1, AsoK.RES_INVALID)]
        [TestCase(-4, 1, AsoK.RES_INVALID)]
        [TestCase(A, 2, AsoK.RES_INVALID)]
        [TestCase(A, -1, AsoK.RES_INVALID)]
        [TestCase(A, 1, AsoK.RES_OK)]
        [TestCase(A, 0, AsoK.RES_OK)]
        public void GrantArguments(int playerId, int granted, int expected)
        {
            Assert.AreEqual(expected, Pre(Instance(), AsoK.REQ_GRANT, C2Bag.Ints(playerId, granted), null, null, A, AsoK.RF_INSTANCE_OWNER));
        }

        [TestCase(-1, AsoK.RES_INVALID)]
        [TestCase(0, AsoK.RES_OK)]
        [TestCase(AsoK.SUB_URL_MAX - 1, AsoK.RES_OK)]
        [TestCase(AsoK.SUB_URL_MAX, AsoK.RES_INVALID)]
        public void SubtitleIndexIsInRange(int index, int expected)
        {
            Assert.AreEqual(expected, Pre(Instance(), AsoK.REQ_REMOVE_SUBTITLE, C2Bag.Ints(Media, index, 0), null, null, A, AsoK.RF_MASTER));
        }

        [Test]
        public void AnInvalidArgumentIsReportedBeforeTheMissingPermission()
        {
            object[] bag = Instance();
            Lock(bag);
            Assert.AreEqual(AsoK.RES_INVALID, Pre(bag, AsoK.REQ_SEEK, C2Bag.Ints(Media), C2Bag.Doubles(double.NaN)));
            Assert.AreEqual(AsoK.RES_INVALID, Pre(bag, AsoK.REQ_SET_LOCKED, C2Bag.Ints(7)));
        }

        [Test]
        public void TheMissingPermissionIsReportedBeforeAnUnsupportedOperation()
        {
            object[] bag = Instance();
            C2Bag.D(bag)[AsoK.D_DURATION] = -1.0;
            Assert.AreEqual(AsoK.RES_UNSUPPORTED, Pre(bag, AsoK.REQ_SEEK, C2Bag.Ints(Media), C2Bag.Doubles(5.0)));
            Lock(bag);
            Assert.AreEqual(AsoK.RES_LOCKED, Pre(bag, AsoK.REQ_SEEK, C2Bag.Ints(Media), C2Bag.Doubles(5.0)));
        }

        [Test]
        public void TheLockAppliesToEveryCallerWithoutTheTierAlsoToTheAuthority()
        {
            object[] bag = Instance();
            Lock(bag);
            int[] seek = C2Bag.Ints(Media);
            Assert.AreEqual(AsoK.RES_LOCKED, Pre(bag, AsoK.REQ_SEEK, seek, C2Bag.Doubles(5.0), null, A, 0));
            Assert.AreEqual(AsoK.RES_LOCKED, Pre(bag, AsoK.REQ_SEEK, seek, C2Bag.Doubles(5.0), null, Me, 0), "being authority gives no permission");
            Assert.AreEqual(AsoK.RES_OK, Pre(bag, AsoK.REQ_SEEK, seek, C2Bag.Doubles(5.0), null, A, AsoK.RF_MASTER));
            Assert.AreEqual(AsoK.RES_OK, Pre(bag, AsoK.REQ_SEEK, seek, C2Bag.Doubles(5.0), null, A, AsoK.RF_ALLOWLISTED));
            bag[AsoK.BAG_GRANTS] = new[] { A };
            Assert.AreEqual(AsoK.RES_OK, Pre(bag, AsoK.REQ_SEEK, seek, C2Bag.Doubles(5.0), null, A, 0), "a grant gives control of a locked player");
        }

        [TestCase(AsoK.REQ_SET_LOCKED, 0, AsoK.RES_PERMISSION)]
        [TestCase(AsoK.REQ_SET_LOCKED, AsoK.RF_MASTER, AsoK.RES_OK)]
        [TestCase(AsoK.REQ_GRANT, 0, AsoK.RES_PERMISSION)]
        [TestCase(AsoK.REQ_GRANT, AsoK.RF_MASTER, AsoK.RES_OK)]
        [TestCase(AsoK.REQ_RELOAD_ALL, 0, AsoK.RES_PERMISSION)]
        [TestCase(AsoK.REQ_RELOAD_ALL, AsoK.RF_MASTER, AsoK.RES_OK)]
        [TestCase(AsoK.REQ_QUEUE_CLEAR, 0, AsoK.RES_PERMISSION)]
        [TestCase(AsoK.REQ_QUEUE_CLEAR, AsoK.RF_MASTER, AsoK.RES_OK)]
        [TestCase(AsoK.REQ_QUEUE_MOVE, 0, AsoK.RES_PERMISSION)]
        [TestCase(AsoK.REQ_QUEUE_MOVE, AsoK.RF_MASTER, AsoK.RES_OK)]
        public void PrivilegedActionsNeedTheirTierAlsoWhenUnlocked(int kind, int flags, int expected)
        {
            Assert.AreEqual(expected, Pre(Instance(), kind, C2Bag.Ints(kind == AsoK.REQ_SET_LOCKED ? 1 : kind == AsoK.REQ_RELOAD_ALL ? Media : A, 1), null, null, A, flags));
        }

        [TestCase(AsoK.PHASE_PLAYING, false, 0, AsoK.RES_PERMISSION)]
        [TestCase(AsoK.PHASE_ENDED, false, 0, AsoK.RES_PERMISSION)]
        [TestCase(AsoK.PHASE_FAILED, false, 0, AsoK.RES_OK)]
        [TestCase(AsoK.PHASE_FAILED, true, 0, AsoK.RES_LOCKED)]
        [TestCase(AsoK.PHASE_FAILED, true, AsoK.RF_MASTER, AsoK.RES_OK)]
        public void WhoMayPlayALinkMayRestartMediaThatFailedForEveryone(int phase, bool locked, int flags, int expected)
        {
            object[] bag = Instance();
            C2Bag.I(bag)[AsoK.I_PHASE] = phase;
            if (locked) Lock(bag);
            Assert.AreEqual(expected, Pre(bag, AsoK.REQ_RELOAD_ALL, C2Bag.Ints(Media), null, null, A, flags));
        }

        [Test]
        public void ASecondRestartIsTooLateInsteadOfForbidden()
        {
            object[] bag = Instance();
            int[] ints = C2Bag.Ints(Media - 1);
            Assert.AreEqual(AsoK.RES_OK, Pre(bag, AsoK.REQ_RELOAD_ALL, ints));
            Assert.AreEqual(AsoK.RES_STALE, AsoAuthority.Apply(bag, A, AsoK.REQ_RELOAD_ALL, ints, C2Bag.Doubles(), C2Bag.Objects()));
            Assert.AreEqual(0, C2Bag.I(bag)[AsoK.I_RELOAD_SEQ]);
        }

        [Test]
        public void TheAdderOfTheCurrentMediaMaySetItsTitle()
        {
            object[] bag = Instance();
            C2Bag.I(bag)[AsoK.I_ADDED_BY] = A;
            object[] title = C2Bag.Objects("a title");
            Assert.AreEqual(AsoK.RES_OK, Pre(bag, AsoK.REQ_SET_TITLE, C2Bag.Ints(Media), null, title, A));
            Assert.AreEqual(AsoK.RES_PERMISSION, Pre(bag, AsoK.REQ_SET_TITLE, C2Bag.Ints(Media), null, title, Me));
            Assert.AreEqual(AsoK.RES_OK, Pre(bag, AsoK.REQ_SET_TITLE, C2Bag.Ints(Media), null, title, Me, AsoK.RF_MASTER));
        }

        [Test]
        public void TheAdderOfAWaitingEntryMaySetItsTitle()
        {
            object[] bag = Instance();
            int id = C2Bag.UserEntryId(A, 1);
            AsoQueue.Enqueue(bag, id, C2Bag.Url(Video), VRCUrl.Empty, "", A, 0, VRCUrl.Empty, "");
            Lock(bag);
            C2Bag.I(bag)[AsoK.I_ADDED_BY] = Me;
            int[] ints = C2Bag.Ints(Media, id);
            object[] title = C2Bag.Objects("a title");
            Assert.AreEqual(AsoK.RES_OK, Pre(bag, AsoK.REQ_SET_TITLE, ints, null, title, A));
            Assert.AreEqual(AsoK.RES_PERMISSION, Pre(bag, AsoK.REQ_SET_TITLE, ints, null, title, Me), "the adder of the current media has no say over the queue");
            Assert.AreEqual(AsoK.RES_OK, Pre(bag, AsoK.REQ_SET_TITLE, ints, null, title, Me, AsoK.RF_MASTER));
            Assert.AreEqual(AsoK.RES_OK, Pre(bag, AsoK.REQ_SET_TITLE, C2Bag.Ints(Media, id + 1), null, title, Me), "for an entry that is gone the answer is that it is too late");
            C2Bag.I(bag)[AsoK.I_PHASE] = AsoK.PHASE_IDLE;
            C2Bag.I(bag)[AsoK.I_MEDIA_ID] = 0;
            Assert.AreEqual(AsoK.RES_OK, Pre(bag, AsoK.REQ_SET_TITLE, ints, null, title, A));
        }

        [Test]
        public void ASubtitleTrackMayBeRemovedByThePlayerWhoAddedIt()
        {
            object[] bag = Instance();
            C2Bag.I(bag)[AsoK.I_ADDED_BY] = 9;
            bag[AsoK.BAG_SUB_URL] = new[] { new VRCUrl("https://example.com/a.srt"), new VRCUrl("https://example.com/b.srt") };
            bag[AsoK.BAG_SUB_LANG] = new[] { "en", "ja" };
            bag[AsoK.BAG_SUB_BY] = new[] { 9, A };
            Assert.AreEqual(AsoK.RES_OK, Pre(bag, AsoK.REQ_REMOVE_SUBTITLE, C2Bag.Ints(Media, 1, 0), null, null, A));
            Assert.AreEqual(AsoK.RES_PERMISSION, Pre(bag, AsoK.REQ_REMOVE_SUBTITLE, C2Bag.Ints(Media, 0, 0), null, null, A));
            Assert.AreEqual(AsoK.RES_PERMISSION, Pre(bag, AsoK.REQ_REMOVE_SUBTITLE, C2Bag.Ints(Media, 3, 0), null, null, A));
            Assert.AreEqual(AsoK.RES_OK, Pre(bag, AsoK.REQ_REMOVE_SUBTITLE, C2Bag.Ints(Media, 0, 0), null, null, 9));
        }

        [TestCase(AsoK.PHASE_PLAYING, 600.0, false, AsoK.RES_OK)]
        [TestCase(AsoK.PHASE_LOADING, 0.0, false, AsoK.RES_OK)]
        [TestCase(AsoK.PHASE_ENDED, 600.0, false, AsoK.RES_OK)]
        [TestCase(AsoK.PHASE_IDLE, 0.0, false, AsoK.RES_UNSUPPORTED)]
        [TestCase(AsoK.PHASE_FAILED, 0.0, false, AsoK.RES_UNSUPPORTED)]
        [TestCase(AsoK.PHASE_PLAYING, -1.0, false, AsoK.RES_UNSUPPORTED)]
        [TestCase(AsoK.PHASE_PLAYING, -1.0, true, AsoK.RES_UNSUPPORTED)]
        public void SeekAndABNeedMediaThatHasAPosition(int phase, double duration, bool liveHint, int expected)
        {
            object[] bag = Instance();
            C2Bag.I(bag)[AsoK.I_PHASE] = phase;
            C2Bag.D(bag)[AsoK.D_DURATION] = duration;
            if (liveHint) C2Bag.I(bag)[AsoK.I_FLAGS] |= AsoK.F_LIVE_HINT;
            Assert.AreEqual(expected, Pre(bag, AsoK.REQ_SEEK, C2Bag.Ints(Media), C2Bag.Doubles(5.0)));
            Assert.AreEqual(expected, Pre(bag, AsoK.REQ_SET_AB, C2Bag.Ints(Media), C2Bag.Doubles(5.0, 20.0)));
        }

        [Test]
        public void SpeedIsRefusedForLiveMedia()
        {
            object[] bag = Instance();
            Assert.AreEqual(AsoK.RES_OK, Pre(bag, AsoK.REQ_SET_SPEED, C2Bag.Ints(Media), C2Bag.Doubles(1.5)));
            C2Bag.D(bag)[AsoK.D_DURATION] = -1.0;
            Assert.AreEqual(AsoK.RES_UNSUPPORTED, Pre(bag, AsoK.REQ_SET_SPEED, C2Bag.Ints(Media), C2Bag.Doubles(1.5)));
        }

        [Test]
        public void PauseTitleAndSubtitlesNeedMedia()
        {
            object[] bag = Instance();
            C2Bag.I(bag)[AsoK.I_PHASE] = AsoK.PHASE_IDLE;
            C2Bag.I(bag)[AsoK.I_MEDIA_ID] = 0;
            Assert.AreEqual(AsoK.RES_UNSUPPORTED, Pre(bag, AsoK.REQ_SET_PAUSED, C2Bag.Ints(0, 0, 1)));
            Assert.AreEqual(AsoK.RES_UNSUPPORTED, Pre(bag, AsoK.REQ_SET_TITLE, C2Bag.Ints(0), null, C2Bag.Objects("t"), A, AsoK.RF_MASTER));
            Assert.AreEqual(AsoK.RES_UNSUPPORTED, Pre(bag, AsoK.REQ_REMOVE_SUBTITLE, C2Bag.Ints(0, 0, 0), null, null, A, AsoK.RF_MASTER));
            C2Bag.I(bag)[AsoK.I_PHASE] = AsoK.PHASE_FAILED;
            Assert.AreEqual(AsoK.RES_UNSUPPORTED, Pre(bag, AsoK.REQ_SET_PAUSED, C2Bag.Ints(0, 0, 0)));
        }

        [Test]
        public void PrecheckChangesNothing()
        {
            object[] bag = Instance();
            int[] before = (int[])C2Bag.I(bag).Clone();
            double[] beforeD = (double[])C2Bag.D(bag).Clone();
            for (int kind = 0; kind <= 24; kind++) Pre(bag, kind, C2Bag.Ints(Media, 1, 0), C2Bag.Doubles(1.0, 9.0), C2Bag.Objects(C2Bag.Url(Video), VRCUrl.Empty, "t", VRCUrl.Empty, ""));
            Assert.AreEqual(before, C2Bag.I(bag));
            Assert.AreEqual(beforeD, C2Bag.D(bag));
        }

        [TestCase(Video, AsoK.RES_OK)]
        [TestCase("http://example.com/video.mp4", AsoK.RES_OK)]
        [TestCase("rtsp://example.com/live", AsoK.RES_OK)]
        [TestCase("rtmps://example.com/live", AsoK.RES_OK)]
        [TestCase("ftp://example.com/video.mp4", AsoK.RES_FILTER)]
        [TestCase("file://example.com/video.mp4", AsoK.RES_FILTER)]
        [TestCase("example.com/video.mp4", AsoK.RES_INVALID)]
        [TestCase("", AsoK.RES_INVALID)]
        public void PlayUrlChecksTheScheme(string url, int expected)
        {
            object[] urls = C2Bag.Objects(C2Bag.Url(url), VRCUrl.Empty);
            Assert.AreEqual(expected, Pre(Instance(), AsoK.REQ_PLAY_URL, C2Bag.Ints(Media, 0), C2Bag.Doubles(-1.0), urls));
        }

        [Test]
        public void AMissingMainUrlIsInvalid()
        {
            Assert.AreEqual(AsoK.RES_INVALID, Pre(Instance(), AsoK.REQ_PLAY_URL, C2Bag.Ints(Media, 0), C2Bag.Doubles(-1.0), C2Bag.Objects(null, null)));
            Assert.AreEqual(AsoK.RES_INVALID, Pre(Instance(), AsoK.REQ_ADD_SUBTITLE, C2Bag.Ints(Media), null, C2Bag.Objects(VRCUrl.Empty, "en"), A, AsoK.RF_MASTER));
        }

        [Test]
        public void UrlLengthIsLimited()
        {
            object[] bag = Instance();
            string prefix = "https://example.com/";
            string atLimit = prefix + new string('a', 512 - prefix.Length);
            Assert.AreEqual(AsoK.RES_OK, Pre(bag, AsoK.REQ_PLAY_URL, C2Bag.Ints(Media, 0), C2Bag.Doubles(-1.0), C2Bag.Objects(C2Bag.Url(atLimit), VRCUrl.Empty)));
            Assert.AreEqual(AsoK.RES_FILTER, Pre(bag, AsoK.REQ_PLAY_URL, C2Bag.Ints(Media, 0), C2Bag.Doubles(-1.0), C2Bag.Objects(C2Bag.Url(atLimit + "a"), VRCUrl.Empty)));
            Assert.AreEqual(AsoK.RES_FILTER, Pre(bag, AsoK.REQ_PLAY_URL, C2Bag.Ints(Media, 0), C2Bag.Doubles(-1.0), C2Bag.Objects(C2Bag.Url(Video), C2Bag.Url(atLimit + "a"))), "the alternate URL too");

            int id = C2Bag.UserEntryId(A, 1);
            string sub = prefix + new string('s', 256 - prefix.Length);
            Assert.AreEqual(AsoK.RES_OK, Pre(bag, AsoK.REQ_ENQUEUE, C2Bag.Ints(id, 0), null, C2Bag.Objects(C2Bag.Url(Video), VRCUrl.Empty, "t", C2Bag.Url(sub), "en")));
            Assert.AreEqual(AsoK.RES_FILTER, Pre(bag, AsoK.REQ_ENQUEUE, C2Bag.Ints(id, 0), null, C2Bag.Objects(C2Bag.Url(Video), VRCUrl.Empty, "t", C2Bag.Url(sub + "s"), "en")));
        }

        [Test]
        public void TheDomainFilterCoversMainAlternateAndSubtitleUrls()
        {
            object[] bag = Instance();
            C2Bag.Cfg(bag)[AsoK.CI_DOMAIN_MODE] = 2;
            bag[AsoK.BAG_CFG_DOMAINS] = new[] { "*.blocked.test" };
            VRCUrl bad = C2Bag.Url("https://cdn.blocked.test/video.mp4");
            VRCUrl good = C2Bag.Url(Video);
            int id = C2Bag.UserEntryId(A, 1);
            Assert.AreEqual(AsoK.RES_FILTER, Pre(bag, AsoK.REQ_PLAY_URL, C2Bag.Ints(Media, 0), C2Bag.Doubles(-1.0), C2Bag.Objects(bad, VRCUrl.Empty)));
            Assert.AreEqual(AsoK.RES_FILTER, Pre(bag, AsoK.REQ_PLAY_URL, C2Bag.Ints(Media, 0), C2Bag.Doubles(-1.0), C2Bag.Objects(good, bad)));
            Assert.AreEqual(AsoK.RES_OK, Pre(bag, AsoK.REQ_PLAY_URL, C2Bag.Ints(Media, 0), C2Bag.Doubles(-1.0), C2Bag.Objects(good, good)));
            Assert.AreEqual(AsoK.RES_FILTER, Pre(bag, AsoK.REQ_ENQUEUE, C2Bag.Ints(id, 0), null, C2Bag.Objects(good, VRCUrl.Empty, "t", bad, "en")));
            Assert.AreEqual(AsoK.RES_FILTER, Pre(bag, AsoK.REQ_ADD_SUBTITLE, C2Bag.Ints(Media), null, C2Bag.Objects(bad, "en"), A, AsoK.RF_MASTER));
            Assert.AreEqual(AsoK.RES_OK, Pre(bag, AsoK.REQ_ADD_SUBTITLE, C2Bag.Ints(Media), null, C2Bag.Objects(C2Bag.Url("https://example.com/a.srt"), "en"), A, AsoK.RF_MASTER));
        }

        [Test]
        public void TheMissingPermissionIsReportedBeforeTheFilter()
        {
            object[] bag = Instance();
            C2Bag.Cfg(bag)[AsoK.CI_DOMAIN_MODE] = 2;
            bag[AsoK.BAG_CFG_DOMAINS] = new[] { "example.com" };
            Lock(bag);
            Assert.AreEqual(AsoK.RES_LOCKED, Pre(bag, AsoK.REQ_PLAY_URL, C2Bag.Ints(Media, 0), C2Bag.Doubles(-1.0), C2Bag.Objects(C2Bag.Url(Video), VRCUrl.Empty)));
            Assert.AreEqual(AsoK.RES_FILTER, Pre(bag, AsoK.REQ_PLAY_URL, C2Bag.Ints(Media, 0), C2Bag.Doubles(-1.0), C2Bag.Objects(C2Bag.Url(Video), VRCUrl.Empty), A, AsoK.RF_MASTER));
        }

        [Test]
        public void ASubtitleUrlIsFetchedOverHttpOnly()
        {
            object[] bag = Instance();
            Assert.AreEqual(AsoK.RES_FILTER, Pre(bag, AsoK.REQ_ADD_SUBTITLE, C2Bag.Ints(Media), null, C2Bag.Objects(C2Bag.Url("rtsp://example.com/a.srt"), "en"), A, AsoK.RF_MASTER));
            Assert.AreEqual(AsoK.RES_OK, Pre(bag, AsoK.REQ_ADD_SUBTITLE, C2Bag.Ints(Media), null, C2Bag.Objects(C2Bag.Url("http://example.com/a.srt"), "en"), A, AsoK.RF_MASTER));
        }

        [Test]
        public void ANonFiniteStartPositionIsInvalid()
        {
            object[] urls = C2Bag.Objects(C2Bag.Url(Video), VRCUrl.Empty);
            Assert.AreEqual(AsoK.RES_INVALID, Pre(Instance(), AsoK.REQ_PLAY_URL, C2Bag.Ints(Media, 0), C2Bag.Doubles(double.NaN), urls));
            Assert.AreEqual(AsoK.RES_INVALID, Pre(Instance(), AsoK.REQ_PLAY_URL, C2Bag.Ints(Media, 0), C2Bag.Doubles(double.PositiveInfinity), urls));
            Assert.AreEqual(AsoK.RES_INVALID, Pre(Instance(), AsoK.REQ_PLAY_URL, C2Bag.Ints(Media, 6), C2Bag.Doubles(0.0), urls), "backend hint 3");
        }

        [TestCase(0, AsoK.RES_INVALID, TestName = "EnqueueNeedsAnEntryId")]
        [TestCase((9 << 16) | 1, AsoK.RES_INVALID, TestName = "EnqueueRefusesAnIdFromAnotherPlayersIdSpace")]
        [TestCase(0x40000000 | 1, AsoK.RES_INVALID, TestName = "EnqueueRefusesAPlaylistId")]
        [TestCase(A << 16, AsoK.RES_INVALID, TestName = "EnqueueRefusesSequenceZero")]
        [TestCase(-1, AsoK.RES_INVALID, TestName = "EnqueueRefusesANegativeId")]
        public void EnqueueEntryId(int id, int expected)
        {
            object[] entry = C2Bag.Objects(C2Bag.Url(Video), VRCUrl.Empty, "t", VRCUrl.Empty, "");
            Assert.AreEqual(expected, Pre(Instance(), AsoK.REQ_ENQUEUE, C2Bag.Ints(id, 0), null, entry));
        }

        [Test]
        public void EnqueueAcceptsTheCallersOwnId()
        {
            object[] entry = C2Bag.Objects(C2Bag.Url(Video), VRCUrl.Empty, "t", VRCUrl.Empty, "");
            Assert.AreEqual(AsoK.RES_OK, Pre(Instance(), AsoK.REQ_ENQUEUE, C2Bag.Ints(C2Bag.UserEntryId(A, 1), 0), null, entry));
            Assert.AreEqual(AsoK.RES_OK, Pre(Instance(), AsoK.REQ_ENQUEUE, C2Bag.Ints(C2Bag.UserEntryId(A, 0xFFFF), AsoK.EF_LIVE), null, entry));
        }

        [Test]
        public void RemovingAnotherPlayersQueueEntryNeedsTheLockTier()
        {
            object[] bag = Instance();
            int mine = C2Bag.UserEntryId(A, 1);
            int theirs = C2Bag.UserEntryId(9, 1);
            AsoQueue.Enqueue(bag, mine, C2Bag.Url(Video), VRCUrl.Empty, "", A, 0, VRCUrl.Empty, "");
            AsoQueue.Enqueue(bag, theirs, C2Bag.Url(Video + "?2"), VRCUrl.Empty, "", 9, 0, VRCUrl.Empty, "");
            Assert.AreEqual(AsoK.RES_OK, Pre(bag, AsoK.REQ_QUEUE_REMOVE, C2Bag.Ints(mine)));
            Assert.AreEqual(AsoK.RES_PERMISSION, Pre(bag, AsoK.REQ_QUEUE_REMOVE, C2Bag.Ints(theirs)));
            Assert.AreEqual(AsoK.RES_OK, Pre(bag, AsoK.REQ_QUEUE_REMOVE, C2Bag.Ints(theirs), null, null, A, AsoK.RF_MASTER));
            Assert.AreEqual(AsoK.RES_OK, Pre(bag, AsoK.REQ_QUEUE_REMOVE, C2Bag.Ints(424242)), "an entry that is gone is answered by Apply");
            Lock(bag);
            Assert.AreEqual(AsoK.RES_OK, Pre(bag, AsoK.REQ_QUEUE_REMOVE, C2Bag.Ints(mine)), "the own entry also while locked");
        }
    }
}
