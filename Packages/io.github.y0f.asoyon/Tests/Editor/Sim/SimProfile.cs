using System.Collections.Generic;

namespace Asoyon.Tests.Sim
{
    public sealed class SimProfile
    {
        public const int HUNG_SUCCEEDS = 0;
        public const int HUNG_REVERTED = 1;
        public const int HUNG_NEVER = 2;

        public string Name = "ordered";

        public double EventDelayMin = 0.02;
        public double EventDelayMax = 0.25;
        public bool Reorder;
        public int ReorderThreshold = 5;
        public double ReorderExtra = 0.5;
        public int LargeEventBytes = 1024;
        public double LargeEventExtra = 0.3;
        public double EventLoss;
        public bool OwnerRoutedAtSend;
        public double SendQueueDelay = 1.0;

        public double SyncDelayMin = 0.05;
        public double SyncDelayMax = 0.4;
        public double SyncLoss;
        public double SkipIntermediate = 0.5;
        public bool StaleOwnerSerialisation = true;
        public double JoinStateDelayMax = 1.0;
        public double JoinStateLoss;
        // UNVERIFIED: whether a joiner is handed the zeroed fields of an object that nobody has serialised yet.
        public bool JoinStateUnwritten;
        // UNVERIFIED: whether a player who is alone gets an OnPostSerialization.
        public bool SerializesAlone = true;

        public double OwnerDelayMin = 0.05;
        public double OwnerDelayMax = 0.3;
        public double NoOwnerMin;
        public double NoOwnerMax = 0.5;
        public int HungTake = HUNG_SUCCEEDS;
        public double HungRevertDelay = 2.0;
        public double JoinerSelfOwner;

        public double LocalLoss;
        public bool SuspendDeliversOnWake;
        public bool SuspendClockStops;
        public bool RaisesLocalResume;
        public double StaleOwnerViewMax = 3.0;

        public double ClockOffsetMax = 0.05;
        public double ClockJitter = 0.005;
        public double DriftMax = 0.0001;
        public double ServerStart = 1000.0;
        // The chance that code runs well behind the start of its frame, and the most it is behind in seconds.
        public double HitchChance = 0.05;
        public double HitchMax = 0.2;
        public double SettleMin = 0.2;
        public double SettleMax = 1.5;

        public static SimProfile Ordered()
        {
            return new SimProfile();
        }

        public static SimProfile Reordered()
        {
            return new SimProfile { Name = "reordered", Reorder = true };
        }

        public static SimProfile LossyEvents()
        {
            return new SimProfile { Name = "lossy-events", JoinStateUnwritten = true, EventLoss = 0.05, SyncLoss = 0.03, JoinStateLoss = 0.1 };
        }

        public static SimProfile LossyLocal()
        {
            return new SimProfile { Name = "lossy-local", LocalLoss = 0.02 };
        }

        public static SimProfile OwnerAtSend()
        {
            return new SimProfile { Name = "owner-at-send", OwnerRoutedAtSend = true };
        }

        public static SimProfile HungReverted()
        {
            return new SimProfile { Name = "hung-reverted", HungTake = HUNG_REVERTED };
        }

        public static SimProfile HungNever()
        {
            return new SimProfile { Name = "hung-never", HungTake = HUNG_NEVER };
        }

        public static SimProfile WakeLate()
        {
            return new SimProfile { Name = "wake-late", JoinStateUnwritten = true, SuspendDeliversOnWake = true, SuspendClockStops = true, JoinerSelfOwner = 0.5 };
        }

        public static SimProfile Wrap()
        {
            return new SimProfile { Name = "wrap", ServerStart = SimClock.StartBeforeWrap(45.0) };
        }

        public static SimProfile[] All()
        {
            return new[]
            {
                Ordered(), Reordered(), LossyEvents(), LossyLocal(), OwnerAtSend(), HungReverted(), HungNever(), WakeLate(), Wrap()
            };
        }

        public static IEnumerable<string> Names()
        {
            foreach (SimProfile profile in All()) yield return profile.Name;
        }

        public static SimProfile ByName(string name)
        {
            foreach (SimProfile profile in All())
            {
                if (profile.Name == name) return profile;
            }
            return null;
        }
    }
}
