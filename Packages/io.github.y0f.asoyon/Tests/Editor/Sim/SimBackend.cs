using System;
using System.Collections.Generic;
using Asoyon.Core;
using VRC.SDKBase;

namespace Asoyon.Tests.Sim
{
    public sealed class SimMedia
    {
        public const int READY = -1;
        public const int TIMEOUT = -2;
        public const int ERR_UNKNOWN = 0;
        public const int ERR_INVALID_URL = 1;
        public const int ERR_ACCESS_DENIED = 2;
        public const int ERR_PLAYER = 3;
        public const int ERR_RATE_LIMITED = 4;

        public double LoadDelay = 1.0;
        public int[] Outcomes = { READY };
        public double Duration = 120.0;
        public double DurationGrowth;
        public double DurationDelay;
        public double PositionAtReady;
        public double SeekError = 0.08;
        public double SeekDelay = 0.15;
        public bool HonoursSpeed = true;
        public bool LoopSupported = true;
        public bool AudioOnly;
        public int Width = 1280;
        public int Height = 720;

        public SimMedia Clone()
        {
            return (SimMedia)MemberwiseClone();
        }

        public static SimMedia File(double duration)
        {
            return new SimMedia { Duration = duration };
        }

        public static SimMedia Live()
        {
            return new SimMedia { Duration = double.PositiveInfinity };
        }

        public static SimMedia Dvr(double window)
        {
            return new SimMedia { Duration = window, DurationGrowth = 1.0, PositionAtReady = window - 2.0 };
        }

        public static SimMedia Dead(int videoError)
        {
            return new SimMedia { Outcomes = new[] { videoError } };
        }
    }

    public sealed class SimBackend
    {
        public const double RATE_WINDOW = 5.0;

        public readonly Dictionary<string, SimMedia> Overrides = new Dictionary<string, SimMedia>();
        public readonly List<SimSeek> Seeks = new List<SimSeek>();
        public readonly List<SimLoad> Loads = new List<SimLoad>();
        public int Kind = AsoK.BACKEND_UNITY;
        public int FixedRateKinds = 1 << AsoK.BACKEND_AVPRO;
        public bool LateCallbacks;
        public int Plays;
        public int Pauses;
        public int Stops;
        public int Ends;
        public int Loops;
        public int HoldPauses;

        private readonly SimClient client;
        private readonly Dictionary<string, int> attempts = new Dictionary<string, int>();
        private SimMedia media;
        private int armed;
        private bool loading;
        private bool ready;
        private bool playing;
        private bool loop;
        private bool asleep;
        private double setSpeed = 1.0;
        private double rate = 1.0;
        private double pos;
        private double at;
        private double readyAt;
        private double stallUntil;
        private double lastLoadAt = double.NegativeInfinity;
        private long loadGen;
        private long plan;

        public SimBackend(SimClient client)
        {
            this.client = client;
        }

        private SimWorld World { get { return client.World; } }

        public string Url { get; private set; }
        public bool IsReady { get { return ready; } }
        public bool IsLoading { get { return loading; } }
        public bool IsPlaying { get { return ready && playing; } }
        public bool Loop { get { return loop; } }
        public double Rate { get { return rate; } }
        public double SetRate { get { return setSpeed; } }
        public int Armed { get { return armed; } }
        public bool SpeedNeedsReload { get { return (FixedRateKinds & (1 << Kind)) != 0; } }
        public double LandingError { get { return media == null ? 0.0 : media.SeekError; } }
        public bool HonoursSpeed { get { return media != null && media.HonoursSpeed; } }
        public double LastSeekAt { get { return Seeks.Count == 0 ? double.NegativeInfinity : Seeks[Seeks.Count - 1].At; } }
        public bool Stalled { get { return ready && playing && World.Now < stallUntil; } }
        public double ReadyAt { get { return ready ? readyAt : double.PositiveInfinity; } }

        public double Time()
        {
            if (!ready) return 0.0;
            Advance();
            double dur = DurationNow();
            return AsoNum.IsFinite(dur) && pos > dur ? dur : pos;
        }

