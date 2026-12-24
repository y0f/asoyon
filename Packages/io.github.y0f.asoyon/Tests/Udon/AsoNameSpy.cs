using UdonSharp;
using VRC.SDKBase;

namespace Asoyon.Tests
{
    // A receiver that knows no type of asoyon, only the names of variables and events: what a graph is to the bridge and the shims.
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class AsoNameSpy : UdonSharpBehaviour
    {
        private const int CAPACITY = 1024;

        public string[] entries = new string[CAPACITY];
        public int count;
        // When set, the event of that name sends the event answerWith to answerTo from inside the callback.
        public string answerOn = "";
        public UdonSharpBehaviour answerTo;
        public string answerWith = "";

        public VRCUrl asoOutUrl;
        public string asoOutTitle;
        public int asoOutPhase = -1;
        public bool asoOutPaused;
        public bool asoOutLive;
        public float asoOutPosition;
        public float asoOutDuration;
        public float asoOutSpeed;
        public bool asoOutLocked;
        public VRCPlayerApi asoOutAuthority;
        public int asoOutError = -1;
        public float asoOutVolume = -1f;
        public bool asoOutMuted;

        private void Note(string text)
        {
            if (count < CAPACITY) entries[count] = text;
            count++;
            if (answerOn != text) return;
            answerOn = "";
            answerTo.SendCustomEvent(answerWith);
        }

        public void _AsoOnMediaChanged() { Note("_AsoOnMediaChanged"); }
        public void _AsoOnReady() { Note("_AsoOnReady"); }
        public void _AsoOnPlay() { Note("_AsoOnPlay"); }
        public void _AsoOnPause() { Note("_AsoOnPause"); }
        public void _AsoOnSeek() { Note("_AsoOnSeek"); }
        public void _AsoOnEnd() { Note("_AsoOnEnd"); }
        public void _AsoOnStop() { Note("_AsoOnStop"); }
        public void _AsoOnError() { Note("_AsoOnError"); }
        public void _AsoOnLockChanged() { Note("_AsoOnLockChanged"); }
        public void _AsoOnAuthorityChanged() { Note("_AsoOnAuthorityChanged"); }
        public void _AsoOnQueueChanged() { Note("_AsoOnQueueChanged"); }
        public void _AsoOnTitleChanged() { Note("_AsoOnTitleChanged"); }
    }
}
