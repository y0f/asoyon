using UdonSharp;
using UnityEngine;
using Asoyon.Core;

namespace Asoyon.Tests
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class AsoSchedClientSim : UdonSharpBehaviour
    {
        public const int KEEP = 0;
        public const int DECLINE = 1;
        public const int DECLINE_AND_ASK_AGAIN = 2;
        public const int JOURNAL = 64;

        public int asoGrantBackendKey;

        public AsoLoadScheduler scheduler;
        public AsoSchedClientSim journal;
        public int onGrant;
        public int askKey;
        public int askPriority;
        public float askSortKey;

        public int grantCount;
        public double lastGrantAt;
        public string[] entries;
        public int entryCount;

        public void _Ask()
        {
            scheduler._Request(this, askKey, askPriority, askSortKey, 0, false, 0f);
        }

        public void _AsoLoadSlotGranted()
        {
            grantCount++;
            lastGrantAt = Time.realtimeSinceStartupAsDouble;
            if (journal != null) journal.Note(name + ":" + asoGrantBackendKey);
            if (onGrant == KEEP) return;
            scheduler._ReportResult(this, asoGrantBackendKey, AsoK.SLOT_DECLINED);
            if (onGrant == DECLINE_AND_ASK_AGAIN) scheduler._Request(this, asoGrantBackendKey, AsoK.PRIO_USER, 0f, 0, false, 0f);
        }

        public void Note(string entry)
        {
            // A scene serializes the public array as empty, not null.
            if (entries == null || entries.Length != JOURNAL) entries = new string[JOURNAL];
            if (entryCount < JOURNAL) entries[entryCount] = entry;
            entryCount++;
        }
    }
}
