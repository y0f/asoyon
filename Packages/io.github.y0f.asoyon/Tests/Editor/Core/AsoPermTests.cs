using Asoyon.Core;
using NUnit.Framework;

namespace Asoyon.Tests
{
    public class AsoPermTests
    {
        private const int Other = 9;

        [TestCase(0, false, AsoK.TIER_EVERYONE)]
        [TestCase(0, true, AsoK.TIER_GRANTED)]
        [TestCase(AsoK.RF_SUSPENDED, false, AsoK.TIER_EVERYONE)]
        [TestCase(AsoK.RF_MASTER, false, AsoK.TIER_MASTER)]
        [TestCase(AsoK.RF_MASTER, true, AsoK.TIER_MASTER)]
        [TestCase(AsoK.RF_INSTANCE_OWNER, false, AsoK.TIER_INSTANCE_OWNER)]
        [TestCase(AsoK.RF_MASTER | AsoK.RF_INSTANCE_OWNER, true, AsoK.TIER_INSTANCE_OWNER)]
        [TestCase(AsoK.RF_ALLOWLISTED, false, AsoK.TIER_ALLOWLIST)]
        [TestCase(AsoK.RF_ALLOWLISTED | AsoK.RF_MASTER | AsoK.RF_INSTANCE_OWNER, true, AsoK.TIER_ALLOWLIST)]
        public void TierIsTheHighestThatApplies(int flags, bool granted, int expected)
        {
            object[] bag = C2Bag.New();
            if (granted) bag[AsoK.BAG_GRANTS] = new[] { 3, Other, 12 };
            Assert.AreEqual(expected, AsoPerm.Tier(bag, Other, flags));
        }

        [Test]
        public void MasterAndInstanceOwnerCountOnlyWhenConfigured()
        {
            object[] bag = C2Bag.New();
            bag[AsoK.BAG_GRANTS] = new[] { Other };
            C2Bag.Cfg(bag)[AsoK.CI_MASTER_COUNTS] = 0;
            Assert.AreEqual(AsoK.TIER_GRANTED, AsoPerm.Tier(bag, Other, AsoK.RF_MASTER));
            Assert.AreEqual(AsoK.TIER_INSTANCE_OWNER, AsoPerm.Tier(bag, Other, AsoK.RF_MASTER | AsoK.RF_INSTANCE_OWNER));
            C2Bag.Cfg(bag)[AsoK.CI_INSTANCE_OWNER_COUNTS] = 0;
            Assert.AreEqual(AsoK.TIER_GRANTED, AsoPerm.Tier(bag, Other, AsoK.RF_MASTER | AsoK.RF_INSTANCE_OWNER));
            Assert.AreEqual(AsoK.TIER_EVERYONE, AsoPerm.Tier(bag, 77, AsoK.RF_MASTER | AsoK.RF_INSTANCE_OWNER));
        }

        [Test]
        public void AGrantNamesOnePlayer()
        {
            object[] bag = C2Bag.New();
            bag[AsoK.BAG_GRANTS] = new[] { Other };
            Assert.AreEqual(AsoK.TIER_GRANTED, AsoPerm.Tier(bag, Other, 0));
            Assert.AreEqual(AsoK.TIER_EVERYONE, AsoPerm.Tier(bag, Other + 1, 0));
            bag[AsoK.BAG_GRANTS] = null;
            Assert.AreEqual(AsoK.TIER_EVERYONE, AsoPerm.Tier(bag, Other, 0));
        }

