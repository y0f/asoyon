using System.Collections.Generic;
using Asoyon.Core;

namespace Asoyon.Tests.Sim
{
    public sealed class SimSeek
    {
        public double At;
        public double Target;
        public int Ev;
        public int Arg;
        public bool LocalLive;
        public int MediaId;
        public int DiscSeq;
        public bool OnTarget;
        // Inside its whole tolerance when the step that sought began, by the decoder and the clock of the simulator.
        public bool Within;
        public double Pass;
        public double SinceAwake;
        public long PassIndex;
        // Seconds since the pass it belongs to began.
        public double Into;

        public bool Corrective { get { return Ev == AsoK.EV_TIMER && Arg == AsoK.T_TICK; } }
        public bool Wrap { get { return Ev == AsoK.EV_TIMER && Arg == AsoK.T_WRAP; } }
    }

    public sealed class SimLoad
    {
        public double At;
        public string Url;
        public int Serial;
        public int Kind;
        public bool RateLimited;
    }

    public sealed class SimSerial
    {
        public double At;
        public int Which;
        public SimSnapshot Snapshot;
        public int Role;
        public bool Confirmed;
        public bool HasState;
        public bool EverHeld;
        public bool SeesSelfAsOwner;
        public bool Sent;
        public int Active;
        public double DoubtFor;
    }

    public sealed class SimRequest
    {
        public double At;
        public int By;
        public int ReqId;
        public int Kind;
        public int MediaId;
        public int Arg;
    }

    public sealed class SimResult
    {
        public double At;
        public int ReqId;
        public int Result;
        public int Tries;
        public bool SplitView;
    }

    public sealed class SimReport
    {
        public double At;
        public int MediaId;
        public int DiscSeq;
        public int State;
        public int Value;
        public int AppliedMediaId;
        public int Phase;
        public bool Looping;
        public bool Follows;
        public bool LocalPaused;
        public int AuthSeq;
        public int ArrivedAt;
        public int ArrivedSeq;
    }

    public sealed class SimRaise
    {
        public double At;
        public int Kind;
        public int Arg;
        public double Value;
    }

    public sealed class SimLocalState
    {
        public double At;
        public int State;
        public int FailClass;
    }

    public sealed class SimTrace
    {
        public readonly int[] Commands = new int[AsoK.CMD_LOG + 1];
        public readonly List<SimSerial> Serials = new List<SimSerial>();
        public readonly List<SimRequest> Requests = new List<SimRequest>();
        public readonly List<SimResult> Results = new List<SimResult>();
        public readonly List<SimReport> Reports = new List<SimReport>();
        public readonly List<SimRaise> Raises = new List<SimRaise>();
        public readonly List<SimLocalState> LocalStates = new List<SimLocalState>();
        public readonly List<int[]> Logs = new List<int[]>();
        public readonly List<int[]> SlotResults = new List<int[]>();
        public readonly List<int[]> Acks = new List<int[]>();
        public readonly int[] Received = new int[AsoK.SYNC_HISTORY + 1];
        public int Steps;
        public int Ticks;
        public int FullBeats;
        public int HollowBeats;
        public int RequestsSent;
        public int RequestsDeferred;
        public int RequestsReceived;
        public int DroppedLocal;
        public int DroppedTicks;
        public double LastTick;
        // The last tick lost more than LOCAL_GAP after one that ran: the client steps back as after a freeze, a fault like any other.
        public double LastTickGap = double.NegativeInfinity;
        // Tick events that were turned away as too early with no other tick event under way.
        public int TickChainEnds;
        public int DroppedAsleep;
        public int PostsRefused;
        public int PumpContinuations;
        public int OutState;
        public bool Animating;
        public double LastTickLocal = AsoK.NO_TIME;

        public int Count(int command)
        {
            return Commands[command];
        }

        public int Raised(int kind)
        {
            int n = 0;
            foreach (SimRaise r in Raises) if (r.Kind == kind) n++;
            return n;
        }

        public int SerialCount(int which)
        {
            int n = 0;
            foreach (SimSerial s in Serials) if (s.Which == which) n++;
            return n;
        }

        public List<SimResult> ResultsOf(int reqId)
        {
            return Results.FindAll(r => r.ReqId == reqId);
        }

        public int ResultOf(int reqId)
        {
            SimResult found = Results.Find(r => r.ReqId == reqId);
            return found == null ? -1 : found.Result;
        }
    }
}
