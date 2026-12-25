using System;
using System.Collections.Generic;
using Asoyon.Core;
using NUnit.Framework;
using NUnit.Framework.Internal;

namespace Asoyon.Tests.Sim
{
    // Every scenario ends with the checks that must hold whatever it did.
    public abstract class SimScenario
    {
        protected const string A = SimScript.FILE_A;
        protected const string B = SimScript.FILE_B;
        protected const string SHORT = SimScript.SHORT;
        protected const string LIVE = SimScript.LIVE;
        protected const string DVR = SimScript.DVR;
        protected const string DEAD = SimScript.DEAD;
        protected const string LONG = "https://media.example/long.mp4";
        protected const string CLIP = "https://media.example/clip.mp4";

        public int Mutation;

        protected SimWorld W;
        protected SimChecker Check;
        protected SimClient[] P;

        protected void Start(int players = 3, SimProfile profile = null, int seed = 1)
        {
            W = new SimWorld(profile ?? SimProfile.Ordered(), seed) { Mutation = Mutation };
            SimScript.Catalog(W);
            W.Media[LONG] = SimMedia.File(600.0);
            W.Media[CLIP] = SimMedia.File(1.5);
            Check = new SimChecker(W);
            P = new SimClient[players];
            P[0] = W.Join();
            W.Run(1.0);
            for (int i = 1; i < players; i++) P[i] = W.Join();
            W.Run(14.0);
            Assert.IsNotNull(W.Authority(), "no acting authority after the instance booted");
        }

        protected void SetCfg(int index, double value)
        {
            foreach (SimClient c in W.Clients) ((double[])c.Bag[AsoK.BAG_CFG_D])[index] = value;
        }

        // Runs a scenario with a mechanism switched off: true when the scenario or its closing checks fail.
        public static bool Fails<T>(int mutation, Action<T> script) where T : SimScenario, new()
        {
            // NUnit records a failed assertion in the running test even when its exception is caught, so it gets a result of its own.
            // Unity's test framework 1.1 (NUnit 3.5) has no TestExecutionContext.IsolatedContext. CurrentTest is null there, because Unity's
            // runner keeps its own context, and a failed assertion is then reported by the exception alone.
            var context = TestExecutionContext.CurrentContext;
            TestResult result = context.CurrentResult;
            if (context.CurrentTest != null) context.CurrentResult = context.CurrentTest.MakeTestResult();
            try
            {
                T scenario = new T { Mutation = mutation };
                script(scenario);
                scenario.Always();
                return false;
            }
            catch (Exception)
            {
                return true;
            }
            finally
            {
                context.CurrentResult = result;
            }
        }

        [TearDown]
        public void Always()
        {
            if (Check == null) return;
            Check.Finish(false);
            foreach (int invariant in new[] { 6, 10, 15, 17, 22, 23 }) Assert.IsNull(Check.First(invariant));
        }

        protected SimClient Auth
        {
            get
            {
                SimClient auth = W.Authority();
                Assert.IsNotNull(auth, "expected exactly one acting authority, found " + W.ActingAuthorities().Count);
                return auth;
            }
        }

        protected List<SimClient> Viewers { get { return W.Clients.FindAll(c => c.Awake && !c.IsAuthority); } }
        protected SimClient Viewer { get { return Viewers[0]; } }
        protected double Tick { get { return W.CfgD[AsoK.CD_TICK_ACTIVE]; } }

        protected void Run(double seconds)
        {
            W.Run(seconds);
        }

        protected void Until(Func<bool> done, double limit, string what)
        {
            Assert.IsTrue(W.RunUntil(done, limit), what + " within " + limit + " s");
        }

        protected bool All(int local)
        {
            return W.AwakeClients().TrueForAll(c => c.LocalState == local);
        }

        protected bool AllOn(string url)
        {
            return W.AwakeClients().TrueForAll(c => c.LocalState == AsoK.L_PLAYING && c.Backend.Url == url);
        }

        protected int PlayAll(string url, int entryFlags = 0)
        {
            Auth.PlayUrl(url, "", entryFlags);
            Until(() => AllOn(url), 45.0, "everyone plays " + url);
            return Auth.MediaId;
        }

        protected int Ok(SimClient c, int reqId, double limit = 10.0)
        {
            Assert.Greater(reqId, 0, "refused locally with " + c.I(AsoK.I_LAST_REFUSAL));
            Until(() => c.Trace.ResultOf(reqId) >= 0, limit, "a result for request " + reqId);
            Assert.AreEqual(AsoK.RES_OK, c.Trace.ResultOf(reqId), "request " + reqId);
            Assert.AreEqual(1, c.Trace.ResultsOf(reqId).Count, "results for request " + reqId);
            return reqId;
        }