        [TestCase(AsoK.REQ_PLAY_URL, AsoK.ACT_PLAY_URL)]
        [TestCase(AsoK.REQ_ENQUEUE, AsoK.ACT_ENQUEUE)]
        [TestCase(AsoK.REQ_QUEUE_MOVE, AsoK.ACT_QUEUE_MOVE)]
        [TestCase(AsoK.REQ_QUEUE_CLEAR, AsoK.ACT_QUEUE_CLEAR)]
        [TestCase(AsoK.REQ_PLAY_ENTRY, AsoK.ACT_PLAY_ENTRY)]
        [TestCase(AsoK.REQ_PLAY_TRACK, AsoK.ACT_PLAY_TRACK)]
        [TestCase(AsoK.REQ_SET_PAUSED, AsoK.ACT_PAUSE)]
        [TestCase(AsoK.REQ_SEEK, AsoK.ACT_SEEK)]
        [TestCase(AsoK.REQ_SET_SPEED, AsoK.ACT_SPEED)]
        [TestCase(AsoK.REQ_SET_REPEAT, AsoK.ACT_REPEAT)]
        [TestCase(AsoK.REQ_SET_SHUFFLE, AsoK.ACT_SHUFFLE)]
        [TestCase(AsoK.REQ_SET_AB, AsoK.ACT_AB)]
        [TestCase(AsoK.REQ_ADVANCE, AsoK.ACT_ADVANCE)]
        [TestCase(AsoK.REQ_STOP, AsoK.ACT_STOP)]
        [TestCase(AsoK.REQ_SET_LOCKED, AsoK.ACT_LOCK)]
        [TestCase(AsoK.REQ_GRANT, AsoK.ACT_GRANT)]
        [TestCase(AsoK.REQ_SET_VIDEO_MODE, AsoK.ACT_VIDEO_MODE)]
        [TestCase(AsoK.REQ_SET_BACKEND_HINT, AsoK.ACT_BACKEND_HINT)]
        [TestCase(AsoK.REQ_ADD_SUBTITLE, AsoK.ACT_SUBTITLE)]
        [TestCase(AsoK.REQ_REMOVE_SUBTITLE, AsoK.ACT_SUBTITLE)]
        [TestCase(AsoK.REQ_SET_TITLE, AsoK.ACT_TITLE)]
        [TestCase(AsoK.REQ_RELOAD_ALL, AsoK.ACT_RELOAD_ALL)]
        [TestCase(0, -1)]
        [TestCase(24, -1)]
        [TestCase(-3, -1)]
        public void ActionOfMapsEveryRequestKind(int kind, int action)
        {
            Assert.AreEqual(action, AsoPerm.ActionOf(kind, false));
            Assert.AreEqual(action, AsoPerm.ActionOf(kind, true));
        }

        [Test]
        public void ActionOfSeparatesTheCallersOwnQueueEntry()
        {
            Assert.AreEqual(AsoK.ACT_QUEUE_REMOVE_OWN, AsoPerm.ActionOf(AsoK.REQ_QUEUE_REMOVE, true));
            Assert.AreEqual(AsoK.ACT_QUEUE_REMOVE, AsoPerm.ActionOf(AsoK.REQ_QUEUE_REMOVE, false));
        }

        [Test]
        public void EveryRequestKindHasAnAction()
        {
            for (int kind = AsoK.REQ_PLAY_URL; kind <= AsoK.REQ_RELOAD_ALL; kind++)
            {
                int action = AsoPerm.ActionOf(kind, false);
                Assert.GreaterOrEqual(action, 0, "kind " + kind);
                Assert.Less(action, AsoK.ACT_COUNT, "kind " + kind);
            }
        }

