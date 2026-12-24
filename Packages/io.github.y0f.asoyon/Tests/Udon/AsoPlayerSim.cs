using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace Asoyon.Tests
{
    // Stands in for AsoPlayer in a compiled program: Udon binds the members of another behaviour by name, so a behaviour
    // whose player field holds this one calls it without noticing. UdonSharp numbers equal parameter names over the files of
    // AsoPlayer in an order that differs between compiles, so an argument can arrive under any of the numbers. The
    // methods without a body declare them all, and a test reads what came with AsoUdonCall.Received.
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class AsoPlayerSim : UdonSharpBehaviour
    {
        public UdonSharpBehaviour diagnostics;

        public int simMediaId;
        public VRCUrl simMain;
        public VRCUrl simAlt;
        public string simTitle;
        public int simAddedBy;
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
        public int localTitleEvents;
        public int rollCalls;
        public int rollReplies;

        public int MediaId => simMediaId;
        public VRCUrl UrlMain => simMain;
        public VRCUrl UrlAlt => simAlt;
        public string Title => simTitle;
        public int AddedBy => simAddedBy;
        public bool IsAuthority => simAuthority;
        public int LastRefusal => simRefusal;
        public object[] Bag => simBag;
        public Texture VideoTexture => simTexture;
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

        public void NetReqEnqueue(string title) { }

        public void NetReqSetTitle(string title) { }

        // One more of each name for every further method of AsoPlayer that has it.
        public void Names5(int action, VRCUrl main, VRCUrl alt, string title, int entryFlags, int nonce, int packedA, int packedB, int packedC, string text) { }
        public void Names6(int action, VRCUrl main, VRCUrl alt, string title, int entryFlags, int nonce) { }
        public void Names7(VRCUrl main, VRCUrl alt, int entryFlags) { }
        public void Names8(VRCUrl main, VRCUrl alt, int entryFlags) { }
        public void Names9(VRCUrl main, VRCUrl alt, int entryFlags) { }
        public void Names10(VRCUrl main, VRCUrl alt) { }
        public void Names11(VRCUrl main, VRCUrl alt) { }
        public void Names12(VRCUrl main, VRCUrl alt) { }

        public int SetTitle(string title)
        {
            setTitleCalls++;
            if (simRefusal != 0) return -1;
            acceptedTitles++;
            return setTitleCalls;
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
