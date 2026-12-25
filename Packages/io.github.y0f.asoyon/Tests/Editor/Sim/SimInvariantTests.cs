using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Asoyon.Tests.Sim
{
    // Each invariant holds over the seed budget in every profile, and fails when a mechanism behind it is off.
    public abstract class SimInvariantFixture
    {
        protected abstract int Invariant { get; }

        protected virtual string Failure(string profile)
        {
            return SimProperty.Failure(profile, Invariant);
        }

        // I12 stands for any other invariant, in the profile that wraps, so it overrides these.
        protected virtual int Sought { get { return Invariant; } }
        protected virtual string MutationProfile { get { return null; } }

        // The nightly workflow selects these by category and profile, and a filter that matches nothing passes.
        [TestCaseSource(typeof(SimProfile), nameof(SimProfile.Names))]
        [Category("NeedsKernel")]
        public void Holds(string profile)
        {
            Assert.IsNull(Failure(profile));
        }

        [Test]
        [Category("NeedsMutationKernel")]
        public void FailsWithoutEachMechanism()
        {
            foreach (int mechanism in SimMutation.For(Invariant))
            {
                string off = "I" + Invariant + " still holds with mechanism " + mechanism + " switched off";
                Func<int, bool> scenario = SimMutationScenarios.For(mechanism, Invariant);
                if (scenario != null)
                {
                    Assert.IsFalse(scenario(0), "the scenario for mechanism " + mechanism + " fails with nothing switched off");
                    Assert.IsTrue(scenario(mechanism), off);
                    continue;
                }
                int seed = SimProperty.FirstFailingSeed(Sought, mechanism, SimProperty.Seeds(), MutationProfile);
                Assert.AreNotEqual(0, seed, off);
                // A seed that also fails with nothing switched off proves nothing about the mechanism.
                List<SimViolation> plain = SimProperty.Run(SimProperty.ProfileFor(seed, MutationProfile), seed);
                Assert.IsFalse(SimProperty.Violates(plain, Sought), "seed " + seed + " breaks I" + Invariant + " with nothing switched off");
            }
        }
    }

    public class I01_Convergence : SimInvariantFixture { protected override int Invariant { get { return 1; } } }
    public class I02_NoLostEnqueue : SimInvariantFixture { protected override int Invariant { get { return 2; } } }
    public class I03_IdempotentSkip : SimInvariantFixture { protected override int Invariant { get { return 3; } } }
    public class I04_NoSplit : SimInvariantFixture { protected override int Invariant { get { return 4; } } }
    public class I05_PlaylistLiveness : SimInvariantFixture { protected override int Invariant { get { return 5; } } }
    public class I06_Budget : SimInvariantFixture { protected override int Invariant { get { return 6; } } }
    public class I07_Position : SimInvariantFixture { protected override int Invariant { get { return 7; } } }
    public class I08_EndAndSkipRules : SimInvariantFixture { protected override int Invariant { get { return 8; } } }
    public class I09_Permission : SimInvariantFixture { protected override int Invariant { get { return 9; } } }
    public class I10_WakeAndState : SimInvariantFixture { protected override int Invariant { get { return 10; } } }
    public class I11_Payload : SimInvariantFixture { protected override int Invariant { get { return 11; } } }

    // I12 is every other invariant across the wrap, so it is checked in the profile whose clock starts just before it.
    public class I12_Wrap : SimInvariantFixture
    {
        protected override int Invariant { get { return 12; } }

        protected override string Failure(string profile)
        {
            // The sweep is the same under every name, so it runs once, in the job of its own profile.
            if (profile != "wrap") Assert.Ignore("I12 is checked in the wrap profile");
            return SimProperty.Failure("wrap", 0);
        }

        protected override int Sought { get { return 0; } }
        protected override string MutationProfile { get { return "wrap"; } }
    }

    public class I13_Requests : SimInvariantFixture { protected override int Invariant { get { return 13; } } }
    public class I14_Authority : SimInvariantFixture { protected override int Invariant { get { return 14; } } }
    public class I15_Loads : SimInvariantFixture { protected override int Invariant { get { return 15; } } }
    public class I16_SeeksAreBounded : SimInvariantFixture { protected override int Invariant { get { return 16; } } }
    public class I17_Live : SimInvariantFixture { protected override int Invariant { get { return 17; } } }
    public class I18_Loops : SimInvariantFixture { protected override int Invariant { get { return 18; } } }
    public class I19_Duration : SimInvariantFixture { protected override int Invariant { get { return 19; } } }
    public class I20_NoStateWaitsOnOneEvent : SimInvariantFixture { protected override int Invariant { get { return 20; } } }
    public class I21_PrivatePlaybackIsPrivate : SimInvariantFixture { protected override int Invariant { get { return 21; } } }
    public class I22_CompleteState : SimInvariantFixture { protected override int Invariant { get { return 22; } } }
    public class I23_NoHalt : SimInvariantFixture { protected override int Invariant { get { return 23; } } }
    public class I24_ReportsAreLevels : SimInvariantFixture { protected override int Invariant { get { return 24; } } }
    public class I25_UnconfirmedAuthority : SimInvariantFixture { protected override int Invariant { get { return 25; } } }
}
