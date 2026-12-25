using UdonSharp;
using VRC.SDKBase;

namespace Asoyon.Tests
{
    // Calls the public API of the player as a world script does; the test sets the member name and the arguments.
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class AsoPlayerCaller : UdonSharpBehaviour
    {
        public AsoPlayer player;
        public string method;
        public object[] args;
        public object result;
        public bool known;

        public void _Call()
        {
            result = null;
            known = true;
            switch (method)
            {
                case "get_MediaId": result = player.MediaId; break;
                case "get_UrlMain": result = player.UrlMain; break;
                case "get_UrlAlt": result = player.UrlAlt; break;
                case "get_Title": result = player.Title; break;
                case "get_EntryId": result = player.EntryId; break;
                case "get_AddedBy": result = player.AddedBy; break;
                case "get_Phase": result = player.Phase; break;
                case "get_IsPaused": result = player.IsPaused; break;
                case "get_IsLive": result = player.IsLive; break;
                case "get_IsLocked": result = player.IsLocked; break;
                case "get_Speed": result = player.Speed; break;
                case "get_Duration": result = player.Duration; break;
                case "get_RepeatMode": result = player.RepeatMode; break;
                case "get_Shuffle": result = player.Shuffle; break;
                case "get_ABStart": result = player.ABStart; break;
                case "get_ABEnd": result = player.ABEnd; break;
                case "get_StereoMode": result = player.StereoMode; break;
                case "get_StereoFull": result = player.StereoFull; break;
                case "get_Projection": result = player.Projection; break;
                case "get_BackendHint": result = player.BackendHint; break;
                case "get_ListIndex": result = player.ListIndex; break;
                case "get_TrackIndex": result = player.TrackIndex; break;
                case "get_SpeedMin": result = player.SpeedMin; break;
                case "get_SpeedMax": result = player.SpeedMax; break;
                case "get_Position": result = player.Position; break;
                case "get_SharedPosition": result = player.SharedPosition; break;
                case "get_UserOffset": result = player.UserOffset; break;
                case "get_FollowsShared": result = player.FollowsShared; break;
                case "get_LocalLoading": result = player.LocalLoading; break;
                case "get_LocalPaused": result = player.LocalPaused; break;
                case "get_UrlChoice": result = player.UrlChoice; break;
                case "get_LocalBackend": result = player.LocalBackend; break;
                case "get_LocalMaxResolution": result = player.LocalMaxResolution; break;
                case "get_LocalLowLatency": result = player.LocalLowLatency; break;
                case "get_LocalState": result = player.LocalState; break;
                case "get_LocalFailClass": result = player.LocalFailClass; break;
                case "get_RetrySeconds": result = player.RetrySeconds; break;
                case "get_IsBuffering": result = player.IsBuffering; break;
                case "get_NeedsUntrustedUrls": result = player.NeedsUntrustedUrls; break;
                case "get_IsAuthority": result = player.IsAuthority; break;
                case "get_Authority": result = player.Authority; break;
                case "get_LocalTier": result = player.LocalTier; break;
                case "get_LastRefusal": result = player.LastRefusal; break;
                case "get_SubtitleUrlCount": result = player.SubtitleUrlCount; break;
                case "get_VideoTexture": result = player.VideoTexture; break;
                case "get_Queue": result = player.Queue; break;
                case "get_History": result = player.History; break;
                case "get_Content": result = player.Content; break;
                case "get_Output": result = player.Output; break;
                case "get_Audio": result = player.Audio; break;
                case "get_Subtitles": result = player.Subtitles; break;
                case "get_Bag": result = player.Bag; break;
                case "get_LastStepMs": result = player.LastStepMs; break;
                case "get_LastTickMs": result = player.LastTickMs; break;
                case "get_InboxPeak": result = player.InboxPeak; break;
                case "get_CoreByteCount": result = player.CoreByteCount; break;
                case "get_QueueByteCount": result = player.QueueByteCount; break;
                case "get_HistoryByteCount": result = player.HistoryByteCount; break;
                case "_EnsureReady": player._EnsureReady(); break;
                case "CanDo": result = player.CanDo((int)args[0]); break;
                case "TierOf": result = player.TierOf((VRCPlayerApi)args[0]); break;
                case "IsGranted": result = player.IsGranted((int)args[0]); break;
                case "SubtitleUrlAt": result = player.SubtitleUrlAt((int)args[0]); break;
                case "SubtitleLangAt": result = player.SubtitleLangAt((int)args[0]); break;
                case "SubtitleAddedByAt": result = player.SubtitleAddedByAt((int)args[0]); break;
                case "PlayUrl": result = player.PlayUrl((VRCUrl)args[0], (VRCUrl)args[1]); break;
                case "PlayUrlAt": result = player.PlayUrlAt((VRCUrl)args[0], (VRCUrl)args[1], (int)args[2], (float)args[3]); break;
                case "Enqueue": result = player.Enqueue((VRCUrl)args[0], (VRCUrl)args[1], (string)args[2], (int)args[3]); break;
                case "EnqueueWithSubtitle": result = player.EnqueueWithSubtitle((VRCUrl)args[0], (VRCUrl)args[1], (string)args[2], (int)args[3], (VRCUrl)args[4], (string)args[5]); break;
                case "QueueRemove": result = player.QueueRemove((int)args[0]); break;
                case "QueueMove": result = player.QueueMove((int)args[0], (int)args[1]); break;
                case "_QueueClear": result = player._QueueClear(); break;
                case "PlayEntry": result = player.PlayEntry((int)args[0]); break;
                case "PlayTrack": result = player.PlayTrack((int)args[0], (int)args[1]); break;
                case "SetPaused": result = player.SetPaused((bool)args[0]); break;
                case "Seek": result = player.Seek((float)args[0]); break;
                case "SetSpeed": result = player.SetSpeed((float)args[0]); break;
                case "SetRepeat": result = player.SetRepeat((int)args[0]); break;
                case "SetShuffle": result = player.SetShuffle((bool)args[0]); break;
                case "SetAB": result = player.SetAB((float)args[0], (float)args[1]); break;
                case "Advance": result = player.Advance((int)args[0]); break;
                case "_StopMedia": result = player._StopMedia(); break;
                case "SetLocked": result = player.SetLocked((bool)args[0]); break;
                case "Grant": result = player.Grant((VRCPlayerApi)args[0], (bool)args[1]); break;
                case "SetVideoMode": result = player.SetVideoMode((int)args[0], (bool)args[1], (int)args[2]); break;
                case "SetBackendHint": result = player.SetBackendHint((int)args[0]); break;
                case "AddSubtitleUrl": result = player.AddSubtitleUrl((VRCUrl)args[0], (string)args[1]); break;
                case "RemoveSubtitleUrl": result = player.RemoveSubtitleUrl((int)args[0]); break;
                case "SetTitle": result = player.SetTitle((string)args[0]); break;
                case "SetQueueTitle": result = player.SetQueueTitle((int)args[0], (string)args[1]); break;
                case "_ReloadForEveryone": result = player._ReloadForEveryone(); break;
                case "_Play": player._Play(); break;
                case "_Pause": player._Pause(); break;
                case "_PlayPause": player._PlayPause(); break;
                case "_Next": player._Next(); break;
                case "_Previous": player._Previous(); break;
                case "_Stop": player._Stop(); break;
                case "_Lock": player._Lock(); break;
                case "_Unlock": player._Unlock(); break;
                case "_RepeatNone": player._RepeatNone(); break;
                case "_RepeatOne": player._RepeatOne(); break;
                case "_RepeatAll": player._RepeatAll(); break;
                case "_ShuffleOn": player._ShuffleOn(); break;
                case "_ShuffleOff": player._ShuffleOff(); break;
                case "_ClearAB": player._ClearAB(); break;
                case "SetUserOffset": player.SetUserOffset((float)args[0]); break;
                case "_Resync": player._Resync(); break;
                case "_ReloadLocal": player._ReloadLocal(); break;
                case "SetLocalBackend": player.SetLocalBackend((int)args[0]); break;
                case "SetLocalVariant": player.SetLocalVariant((int)args[0], (bool)args[1]); break;
                case "SetUrlChoice": player.SetUrlChoice((int)args[0]); break;
                case "SetFollowShared": player.SetFollowShared((bool)args[0]); break;
                case "SetLocalLoading": player.SetLocalLoading((bool)args[0]); break;
                case "LocalSetPaused": player.LocalSetPaused((bool)args[0]); break;
                case "LocalSeek": player.LocalSeek((float)args[0]); break;
                case "_AddListener": player._AddListener((AsoListener)args[0]); break;
                case "_RemoveListener": player._RemoveListener((AsoListener)args[0]); break;
                case "_AddHook": player._AddHook((AsoHook)args[0]); break;
                case "_RemoveHook": player._RemoveHook((AsoHook)args[0]); break;
                case "_AddUrlFilter": player._AddUrlFilter((AsoUrlFilter)args[0]); break;
                case "_RemoveUrlFilter": player._RemoveUrlFilter((AsoUrlFilter)args[0]); break;
                default: known = false; break;
            }
        }
    }
}
