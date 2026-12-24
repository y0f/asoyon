using System;
using System.Collections.Generic;
using System.Threading;
using Asoyon.Core;
using Asoyon.Tests.Sim;
using NUnit.Framework;
using UdonSharp;
using UnityEditor;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon.Common.Interfaces;

namespace Asoyon.Tests
{
    // The traces of 300 simulator seeds through the Udon-compiled kernel and the C# kernel, compared after every call.
    public class AsoKernelDifferentialTests
    {
        private const int SEEDS = 300;
        private const double LENGTH = SimProperty.LENGTH;
        private const int ACTIONS = SimProperty.ACTIONS;
        private const string HOST = "Packages/io.github.y0f.asoyon/Tests/Udon/AsoKernelHost.asset";

        private Func<double, double, double> delta;

        [SetUp]
        public void SetUp()
        {
            // The one fork of the core: Udon asks VRChat for the difference of two server times. Here VRChat answers with the model.
            delta = Networking._CalculateServerDeltaTime;
            Networking._CalculateServerDeltaTime = AsoTime.ModelDelta;
        }

        [TearDown]
        public void TearDown()
        {
            Networking._CalculateServerDeltaTime = delta;
        }

        private static AsoUdonKernel NewUdon()
        {
            UdonSharpProgramAsset asset = AssetDatabase.LoadAssetAtPath<UdonSharpProgramAsset>(HOST);
            IUdonProgram program = asset.SerializedProgramAsset.RetrieveProgram();
            Assert.IsNotNull(program, "AsoKernelHost is not compiled");
            return new AsoUdonKernel(program);
        }

        // The seed also picks which of the three founding clients runs twice.
        private static int Replay(AsoUdonKernel udon, SimProfile profile, int seed, out int loads)
        {
            AsoTwinKernel twin = null;
            int watched = seed % 3 + 1;
            SimWorld world = new SimWorld(profile, seed)
            {
                JoinFlags = AsoK.RF_ALLOWLISTED,
                NewKernel = id => id == watched ? twin = new AsoTwinKernel(udon) : (ISimKernel)new CoreKernel()
            };
            SimScript.Catalog(world);
            for (int i = 0; i < world.CfgTiers.Length; i++) world.CfgTiers[i] = AsoK.TIER_ALLOWLIST;
            world.JoinMany(3);
            world.At(world.Now + SimProperty.OPENING, () =>
            {
                SimClient opener = world.Clients.Find(c => c.Awake);
                if (opener != null) opener.PlayUrl(SimScript.Urls[seed % SimScript.Urls.Length]);
            });
            SimScript.Schedule(world, SimScript.Generate(seed, LENGTH, ACTIONS));
            world.Run(LENGTH);
            world.Heal();
            world.Run(10.0);
            loads = 0;
            foreach (SimClient c in world.Clients) loads += c.Trace.Count(AsoK.CMD_BACKEND_LOAD);
            return twin.Steps;
        }

        [Test]
        [Timeout(900000)]
        public void ThreeHundredSeedsLeaveTheSameBagsAndCommandsInUdon()
        {
            int threads = Math.Min(SimSweep.Threads(), 6);
            Stack<AsoUdonKernel> idle = new Stack<AsoUdonKernel>();
            for (int i = 0; i < threads; i++) idle.Push(NewUdon());
            SimProfile[] profiles = SimProfile.All();
            string[] failures = new string[SEEDS];
            int steps = 0, loads = 0;
            SimSweep.Each(SEEDS, threads, i =>
            {
                AsoUdonKernel udon;
                lock (idle) udon = idle.Pop();
                int seed = i + 1;
                try
                {
                    int loaded;
                    Interlocked.Add(ref steps, Replay(udon, profiles[seed % profiles.Length], seed, out loaded));
                    Interlocked.Add(ref loads, loaded);
                }
                catch (Exception e)
                {
                    failures[i] = "seed " + seed + ", profile " + profiles[seed % profiles.Length].Name + ": " + e.Message;
                }
                lock (idle) idle.Push(udon);
            });
            string[] found = Array.FindAll(failures, f => f != null);
            Assert.IsEmpty(found, found.Length + " of " + SEEDS + " seeds differ\n" + string.Join("\n", found, 0, Math.Min(found.Length, 10)));
            Debug.Log("[asoyon] Differential test: " + steps + " steps, " + loads + " loads.");
            Assert.Greater(steps, SEEDS * 100, "the traces are too short to show anything");
            Assert.Greater(loads, SEEDS, "hardly anything was played");
        }

        // The comparison itself: a kernel that differs in one number must not pass.
        [Test]
        public void ADifferenceOfOneNumberIsReported()
        {
            AsoUdonKernel udon = NewUdon();
            object[] bag = new object[AsoK.BAG_COUNT];
            new CoreKernel().Init(bag, 1, 7);
            object[] other = new object[AsoK.BAG_COUNT];
            udon.Set("bag", other);
            udon.Set("number", 1);
            udon.Set("seed", 8);
            udon.Run(AsoKernelHost.OP_INIT);
            Assert.IsNotNull(AsoTwinKernel.Difference(bag, other));
            StringAssert.Contains("[" + AsoK.BAG_I + "]", AsoTwinKernel.Difference(bag, other));

            udon.Set("seed", 7);
            udon.Set("bag", other = new object[AsoK.BAG_COUNT]);
            udon.Run(AsoKernelHost.OP_INIT);
            Assert.IsNull(AsoTwinKernel.Difference(bag, other));
        }
    }
}