        // With lockTier and grantTier at Master.
        [TestCase(AsoK.ACT_PLAY_URL, AsoK.TIER_EVERYONE, AsoK.TIER_GRANTED)]
        [TestCase(AsoK.ACT_PLAY_ENTRY, AsoK.TIER_EVERYONE, AsoK.TIER_GRANTED)]
        [TestCase(AsoK.ACT_PLAY_TRACK, AsoK.TIER_EVERYONE, AsoK.TIER_GRANTED)]
        [TestCase(AsoK.ACT_ENQUEUE, AsoK.TIER_EVERYONE, AsoK.TIER_GRANTED)]
        [TestCase(AsoK.ACT_QUEUE_REMOVE_OWN, AsoK.TIER_EVERYONE, AsoK.TIER_EVERYONE)]
        [TestCase(AsoK.ACT_QUEUE_REMOVE, AsoK.TIER_GRANTED, AsoK.TIER_GRANTED)]
        [TestCase(AsoK.ACT_QUEUE_MOVE, AsoK.TIER_GRANTED, AsoK.TIER_GRANTED)]
        [TestCase(AsoK.ACT_QUEUE_CLEAR, AsoK.TIER_GRANTED, AsoK.TIER_GRANTED)]
        [TestCase(AsoK.ACT_PAUSE, AsoK.TIER_EVERYONE, AsoK.TIER_GRANTED)]
        [TestCase(AsoK.ACT_SEEK, AsoK.TIER_EVERYONE, AsoK.TIER_GRANTED)]
        [TestCase(AsoK.ACT_SPEED, AsoK.TIER_EVERYONE, AsoK.TIER_GRANTED)]
        [TestCase(AsoK.ACT_AB, AsoK.TIER_EVERYONE, AsoK.TIER_GRANTED)]
        [TestCase(AsoK.ACT_ADVANCE, AsoK.TIER_EVERYONE, AsoK.TIER_GRANTED)]
        [TestCase(AsoK.ACT_STOP, AsoK.TIER_EVERYONE, AsoK.TIER_GRANTED)]
        [TestCase(AsoK.ACT_REPEAT, AsoK.TIER_EVERYONE, AsoK.TIER_GRANTED)]
        [TestCase(AsoK.ACT_SHUFFLE, AsoK.TIER_EVERYONE, AsoK.TIER_GRANTED)]
        [TestCase(AsoK.ACT_VIDEO_MODE, AsoK.TIER_EVERYONE, AsoK.TIER_GRANTED)]
        [TestCase(AsoK.ACT_BACKEND_HINT, AsoK.TIER_EVERYONE, AsoK.TIER_GRANTED)]
        [TestCase(AsoK.ACT_SUBTITLE, AsoK.TIER_MASTER, AsoK.TIER_MASTER)]
        [TestCase(AsoK.ACT_TITLE, AsoK.TIER_MASTER, AsoK.TIER_MASTER)]
        [TestCase(AsoK.ACT_LOCK, AsoK.TIER_MASTER, AsoK.TIER_MASTER)]
        [TestCase(AsoK.ACT_GRANT, AsoK.TIER_MASTER, AsoK.TIER_MASTER)]
        [TestCase(AsoK.ACT_RELOAD_ALL, AsoK.TIER_MASTER, AsoK.TIER_MASTER)]
        [TestCase(AsoK.ACT_ROLL_CALL, AsoK.TIER_MASTER, AsoK.TIER_MASTER)]
        public void CheckFollowsTheActionTable(int action, int unlockedTier, int lockedTier)
        {
            // Without baked tables a player falls back to the defaults.
            foreach (bool baked in new[] { true, false })
            {
                object[] bag = C2Bag.New();
                if (!baked) bag[AsoK.BAG_CFG_TIERS] = null;
                for (int tier = AsoK.TIER_EVERYONE; tier <= AsoK.TIER_ALLOWLIST; tier++)
                {
                    C2Bag.I(bag)[AsoK.I_FLAGS] = 0;
                    int unlocked = AsoPerm.Check(bag, action, tier, false);
                    Assert.AreEqual(tier >= unlockedTier ? AsoK.RES_OK : AsoK.RES_PERMISSION, unlocked, "unlocked, tier " + tier + ", baked " + baked);

                    C2Bag.I(bag)[AsoK.I_FLAGS] = AsoK.F_LOCKED;
                    int expected = tier >= lockedTier ? AsoK.RES_OK : (tier >= unlockedTier ? AsoK.RES_LOCKED : AsoK.RES_PERMISSION);
                    Assert.AreEqual(expected, AsoPerm.Check(bag, action, tier, false), "locked, tier " + tier + ", baked " + baked);
                }
            }
        }

