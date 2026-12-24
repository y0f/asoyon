using System.Collections.Generic;
using Asoyon.Core;

namespace Asoyon.Tests.Sim
{
    public sealed class SimAction
    {
        public double At;
        public int Kind;
        public int Actor;
        public int A;
        public double D;
    }

    public static class SimScript
    {
        public const int PLAY = 0;
        public const int ENQUEUE = 1;
        public const int SKIP = 2;
        public const int PREVIOUS = 3;
        public const int PAUSE = 4;
        public const int SEEK = 5;
        public const int SPEED = 6;
        public const int AB = 7;
        public const int REPEAT = 8;
        public const int LOCK = 9;
        public const int JOIN = 10;
        public const int LEAVE = 11;
        public const int SUSPEND = 12;
        public const int WAKE = 13;
        public const int FREEZE = 14;
        public const int FAULT_SERIAL = 15;
        public const int FAULT_BACKEND = 16;
        public const int FAULT_STALL = 17;
        public const int FAULT_LOCAL = 18;
        public const int FAULT_FLOOD = 19;
        public const int FAULT_DENIED = 20;
        public const int KINDS = 21;
        public const int USER_KINDS = 10;
        // Above every request id a client gives out in a run.
        public const int SMUGGLED = 1 << 20;
        public const int MAX_PLAYERS = 8;

        public const string FILE_A = "https://media.example/a.mp4";
        public const string FILE_B = "https://media.example/b.mp4";
        public const string SHORT = "https://media.example/short.mp4";
        public const string FLAKY = "https://media.example/flaky.mp4";
        public const string DEAD = "https://dead.example/gone.mp4";
        public const string LIVE = "rtspt://live.example/stream";
        public const string DVR = "https://live.example/dvr.m3u8";

        public static readonly string[] Urls = { FILE_A, FILE_B, SHORT, FLAKY, DEAD, LIVE, DVR };

        private static readonly int[] LocalEvents =
        {
            AsoK.EV_TIMER, AsoK.EV_SLOT_GRANTED, AsoK.EV_BACKEND_READY, AsoK.EV_BACKEND_END, AsoK.EV_BACKEND_ERROR
        };

        public static void Catalog(SimWorld world)
        {
            world.Media[FILE_A] = SimMedia.File(120.0);
            world.Media[FILE_B] = SimMedia.File(45.0);
            world.Media[SHORT] = SimMedia.File(20.0);
            world.Media[FLAKY] = new SimMedia { Duration = 60.0, Outcomes = new[] { SimMedia.ERR_PLAYER, SimMedia.READY } };
            world.Media[DEAD] = SimMedia.Dead(SimMedia.ERR_INVALID_URL);
            world.Media[LIVE] = SimMedia.Live();
            world.Media[DVR] = SimMedia.Dvr(30.0);
        }

        public static List<SimAction> Generate(int seed, double length, int count, bool faults = true)
        {
            SimRng rng = new SimRng(seed * 7919 + 13);
            List<SimAction> actions = new List<SimAction>();
            for (int i = 0; i < count; i++)
            {
                int roll = rng.Int(100);
                int kind = roll < 70 || !faults ? rng.Int(USER_KINDS) : roll < 85 ? JOIN + rng.Int(FREEZE - JOIN + 1) : FAULT_SERIAL + rng.Int(KINDS - FAULT_SERIAL);
                actions.Add(new SimAction { At = rng.Range(2.0, length), Kind = kind, Actor = rng.Int(1024), A = rng.Int(1024), D = rng.Range(0.0, 150.0) });
            }
            actions.Sort((a, b) => a.At.CompareTo(b.At));
            return actions;
        }

        public static void Schedule(SimWorld world, List<SimAction> actions)
        {
            foreach (SimAction action in actions)
            {
                SimAction a = action;
                world.At(world.Now + a.At, () => Apply(world, a));
            }
        }

        public static void Apply(SimWorld world, SimAction a)
        {
            List<SimClient> awake = world.AwakeClients();
            if (a.Kind == JOIN)
            {
                if (world.Present() < MAX_PLAYERS) world.Join();
                return;
            }
            if (a.Kind == WAKE)
            {
                List<SimClient> asleep = world.Clients.FindAll(c => c.Suspended && !c.Left);
                if (asleep.Count > 0) world.Wake(asleep[a.A % asleep.Count]);
                return;
            }
            if (awake.Count == 0) return;
            SimClient c = awake[a.Actor % awake.Count];
            switch (a.Kind)
            {
                case PLAY: c.PlayUrl(Urls[a.A % Urls.Length]); break;
                case ENQUEUE: c.Enqueue(Urls[a.A % Urls.Length], "entry " + a.A); break;
                case SKIP: c.Advance(1); break;
                case PREVIOUS: c.Advance(-1); break;
                case PAUSE: c.SetPaused((a.A & 1) != 0); break;
                case SEEK: c.Seek(a.D); break;
                case SPEED: c.SetSpeed(0.5 + 0.25 * (a.A % 7)); break;
                case AB:
                    if (a.A % 4 == 0) c.SetAB(0.0, 0.0);
                    else c.SetAB(a.D, a.D + 2.0 + a.A % 30);
                    break;
                case REPEAT: c.SetRepeat(a.A % 3); break;
                case LOCK: c.SetLocked((a.A & 1) != 0); break;
                case LEAVE:
                    if (world.Present() > 1) world.Leave(c);
                    break;
                case SUSPEND: world.Suspend(c); break;
                case FREEZE: world.Freeze(c, 0.3 + a.D % 9.0); break;
                case FAULT_SERIAL: c.FailSerialisations[1 << (a.A % 3)]++; break;
                case FAULT_BACKEND: c.Backend.Fail(a.A % 4); break;
                case FAULT_STALL: c.Backend.Stall(1.0 + a.D % 20.0); break;
                case FAULT_LOCAL: c.DropNext(LocalEvents[a.A % LocalEvents.Length]); break;
                case FAULT_DENIED: Smuggle(world, a); break;
                case FAULT_FLOOD: c.Flood(40, AsoK.EV_NET_SYNC_PLEASE, awake[(a.Actor + 1) % awake.Count].Id); break;
            }
        }

        // A player without the tier asks the authority without its own client's Precheck in between, as a changed client can.
        private static void Smuggle(SimWorld world, SimAction a)
        {
            SimClient from = world.Clients.Find(c => c.Awake && (c.PlayerFlags & AsoK.RF_ALLOWLISTED) == 0);
            if (from == null) return;
            int kind = (a.A & 1) != 0 ? AsoK.REQ_SET_LOCKED : AsoK.REQ_SET_REPEAT;
            int[] args = { (a.A >> 1) & 1, 0, 0, 0 };
            int reqId = SMUGGLED + a.A;
            world.Net.SendEvent(from, SimNetwork.TO_OWNER, "NetReq" + kind, 24, r => r.OnRequest(from.Id, kind, reqId, args, 0.0, 0.0, new object[5]));
        }
    }
}