        public double Duration()
        {
            if (!ready || World.Now < readyAt + media.DurationDelay) return 0.0;
            return DurationNow();
        }

        public void Select(int kind)
        {
            if (kind == Kind) return;
            Disarm();
            Kind = kind;
        }

        public void Load(VRCUrl url, int serial)
        {
            string text = url == null ? "" : url.Get() ?? "";
            double now = World.Now;
            SimLoad record = new SimLoad { At = now, Url = text, Serial = serial, Kind = Kind };
            Loads.Add(record);
            long gen = ++loadGen;
            plan++;
            armed = serial;
            loading = true;
            ready = false;
            playing = false;
            Url = text;
            media = World.MediaFor(client, text);
            rate = media.HonoursSpeed ? setSpeed : 1.0;
            if (now - lastLoadAt < RATE_WINDOW)
            {
                record.RateLimited = true;
                World.At(now + 0.05, () => Callback(gen, SimMedia.ERR_RATE_LIMITED));
                return;
            }
            lastLoadAt = now;
            int n;
            attempts.TryGetValue(text, out n);
            attempts[text] = n + 1;
            int outcome = media.Outcomes[Math.Min(n, media.Outcomes.Length - 1)];
            if (outcome != SimMedia.TIMEOUT) World.At(now + media.LoadDelay, () => Callback(gen, outcome));
        }

        public void Play()
        {
            if (!ready) return;
            Advance();
            if (!playing)
            {
                playing = true;
                Plays++;
                int serial = armed;
                World.At(World.Now + 0.02, () => { if (armed == serial) Raise(AsoK.EV_BACKEND_START, serial); });
            }
            Plan();
        }

        public void Pause()
        {
            if (!ready) return;
            Advance();
            if (playing) Pauses++;
            playing = false;
            plan++;
        }

        public void Stop()
        {
            Stops++;
            Disarm();
        }

        public void Seek(double seconds, int causeEv, int causeArg, bool onTarget = false, bool within = false)
        {
            double range = client.D(AsoK.D_AB_END) - client.D(AsoK.D_AB_START), speed = client.D(AsoK.D_SPEED);
            // The pass of the shared clock this seek belongs to; one to the start of the range, plus the lead, within WRAP_MIN before a wrap
            // belongs to the pass that follows.
            double early = client.Cfg(AsoK.CD_WRAP_MIN) * speed, start = client.D(AsoK.D_AB_START);
            double into = range > 0.0 ? AsoSync.RawPosition(client.Bag) + client.D(AsoK.D_USER_OFFSET) - start : 0.0;
            if (range > 0.0 && seconds - client.D(AsoK.D_SEEK_LEAD) * speed - start < 0.5 * range) into += early;
            else early = 0.0;
            Seeks.Add(new SimSeek
            {
                PassIndex = range > 0.0 ? (long)Math.Floor(into / range) : 0,
                Into = range > 0.0 ? (into - Math.Floor(into / range) * range - early) / (speed > 0.0 ? speed : 1.0) : 0.0,
                At = World.Now, Target = seconds, Ev = causeEv, Arg = causeArg, OnTarget = onTarget, Within = within,
                LocalLive = client.I(AsoK.I_LOCAL_LIVE) != 0, MediaId = client.I(AsoK.I_MEDIA_ID), DiscSeq = client.I(AsoK.I_DISC_SEQ),
                Pass = range > 0.0 ? range / (speed > 0.0 ? speed : 1.0) : 0.0, SinceAwake = client.NowLocal - client.LastAwakeLocal
            });
            if (!ready) return;
            Advance();
            double error = media.SeekError * World.Rng.Range(0.5, 1.0) * (World.Rng.Chance(0.5) ? 1.0 : -1.0);
            double dur = DurationNow();
            pos = Math.Max(seconds + error, 0.0);
            if (AsoNum.IsFinite(dur) && pos > dur) pos = dur;
            stallUntil = Math.Max(stallUntil, World.Now + media.SeekDelay);
            Plan();
        }

