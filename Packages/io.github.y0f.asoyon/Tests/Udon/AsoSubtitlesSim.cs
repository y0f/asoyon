using UdonSharp;
using VRC.SDKBase;

namespace Asoyon.Tests
{
    // AsoSubtitles with a player that the test sets by hand. Only the reads of AsoPlayer and the two callbacks to it are replaced.
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class AsoSubtitlesSim : AsoSubtitles
    {
        public AsoContent simContent;
        public AsoPrefs simPrefs;
        public int simMediaId;
        public int simEntryId;
        public VRCUrl simUrl;
        public bool simLive;
        public int simState;
        public float simPosition;
        public VRCUrl[] simUrls;
        public string[] simLangs;
        public int[] simBy;

        public string log = "";
        public int trackEvents;
        // Set: this listener switches the subtitles off from inside the event, as a UI may.
        public bool switchOffInEvent;

        protected override void ReadPlayer()
        {
            content = simContent;
            prefs = simPrefs;
            mediaId = simMediaId;
            entryId = simEntryId;
            mainUrl = simUrl;
            live = simLive;
            localState = simState;
            urlCount = simUrls == null ? 0 : simUrls.Length;
            for (int i = 0; i < urlCount; i++)
            {
                urls[i] = simUrls[i];
                urlLangs[i] = simLangs[i];
                urlBy[i] = simBy[i];
            }
        }

        protected override void ReadClock()
        {
            localState = simState;
            position = simPosition;
        }

        protected override void RaiseText()
        {
            log += "[" + CurrentText + "]";
        }

        protected override void RaiseTracks()
        {
            trackEvents++;
            if (!switchOffInEvent) return;
            switchOffInEvent = false;
            _SetEnabled(false);
        }
    }
}