        [Test]
        public void TheLockIsNamedOnlyWhenItIsTheReason()
        {
            object[] bag = C2Bag.New();
            C2Bag.I(bag)[AsoK.I_FLAGS] = AsoK.F_LOCKED;
            Assert.AreEqual(AsoK.RES_LOCKED, AsoPerm.Check(bag, AsoK.ACT_SEEK, AsoK.TIER_EVERYONE, false));
            Assert.AreEqual(AsoK.RES_OK, AsoPerm.Check(bag, AsoK.ACT_SEEK, AsoK.TIER_GRANTED, false));
            Assert.AreEqual(AsoK.RES_PERMISSION, AsoPerm.Check(bag, AsoK.ACT_LOCK, AsoK.TIER_GRANTED, false));
            Assert.AreEqual(AsoK.RES_PERMISSION, AsoPerm.Check(bag, AsoK.ACT_GRANT, AsoK.TIER_GRANTED, false));
        }

        [TestCase(AsoK.TIER_EVERYONE, AsoK.TIER_MASTER, AsoK.TIER_EVERYONE)]
        [TestCase(AsoK.TIER_GRANTED, AsoK.TIER_GRANTED, AsoK.TIER_GRANTED)]
        [TestCase(AsoK.TIER_MASTER, AsoK.TIER_GRANTED, AsoK.TIER_MASTER)]
        [TestCase(AsoK.TIER_MASTER, AsoK.TIER_INSTANCE_OWNER, AsoK.TIER_GRANTED)]
        [TestCase(AsoK.TIER_INSTANCE_OWNER, AsoK.TIER_MASTER, AsoK.TIER_INSTANCE_OWNER)]
        [TestCase(AsoK.TIER_ALLOWLIST, AsoK.TIER_INSTANCE_OWNER, AsoK.TIER_ALLOWLIST)]
        [TestCase(AsoK.TIER_ALLOWLIST, AsoK.TIER_ALLOWLIST, AsoK.TIER_GRANTED)]
        public void AGrantDoesNotPassALockThatIsStricterThanTheGranter(int lockTier, int grantTier, int lowest)
        {
            object[] bag = C2Bag.New();
            bag[AsoK.BAG_CFG_TIERS] = null;
            C2Bag.Cfg(bag)[AsoK.CI_LOCK_TIER] = lockTier;
            C2Bag.Cfg(bag)[AsoK.CI_GRANT_TIER] = grantTier;
            C2Bag.I(bag)[AsoK.I_FLAGS] = AsoK.F_LOCKED;
            foreach (int action in new[] { AsoK.ACT_SEEK, AsoK.ACT_ENQUEUE, AsoK.ACT_QUEUE_CLEAR })
            {
                for (int tier = AsoK.TIER_EVERYONE; tier <= AsoK.TIER_ALLOWLIST; tier++)
                {
                    Assert.AreEqual(tier >= lowest, AsoPerm.Check(bag, action, tier, false) == AsoK.RES_OK, "action " + action + ", tier " + tier);
                }
            }
        }

        [TestCase(AsoK.ACT_SUBTITLE, true)]
        [TestCase(AsoK.ACT_TITLE, true)]
        [TestCase(AsoK.ACT_LOCK, false)]
        [TestCase(AsoK.ACT_QUEUE_CLEAR, false)]
        [TestCase(AsoK.ACT_RELOAD_ALL, false)]
        [TestCase(AsoK.ACT_GRANT, false)]
        public void TheAdderOfTheCurrentEntryMayTitleAndSubtitleIt(int action, bool allowed)
        {
            object[] bag = C2Bag.New();
            foreach (int flags in new[] { 0, AsoK.F_LOCKED })
            {
                C2Bag.I(bag)[AsoK.I_FLAGS] = flags;
                Assert.AreEqual(allowed ? AsoK.RES_OK : AsoK.RES_PERMISSION, AsoPerm.Check(bag, action, AsoK.TIER_EVERYONE, true));
                Assert.AreEqual(AsoK.RES_PERMISSION, AsoPerm.Check(bag, action, AsoK.TIER_EVERYONE, false));
            }
        }

