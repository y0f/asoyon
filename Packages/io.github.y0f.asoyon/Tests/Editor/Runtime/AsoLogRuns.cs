using System;
using System.Collections.Generic;
using Asoyon.Core;
using Asoyon.Tests.Sim;
using UnityEngine;

namespace Asoyon.Tests
{
    public interface IAsoLogSink
    {
        void Step(object[] bag, int[] cmdI, double[] cmdD, int count);
        void Request(object[] bag, int kind, int reqId);
    }

    // Runs the checklist scenarios on simulated clients whose kernel output goes to an AsoDiagnostics,
    // the way the shell hands it over, and collects the lines each client writes to the Unity log.
    public sealed class AsoLogRuns : SimScenario, ILogHandler
    {
        public static readonly string[] Names =
        {
            "02-authority-quits", "04-skip-race", "05-locked", "06-two-players", "07-dead-url", "09-seek-storm", "10-ab-loop", "session",
        };

        private readonly SortedDictionary<int, List<string>> _lines = new SortedDictionary<int, List<string>>();
        private int _writer;

        // One list of lines per client, in the order the clients joined.
        public static List<List<string>> Record(string name, Func<int, IAsoLogSink> open)
        {
            AsoLogRuns run = new AsoLogRuns();
            Action<SimWorld> before = SimWorld.Created;
            ILogHandler log = Debug.unityLogger.logHandler;
            SimWorld.Created = world =>
            {
                // Once locked, only the master may do anything.
                C2Bag.Tiers(AsoK.TIER_MASTER, AsoK.TIER_INSTANCE_OWNER, false).CopyTo(world.CfgTiers, 0);
                world.NewKernel = id => new Kernel(run, world, id, open(id));
            };
            Debug.unityLogger.logHandler = run;
            try
            {
                run.Play(name);
                run.Always();
            }
            finally
            {
                Debug.unityLogger.logHandler = log;
                SimWorld.Created = before;
            }
            return new List<List<string>>(run._lines.Values);
        }

        // "I SYNC.SEEK err lead cause": what a parser relies on, without the values of this run.
        public static string Shape(string line)
        {
            string[] parts = line.Split(' ');
            string shape = parts[1] + " " + parts[2];
            for (int i = 5; i < parts.Length; i++) shape += " " + parts[i].Substring(0, parts[i].IndexOf('='));
            return shape;
        }

        private void Play(string name)
        {
            switch (name)
            {
                case "02-authority-quits":
                    Start(3);
                    PlayAll(A);
                    SimClient quits = Auth;
                    Fresh();
                    _lines.Remove(quits.Id);
                    W.Leave(quits);
                    Run(20.0);
                    break;
                case "04-skip-race":
                    Start(3);
                    PlayAll(A);
                    Queued(B);
                    Queued(LONG);
                    Fresh();
                    foreach (SimClient c in W.Clients) c.Advance(1);
                    Until(() => AllOn(B), 30.0, "one track on");
                    Run(3.0);
                    break;
                case "05-locked":
                    Start(3);
                    PlayAll(A);
                    Ok(Auth, Auth.SetLocked(true));
                    Run(1.0);
                    Fresh();
                    SimClient guest = Viewer;
                    foreach (SimClient c in W.Clients) if (c != guest) _lines.Remove(c.Id);
                    guest.Advance(1);
                    guest.SetPaused(true);
                    Run(20.0);
                    break;
                case "06-two-players":
                    Start(3);
                    Fresh();
                    PlayAll(A);
                    PlayAll(B);
                    break;
                case "07-dead-url":
                    Start(3);
                    Fresh();
                    Auth.PlayUrl(DEAD);
                    Run(1.0);
                    Queued(B);
                    Until(() => AllOn(B), 280.0, "the entry after the dead one");
                    Run(3.0);
                    break;
                case "09-seek-storm":
                    Start(3);
                    PlayAll(LONG);
                    Fresh();
                    for (int i = 0; i < 20; i++)
                    {
                        W.Clients[i % 3].Seek(100.0 + i * 17.0);
                        Run(0.5);
                    }
                    Run(12.0);
                    break;
                case "10-ab-loop":
                    Start(3);
                    PlayAll(LONG);
                    Fresh();
                    Auth.SetAB(20.0, 23.0);
                    Run(300.0);
                    break;
                default:
                    // The codes the other runs do not reach.
                    Start(4);
                    PlayAll(SHORT);
                    Until(() => Auth.Phase == AsoK.PHASE_ENDED, 60.0, "the end");
                    PlayAll(LONG);
                    SimClient owner = Auth;
                    W.Suspend(owner);
                    Until(() => W.Authority() != null && W.Authority() != owner, 40.0, "a takeover");
                    W.Wake(owner);
                    Run(20.0);
                    Auth.PlayUrl("not a link");
                    Viewer.Stop();
                    Run(5.0);
                    break;
            }
        }

