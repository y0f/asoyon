using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace Asoyon.Tests
{
    // Writes down every typed event, and can answer each of them with a request from inside the callback.
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class AsoListenerSpy : AsoListener
    {
        private const int CAPACITY = 1024;

        // Shared by several spies, so the order between them shows.
        public AsoListenerSpy journal;
        public string prefix = "";
        public string[] entries = new string[CAPACITY];
        public int count;
        // How many more callbacks ask for something in return.
        public int nestLeft;
        // Only the events that begin with this ask, when it is set.
        public string nestOn = "";
        public int nested;
        public int nestedRefused;
        public Texture lastTexture;
        public int queuePlayingId;

        public void _Write(string text)
        {
            if (count < CAPACITY) entries[count] = text;
            count++;
        }

        private void Note(AsoPlayer p, string text)
        {
            if (Utilities.IsValid(journal)) journal._Write(prefix + text);
            else _Write(prefix + text);
            if (nestLeft <= 0 || !text.StartsWith(nestOn, System.StringComparison.Ordinal)) return;
            nestLeft--;
            nested++;
            if (p.SetTitle("nested " + nested) < 0) nestedRefused++;
        }

        public override void OnAsoMediaChanged(AsoPlayer p)
        {
            Note(p, "MediaChanged");
        }

        public override void OnAsoLoading(AsoPlayer p)
        {
            Note(p, "Loading");
        }

        public override void OnAsoReady(AsoPlayer p)
        {
            Note(p, "Ready");
        }

        public override void OnAsoPlay(AsoPlayer p)
        {
            Note(p, "Play");
        }

        public override void OnAsoPause(AsoPlayer p)
        {
            Note(p, "Pause");
        }

        public override void OnAsoSeek(AsoPlayer p, float seconds)
        {
            Note(p, "Seek " + (seconds));
        }

        public override void OnAsoEnd(AsoPlayer p)
        {
            Note(p, "End");
        }

        public override void OnAsoStop(AsoPlayer p)
        {
            Note(p, "Stop");
        }

        public override void OnAsoError(AsoPlayer p, int failClass)
        {
            Note(p, "Error " + (failClass));
        }

        public override void OnAsoRetry(AsoPlayer p, int failClass, float delay)
        {
            Note(p, "Retry " + (failClass));
        }

        public override void OnAsoLiveChanged(AsoPlayer p, bool live)
        {
            Note(p, "LiveChanged " + (live));
        }

        public override void OnAsoDurationChanged(AsoPlayer p, float seconds)
        {
            Note(p, "DurationChanged " + (seconds));
        }

        public override void OnAsoSpeedChanged(AsoPlayer p, float speed)
        {
            Note(p, "SpeedChanged " + (speed));
        }

        public override void OnAsoRepeatChanged(AsoPlayer p, int mode, bool shuffle)
        {
            Note(p, "RepeatChanged " + (mode + "," + shuffle));
        }

        public override void OnAsoABChanged(AsoPlayer p, float start, float end)
        {
            Note(p, "ABChanged " + (start + "," + end));
        }

        public override void OnAsoVideoModeChanged(AsoPlayer p, int stereo, int projection)
        {
            Note(p, "VideoModeChanged " + (stereo + "," + projection));
        }

        public override void OnAsoLockChanged(AsoPlayer p, bool locked)
        {
            Note(p, "LockChanged " + (locked));
        }

        public override void OnAsoAuthorityChanged(AsoPlayer p, VRCPlayerApi authority)
        {
            Note(p, "AuthorityChanged " + (Utilities.IsValid(authority) ? authority.playerId : -1));
        }

        public override void OnAsoQueueChanged(AsoPlayer p)
        {
            queuePlayingId = p.Queue.PlayingId;
            Note(p, "QueueChanged");
        }

        public override void OnAsoTitleChanged(AsoPlayer p, string title)
        {
            Note(p, "TitleChanged " + (title));
        }

        public override void OnAsoTextureChanged(AsoPlayer p, Texture texture)
        {
            lastTexture = texture;
            Note(p, "TextureChanged " + (Utilities.IsValid(texture)));
        }

        public override void OnAsoVolumeChanged(AsoPlayer p, float volume, bool muted)
        {
            Note(p, "VolumeChanged " + (volume + "," + muted));
        }

        public override void OnAsoSubtitle(AsoPlayer p, string text)
        {
            Note(p, "Subtitle " + (text));
        }

        public override void OnAsoLoop(AsoPlayer p)
        {
            Note(p, "Loop");
        }

        public override void OnAsoBackendSwitchFailed(AsoPlayer p, int backend)
        {
            Note(p, "BackendSwitchFailed " + (backend));
        }

        public override void OnAsoSubtitleTracksChanged(AsoPlayer p)
        {
            Note(p, "SubtitleTracksChanged");
        }

        public override void OnAsoRequestResult(AsoPlayer p, int reqId, int result)
        {
            Note(p, "RequestResult " + (reqId + "," + result));
        }

        public override void OnAsoLocalStateChanged(AsoPlayer p, int localState)
        {
            Note(p, "LocalStateChanged " + (localState));
        }
    }
}