        [Test]
        public void LockedAllowsEnqueueOpensOnlyTheEnqueue()
        {
            object[] bag = C2Bag.New();
            C2Bag.I(bag)[AsoK.I_FLAGS] = AsoK.F_LOCKED;
            bag[AsoK.BAG_CFG_TIERS] = C2Bag.Tiers(AsoK.TIER_MASTER, AsoK.TIER_INSTANCE_OWNER, true);
            Assert.AreEqual(AsoK.RES_OK, AsoPerm.Check(bag, AsoK.ACT_ENQUEUE, AsoK.TIER_EVERYONE, false));
            Assert.AreEqual(AsoK.RES_LOCKED, AsoPerm.Check(bag, AsoK.ACT_PLAY_URL, AsoK.TIER_EVERYONE, false));

            bag[AsoK.BAG_CFG_TIERS] = null;
            Assert.AreEqual(AsoK.RES_LOCKED, AsoPerm.Check(bag, AsoK.ACT_ENQUEUE, AsoK.TIER_EVERYONE, false));
            C2Bag.Cfg(bag)[AsoK.CI_LOCKED_ALLOWS_ENQUEUE] = 1;
            Assert.AreEqual(AsoK.RES_OK, AsoPerm.Check(bag, AsoK.ACT_ENQUEUE, AsoK.TIER_EVERYONE, false));
            Assert.AreEqual(AsoK.RES_LOCKED, AsoPerm.Check(bag, AsoK.ACT_PLAY_URL, AsoK.TIER_EVERYONE, false));
        }

        [Test]
        public void ABakedCellOverridesTheDefault()
        {
            object[] bag = C2Bag.New();
            int[] tiers = (int[])bag[AsoK.BAG_CFG_TIERS];
            tiers[AsoK.ACT_SEEK] = AsoK.TIER_GRANTED;
            tiers[AsoK.ACT_COUNT + AsoK.ACT_SEEK] = AsoK.TIER_ALLOWLIST;
            Assert.AreEqual(AsoK.RES_PERMISSION, AsoPerm.Check(bag, AsoK.ACT_SEEK, AsoK.TIER_EVERYONE, false));
            Assert.AreEqual(AsoK.RES_OK, AsoPerm.Check(bag, AsoK.ACT_SEEK, AsoK.TIER_GRANTED, false));
            C2Bag.I(bag)[AsoK.I_FLAGS] = AsoK.F_LOCKED;
            Assert.AreEqual(AsoK.RES_LOCKED, AsoPerm.Check(bag, AsoK.ACT_SEEK, AsoK.TIER_INSTANCE_OWNER, false));
            Assert.AreEqual(AsoK.RES_OK, AsoPerm.Check(bag, AsoK.ACT_SEEK, AsoK.TIER_ALLOWLIST, false));
        }

        [TestCase(-1)]
        [TestCase(AsoK.ACT_COUNT)]
        [TestCase(1000)]
        public void AnUnknownActionIsRefused(int action)
        {
            Assert.AreEqual(AsoK.RES_PERMISSION, AsoPerm.Check(C2Bag.New(), action, AsoK.TIER_ALLOWLIST, true));
        }

        [Test]
        public void TheLockTierOfTheFallbackComesFromTheConfiguration()
        {
            object[] bag = C2Bag.New();
            bag[AsoK.BAG_CFG_TIERS] = new int[3];
            C2Bag.Cfg(bag)[AsoK.CI_LOCK_TIER] = AsoK.TIER_ALLOWLIST;
            C2Bag.Cfg(bag)[AsoK.CI_GRANT_TIER] = AsoK.TIER_GRANTED;
            C2Bag.Cfg(bag)[AsoK.CI_ROLL_CALL_TIER] = AsoK.TIER_EVERYONE;
            Assert.AreEqual(AsoK.RES_PERMISSION, AsoPerm.Check(bag, AsoK.ACT_LOCK, AsoK.TIER_INSTANCE_OWNER, false));
            Assert.AreEqual(AsoK.RES_OK, AsoPerm.Check(bag, AsoK.ACT_LOCK, AsoK.TIER_ALLOWLIST, false));
            Assert.AreEqual(AsoK.RES_OK, AsoPerm.Check(bag, AsoK.ACT_GRANT, AsoK.TIER_GRANTED, false));
            Assert.AreEqual(AsoK.RES_OK, AsoPerm.Check(bag, AsoK.ACT_ROLL_CALL, AsoK.TIER_EVERYONE, false));
        }
    }
}