        public void SetSpeed(double speed)
        {
            setSpeed = speed;
            if (SpeedNeedsReload || media == null || !media.HonoursSpeed) return;
            Advance();
            rate = speed;
            Plan();
        }

        public void SetLoop(bool on)
        {
            loop = on;
        }

        public void Stall(double seconds)
        {
            Advance();
            stallUntil = World.Now + seconds;
            Plan();
        }

        public void Freeze()
        {
            Stall(double.PositiveInfinity);
        }

        public void Fail(int videoError)
        {
            if (armed == 0) return;
            loading = false;
            ready = false;
            playing = false;
            plan++;
            Raise(AsoK.EV_BACKEND_ERROR, armed, videoError);
        }

        public void FalseEnd()
        {
            if (armed != 0) Raise(AsoK.EV_BACKEND_END, armed);
        }

        public void Disconnect()
        {
            if (!ready) return;
            Advance();
            playing = false;
            plan++;
            Ends++;
            Raise(AsoK.EV_BACKEND_END, armed);
        }

        public void Sleep()
        {
            Advance();
            asleep = true;
            plan++;
        }

        public void Wake()
        {
            at = World.Now;
            asleep = false;
            Plan();
        }

        public int SeeksSince(double time)
        {
            int n = 0;
            foreach (SimSeek s in Seeks) if (s.At >= time) n++;
            return n;
        }

        public int LoadsSince(double time)
        {
            int n = 0;
            foreach (SimLoad l in Loads) if (l.At >= time) n++;
            return n;
        }

        private void Disarm()
        {
            loadGen++;
            plan++;
            armed = 0;
            loading = false;
            ready = false;
            playing = false;
        }

        private void Callback(long gen, int outcome)
        {
            if (gen != loadGen)
            {
                // A superseded load may still call back, and the backend passes the serial it is armed with now.
                if (!LateCallbacks) return;
                if (outcome == SimMedia.READY) Raise(AsoK.EV_BACKEND_READY, armed, media.Width, media.Height, Kind);
                else Raise(AsoK.EV_BACKEND_ERROR, armed, outcome);
                return;
            }
            loading = false;
            if (outcome != SimMedia.READY)
            {
                Raise(AsoK.EV_BACKEND_ERROR, armed, outcome);
                return;
            }
            ready = true;
            pos = media.PositionAtReady;
            at = World.Now;
            readyAt = at;
            stallUntil = 0.0;
            Raise(AsoK.EV_BACKEND_READY, armed, media.Width, media.Height, Kind);
            if (!media.AudioOnly) Raise(AsoK.EV_BACKEND_TEXTURE, 1);
        }

        private double DurationNow()
        {
            return media.Duration + media.DurationGrowth * (World.Now - readyAt);
        }

        private void Advance()
        {
            double now = World.Now;
            if (ready && playing && !asleep)
            {
                double from = Math.Max(at, stallUntil);
                if (now > from) pos += (now - from) * rate;
            }
            at = now;
        }

        private void Plan()
        {
            long mine = ++plan;
            if (!ready || !playing || asleep || rate <= 0.0) return;
            double dur = DurationNow();
            double start = Math.Max(World.Now, stallUntil);
            if (!AsoNum.IsFinite(dur) || dur <= 0.0 || !AsoNum.IsFinite(start)) return;
            World.At(start + Math.Max(dur - pos, 0.0) / rate, () =>
            {
                if (mine != plan) return;
                Advance();
                if (pos < DurationNow() - 1e-6) Plan();
                else ReachEnd();
            });
        }

        private void ReachEnd()
        {
            if (loop && media.LoopSupported && Kind != AsoK.BACKEND_AVPRO)
            {
                pos = 0.0;
                Loops++;
                Raise(AsoK.EV_BACKEND_LOOP, armed);
                Plan();
                return;
            }
            pos = DurationNow();
            playing = false;
            Ends++;
            Raise(AsoK.EV_BACKEND_END, armed);
        }

        private void Raise(int ev, int i0, int i1 = 0, int i2 = 0, int i3 = 0)
        {
            client.Local(ev, i0, i1, i2, i3);
        }
    }
}
