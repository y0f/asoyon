using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace Asoyon.Tests
{
    // Stands in for AsoPlayer in a compiled program: Udon binds members of another behaviour by name, so a caller cannot tell them apart.
    // UdonSharp numbers equal parameter names over the files of AsoPlayer in an order that differs between compiles, so an argument can
    // arrive under any number. The empty methods declare them all; a test reads the value with AsoUdonCall.Received.
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class AsoPlayerSim : UdonSharpBehaviour
    {
        public UdonSharpBehaviour diagnostics;

        public int simMediaId;
        public VRCUrl simMain;
        public VRCUrl simAlt;
        public string simTitle;
        public int simAddedBy;
        public int simEntryId;
        public int simPhase;
        public UdonSharpBehaviour simQueue;
        public bool simAuthority;
        public bool simCanDo;
        public bool simDownloadPending;
        public int simRefusal;
        public object[] simBag;
        public bool simRollCallRefused;
        public Texture simTexture;
        public bool simNeedsUntrusted;
        public UdonSharpBehaviour scheduler;

        public int setTitleCalls;
        public int acceptedTitles;
        public int setQueueTitleCalls;
        public int localTitleEvents;
        public int rollCalls;
        public int rollReplies;

        public int MediaId => simMediaId;
        public VRCUrl UrlMain => simMain;
        public VRCUrl UrlAlt => simAlt;
        public string Title => simTitle;
        public int AddedBy => simAddedBy;
        public int EntryId => simEntryId;
        public int Phase => simPhase;
        public UdonSharpBehaviour Queue => simQueue;
        public bool IsAuthority => simAuthority;
        public int LastRefusal => simRefusal;
        public object[] Bag => simBag;
        public Texture PeekVideoTexture => simTexture;
        public bool NeedsUntrustedUrls => simNeedsUntrusted;
        public float LastStepMs => 0.21f;
        public float LastTickMs => 0.34f;
        public int InboxPeak => 6;
        public int CoreByteCount => 412;
        public int QueueByteCount => 2940;
        public int HistoryByteCount => 1106;
        public UdonSharpBehaviour Subtitles => this;
        public bool DownloadPending => simDownloadPending;

        public bool CanDo(int action)
        {
            return simCanDo;
        }

        public int Enqueue(VRCUrl main, VRCUrl alt, string title, int entryFlags)
        {
            return -1;
        }

        public int EnqueueWithSubtitle(VRCUrl main, VRCUrl alt, string title, int entryFlags, VRCUrl subtitle, string subtitleLang)
        {
            return -1;
        }

        public void NetReqEnqueue(int entryId, string title) { }

        public void NetReqSetTitle(int entryId, string title) { }

        public void NetReqQueueRemove(int entryId) { }

        public void NetReqQueueMove(int entryId) { }

        public void NetReqPlayEntry(int entryId) { }

        // Declares each parameter name as often as the other methods of AsoPlayer do.
        public void Names5(int entryId, int action, VRCUrl main, VRCUrl alt, string title, int entryFlags, int nonce, int packedA, int packedB, int packedC, string text) { }
        public void Names6(int entryId, int action, VRCUrl main, VRCUrl alt, string title, int entryFlags, int nonce) { }
        public void Names7(int entryId, VRCUrl main, VRCUrl alt, int entryFlags) { }
        public void Names8(int entryId, VRCUrl main, VRCUrl alt, int entryFlags) { }
        public void Names9(int entryId, VRCUrl main, VRCUrl alt, int entryFlags) { }
        public void Names10(int entryId, VRCUrl main, VRCUrl alt) { }
        public void Names11(int entryId, VRCUrl main, VRCUrl alt) { }
        public void Names12(int entryId, VRCUrl main, VRCUrl alt) { }

        public int SetTitle(string title)
        {
            setTitleCalls++;
            if (simRefusal != 0) return -1;
            acceptedTitles++;
            return setTitleCalls;
        }

        public int SetQueueTitle(int entryId, string title)
        {
            setQueueTitleCalls++;
            return simRefusal != 0 ? -1 : setQueueTitleCalls;
        }

        public void _OnAsoLocalTitle()
        {
            localTitleEvents++;
        }

        public void NetRollCall(int nonce) { }

        public void NetRollReply(int nonce, int packedA, int packedB, int packedC, string text) { }

        public bool RollCall(int nonce)
        {
            if (simRollCallRefused) return false;
            rollCalls++;
            return true;
        }

        public void RollReply(int nonce, int packedA, int packedB, int packedC, string text)
        {
            rollReplies++;
        }

        public void _OnAsoSubtitleText(string text) { }
    }
}
