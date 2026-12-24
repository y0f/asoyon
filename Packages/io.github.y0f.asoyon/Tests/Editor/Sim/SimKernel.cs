using System;
using System.Collections.Generic;
using Asoyon.Core;

namespace Asoyon.Tests.Sim
{
    public interface ISimKernel
    {
        void Init(object[] bag, int localPlayerId, int seed);
        bool Post(object[] bag, int ev, int[] argI, double[] argD, object[] argO);
        bool PostFront(object[] bag, int ev, int[] argI, double[] argD, object[] argO);
        int PostRequest(object[] bag, int kind, int[] argI, double[] argD, object[] argO);
        int Pending(object[] bag);
        float TickInterval(object[] bag);
        void Peek(object[] bag, int[] cause);
        int Step(object[] bag, double nowServer, double nowLocal, int ownerId, double samplePos, double sampleDur, int sampleFlags,
            int[] cmdI, double[] cmdD, object[] cmdO);
    }

    public sealed class CoreKernel : ISimKernel
    {
        public void Init(object[] bag, int localPlayerId, int seed) { AsoKernel.Init(bag, localPlayerId, seed); }
        public bool Post(object[] bag, int ev, int[] argI, double[] argD, object[] argO) { return AsoKernel.Post(bag, ev, argI, argD, argO); }
        public bool PostFront(object[] bag, int ev, int[] argI, double[] argD, object[] argO) { return AsoKernel.PostFront(bag, ev, argI, argD, argO); }
        public int PostRequest(object[] bag, int kind, int[] argI, double[] argD, object[] argO) { return AsoKernel.PostRequest(bag, kind, argI, argD, argO); }
        public int Pending(object[] bag) { return AsoKernel.Pending(bag); }
        public float TickInterval(object[] bag) { return AsoKernel.TickInterval(bag); }

        public void Peek(object[] bag, int[] cause)
        {
            cause[0] = AsoInbox.PeekEvent(bag);
            for (int i = 1; i < cause.Length; i++) cause[i] = AsoInbox.PeekArg(bag, i - 1);
        }

        public int Step(object[] bag, double nowServer, double nowLocal, int ownerId, double samplePos, double sampleDur, int sampleFlags,
            int[] cmdI, double[] cmdD, object[] cmdO)
        {
            return AsoKernel.Step(bag, nowServer, nowLocal, ownerId, samplePos, sampleDur, sampleFlags, cmdI, cmdD, cmdO);
        }
    }

    public sealed class ProbeEvent
    {
        public int Ev;
        public int[] I;
        public double[] D;
        public object[] O;
        public double NowServer;
        public double NowLocal;
        public int OwnerId;
        public double SamplePos;
        public double SampleDur;
        public int SampleFlags;
    }

    // A recording stand-in for the kernel, so the pump, the network and the backend can be tested on their own.
    public sealed class ProbeKernel : ISimKernel
    {
        public readonly List<ProbeEvent> Inbox = new List<ProbeEvent>();
        public readonly List<ProbeEvent> Taken = new List<ProbeEvent>();
        public Action<ProbeKernel, ProbeEvent> React;
        public float Interval = 2f;
        public bool StartsTick = true;
        public int LocalId;
        public int Seed;
        public int Refused;
        public int NextEntryId;
        public int MaxPending;

        private int nextReqId = 1;
        private int[] cmdI;
        private double[] cmdD;
        private object[] cmdO;
        private int cmdCount;

        public void Init(object[] bag, int localPlayerId, int seed)
        {
            LocalId = localPlayerId;
            Seed = seed;
        }

        public bool Post(object[] bag, int ev, int[] argI, double[] argD, object[] argO)
        {
            return Add(ev, argI, argD, argO, false);
        }

        public bool PostFront(object[] bag, int ev, int[] argI, double[] argD, object[] argO)
        {
            return Add(ev, argI, argD, argO, true);
        }

        public int PostRequest(object[] bag, int kind, int[] argI, double[] argD, object[] argO)
        {
            // PostRequest completes the caller's arguments in place: an enqueue gets its entry id.
            if (kind == AsoK.REQ_ENQUEUE && argI[0] == 0) argI[0] = NextEntryId;
            int[] record = new int[AsoK.ARG_I];
            record[0] = kind;
            record[1] = nextReqId;
            Array.Copy(argI, 0, record, 2, 4);
            if (!Add(AsoK.EV_LOCAL_REQUEST, record, argD, argO, false)) return -1;
            return nextReqId++;
        }

        public int Pending(object[] bag)
        {
            return Inbox.Count;
        }

        public float TickInterval(object[] bag)
        {
            return Interval;
        }

        public void Peek(object[] bag, int[] cause)
        {
            cause[0] = Inbox[0].Ev;
            Array.Copy(Inbox[0].I, 0, cause, 1, cause.Length - 1);
        }

        public int Step(object[] bag, double nowServer, double nowLocal, int ownerId, double samplePos, double sampleDur, int sampleFlags,
            int[] cmdI, double[] cmdD, object[] cmdO)
        {
            ProbeEvent e = Inbox[0];
            Inbox.RemoveAt(0);
            e.NowServer = nowServer;
            e.NowLocal = nowLocal;
            e.OwnerId = ownerId;
            e.SamplePos = samplePos;
            e.SampleDur = sampleDur;
            e.SampleFlags = sampleFlags;
            Taken.Add(e);
            this.cmdI = cmdI;
            this.cmdD = cmdD;
            this.cmdO = cmdO;
            cmdCount = 0;
            if (e.Ev == AsoK.EV_INIT && StartsTick) Emit(AsoK.CMD_TIMER, AsoK.T_TICK, 0, 0, Interval);
            if (React != null) React(this, e);
            return cmdCount;
        }

        public void Emit(int code, int i0 = 0, int i1 = 0, int i2 = 0, double d = 0.0, object o = null)
        {
            cmdI[cmdCount * 4] = code;
            cmdI[cmdCount * 4 + 1] = i0;
            cmdI[cmdCount * 4 + 2] = i1;
            cmdI[cmdCount * 4 + 3] = i2;
            cmdD[cmdCount] = d;
            cmdO[cmdCount] = o;
            cmdCount++;
        }

        public int Count(int ev)
        {
            int n = 0;
            foreach (ProbeEvent e in Taken) if (e.Ev == ev) n++;
            return n;
        }

        public List<ProbeEvent> Of(int ev)
        {
            return Taken.FindAll(e => e.Ev == ev);
        }

        private bool Add(int ev, int[] argI, double[] argD, object[] argO, bool front)
        {
            bool isTick = ev == AsoK.EV_TIMER && argI[0] == AsoK.T_TICK;
            if (isTick && Inbox.Exists(e => e.Ev == AsoK.EV_TIMER && e.I[0] == AsoK.T_TICK)) return true;
            if (Inbox.Count >= AsoK.INBOX_CAP)
            {
                Refused++;
                return false;
            }
            ProbeEvent record = new ProbeEvent { Ev = ev, I = (int[])argI.Clone(), D = (double[])argD.Clone(), O = (object[])argO.Clone() };
            if (front) Inbox.Insert(0, record);
            else Inbox.Add(record);
            if (Inbox.Count > MaxPending) MaxPending = Inbox.Count;
            return true;
        }
    }
}