        private void Fresh()
        {
            foreach (List<string> lines in _lines.Values) lines.Clear();
        }

        public void LogFormat(LogType logType, UnityEngine.Object context, string format, params object[] args)
        {
            string line = string.Format(format, args);
            if (line.StartsWith(AsoDiagnostics.PREFIX, StringComparison.Ordinal) && _lines.TryGetValue(_writer, out List<string> lines)) lines.Add(line);
        }

        public void LogException(Exception exception, UnityEngine.Object context)
        {
            throw new InvalidOperationException("AsoDiagnostics failed", exception);
        }

        private sealed class Kernel : ISimKernel
        {
            private readonly CoreKernel _core = new CoreKernel();
            private readonly AsoLogRuns _run;
            private readonly SimWorld _world;
            private readonly IAsoLogSink _sink;
            private readonly int _id;

            public Kernel(AsoLogRuns run, SimWorld world, int id, IAsoLogSink sink)
            {
                _run = run;
                _world = world;
                _id = id;
                _sink = sink;
                run._lines[id] = new List<string>();
            }

            public void Init(object[] bag, int localPlayerId, int seed) { _core.Init(bag, localPlayerId, seed); }
            public bool Post(object[] bag, int ev, int[] argI, double[] argD, object[] argO) { return _core.Post(bag, ev, argI, argD, argO); }
            public bool PostFront(object[] bag, int ev, int[] argI, double[] argD, object[] argO) { return _core.PostFront(bag, ev, argI, argD, argO); }
            public int Pending(object[] bag) { return _core.Pending(bag); }
            public float TickInterval(object[] bag) { return _core.TickInterval(bag); }
            public void Peek(object[] bag, int[] cause) { _core.Peek(bag, cause); }

            public int PostRequest(object[] bag, int kind, int[] argI, double[] argD, object[] argO)
            {
                int reqId = _core.PostRequest(bag, kind, argI, argD, argO);
                // Outside a step AsoDiagnostics adds the real time since the last one, and the world runs faster than that.
                double[] bd = (double[])bag[AsoK.BAG_D];
                double server = bd[AsoK.D_NOW_SERVER];
                double local = bd[AsoK.D_NOW_LOCAL];
                bd[AsoK.D_NOW_SERVER] = server + _world.Clients.Find(c => c.Id == _id).NowLocal - local;
                bd[AsoK.D_NOW_LOCAL] = double.MaxValue;
                _run._writer = _id;
                _sink.Request(bag, kind, reqId);
                bd[AsoK.D_NOW_SERVER] = server;
                bd[AsoK.D_NOW_LOCAL] = local;
                return reqId;
            }

            public int Step(object[] bag, double nowServer, double nowLocal, int ownerId, double samplePos, double sampleDur, int sampleFlags,
                int[] cmdI, double[] cmdD, object[] cmdO)
            {
                int count = _core.Step(bag, nowServer, nowLocal, ownerId, samplePos, sampleDur, sampleFlags, cmdI, cmdD, cmdO);
                _run._writer = _id;
                _sink.Step(bag, cmdI, cmdD, count);
                return count;
            }
        }
    }
}