        protected void Result(SimClient c, int reqId, int expected, double limit = 30.0)
        {
            Until(() => c.Trace.ResultOf(reqId) >= 0, limit, "a result for request " + reqId);
            Assert.AreEqual(expected, c.Trace.ResultOf(reqId), "request " + reqId);
            Assert.AreEqual(1, c.Trace.ResultsOf(reqId).Count, "results for request " + reqId);
        }

        protected int Enqueue(SimClient c, string url)
        {
            int reqId = c.Enqueue(url, url);
            int entryId = c.Trace.Requests[c.Trace.Requests.Count - 1].Arg;
            Ok(c, reqId, 15.0);
            return entryId;
        }

        // An enqueue in IDLE, ENDED or FAILED starts the entry at once, so wait until media is wanted.
        protected int Queued(string url, SimClient by = null)
        {
            Until(() => Wanted(Auth.Phase), 2.0, "media loads or plays before " + url + " is enqueued");
            int entryId = Enqueue(by ?? Auth, url);
            Waits(entryId);
            return entryId;
        }

        protected void Waits(int entryId)
        {
            Assert.Contains(entryId, Auth.QueueIds(), "entry " + entryId + " left the queue");
            Assert.AreNotEqual(entryId, Auth.I(AsoK.I_ENTRY_ID), "entry " + entryId + " was started");
        }

        // Advance with nothing next keeps mediaId, so "no advance" is the media, the phase and the waiting entry together.
        protected void NoAdvance(int media, int next, string why = "no advance", bool loading = false)
        {
            Assert.AreEqual(media, Auth.MediaId, why);
            if (loading) Assert.IsTrue(Wanted(Auth.Phase), why + ": phase " + Auth.Phase);
            else Assert.AreEqual(AsoK.PHASE_PLAYING, Auth.Phase, why);
            Waits(next);
        }

        protected static bool Wanted(int phase)
        {
            return phase == AsoK.PHASE_LOADING || phase == AsoK.PHASE_PLAYING;
        }

        protected int Seeks(double since)
        {
            int n = 0;
            foreach (SimClient c in W.Clients) n += c.Backend.SeeksSince(since);
            return n;
        }

        protected int Loads(double since)
        {
            int n = 0;
            foreach (SimClient c in W.Clients) n += c.Backend.LoadsSince(since);
            return n;
        }

        protected int Serials(SimClient c)
        {
            return c.Trace.Serials.Count;
        }

        protected int[] Tallies()
        {
            int[] out5 = new int[5];
            AsoGate.Count(Auth.Bag, out5);
            return out5;
        }

        protected bool Flag(SimClient c, int flag)
        {
            return (c.I(AsoK.I_FLAGS) & flag) != 0;
        }

        protected SimClient Takeover(SimClient next)
        {
            W.Net.ForcedNextOwner = next.Id;
            W.Leave(Auth);
            Until(() => W.Authority() == next, 45.0, "client " + next.Id + " acts as authority");
            return next;
        }

        // The kernel picks the backend, so set it in the configuration of present and later clients.
        protected void UseBackend(int backend)
        {
            Configure(W.CfgI, backend);
            foreach (SimClient c in W.Clients) Configure((int[])c.Bag[AsoK.BAG_CFG_I], backend);
        }

        private static void Configure(int[] cfgI, int backend)
        {
            cfgI[AsoK.CI_DEFAULT_BACKEND] = backend;
            cfgI[AsoK.CI_PREFER_UNITY_FILES] = backend == AsoK.BACKEND_UNITY ? 1 : 0;
        }

        // A client that hears nothing for OWNER_SILENT takes over, so a fault that hides a media change must start shortly before it.
        protected void NearEnd(SimClient auth, double lead = 4.0)
        {
            Until(() => auth.Phase == AsoK.PHASE_PLAYING && auth.D(AsoK.D_DURATION) > 0.0
                && AsoSync.RawPosition(auth.Bag) >= auth.D(AsoK.D_DURATION) - lead, 60.0, "the media nears its end");
        }

        protected SimClient JoinWithout(int mask)
        {
            double loss = W.Profile.JoinStateLoss;
            W.Profile.JoinStateLoss = 0.0;
            SimClient c = W.Join();
            c.StateFault = snap => (snap.Which & mask) != 0 ? -1.0 : 0.0;
            W.Profile.JoinStateLoss = loss;
            return c;
        }

        protected static Func<string, double> Faults(string name, int count, double fault)
        {
            int left = count;
            return n => n == name && left-- > 0 ? fault : 0.0;
        }

        protected void Quiet(params int[] invariants)
        {
            W.Heal();
            W.Run(SimProperty.QUIET);
            Check.Finish(true);
            foreach (int invariant in invariants) Assert.IsNull(Check.First(invariant));
        }

        protected void Holds(params int[] invariants)
        {
            Check.Finish(false);
            foreach (int invariant in invariants) Assert.IsNull(Check.First(invariant));
        }

        protected void Position(SimClient c, double expected, double tolerance)
        {
            Assert.AreEqual(expected, c.Backend.Time(), tolerance, "position of client " + c.Id);
        }
    }
}
