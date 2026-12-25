# Scripting

Everything here is in the namespace `Asoyon`. The player is the behaviour `AsoPlayer` on the object `Sync` below the player. Drag `Sync` into a field of that type.

## Control the player

```csharp
using Asoyon;
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class PlayButton : UdonSharpBehaviour
{
    public AsoPlayer player;
    public VRCUrl url;
    public VRCUrl mobileUrl;

    public override void Interact()
    {
        player.PlayUrl(url, mobileUrl);
    }
}
```

Leave `mobileUrl` empty in the inspector if there is no second link.

Shared actions are requests. The client that keeps the state checks the permission of the caller and then changes it for everyone:

| Method | Action |
|---|---|
| `PlayUrl(main, alt)` | Play a link now |
| `PlayUrlAt(main, alt, entryFlags, startSeconds)` | The same, with flags and a start position. With -1 the video starts at the time in the link, or at the beginning |
| `Enqueue(main, alt, title, entryFlags)` | Add to the queue. The title may be empty: **Look up titles** on the tab **Content** can fill it in. Flags: 0, or `AsoK.EF_LIVE` for a stream |
| `EnqueueWithSubtitle(main, alt, title, entryFlags, subtitle, subtitleLang)` | Add to the queue with a subtitle link and its language code |
| `PlayEntry(entryId)`, `QueueRemove(entryId)`, `QueueMove(entryId, beforeEntryId)` | Play, remove or move a waiting entry of the queue. Its id is `Queue.IdAt(i)`. `beforeEntryId` 0 moves it to the end. `PlayEntry` also takes `History.IdAt(i)` |
| `PlayTrack(listIndex, trackIndex)` | Play a video of a playlist, counted from 0 |
| `SetPaused(paused)`, `Seek(seconds)`, `SetSpeed(speed)` | Playback. The speed must lie between `SpeedMin` and `SpeedMax` |
| `SetAB(startSeconds, endSeconds)` | Repeat a part of the video. `SetAB(0, 0)` ends that |
| `Advance(direction)` | 1 for next, -1 for previous |
| `SetRepeat(mode)`, `SetShuffle(on)` | `AsoK.REPEAT_NONE`, `REPEAT_ONE` or `REPEAT_ALL` |
| `SetVideoMode(stereoMode, stereoFull, projection)` | 3D and 360 video: an `AsoK.STEREO_*` and an `AsoK.PROJECTION_*` value |
| `SetBackendHint(backendHint)` | The video player for the current video: `AsoK.BACKEND_AUTO`, `BACKEND_UNITY` or `BACKEND_AVPRO` |
| `AddSubtitleUrl(url, languageCode)`, `RemoveSubtitleUrl(index)` | Subtitle links of the current video. The index counts from 0 in `SubtitleUrlAt(i)` |
| `SetTitle(title)`, `SetQueueTitle(entryId, title)` | The title of the current video, or of a waiting entry that has none |
| `SetLocked(locked)`, `Grant(target, granted)` | Access |
| `_StopMedia()`, `_QueueClear()`, `_ReloadForEveryone()` | Stop, clear the queue, reload |

Each returns a request id, or -1 when it was refused at once. `LastRefusal` then holds the reason, one of the `AsoK.RES_*` values. The final answer comes with `OnAsoRequestResult`. The constants are in `Asoyon.Core.AsoK`.

A call from inside a network event of your own returns -1 and leaves `LastRefusal` as it was. Otherwise one player could act with the permissions of another. Calls from a listener, hook or link filter are not refused this way.

These methods change only the local viewer:

| Method | Action |
|---|---|
| `_Resync()` | Jump to the shared position. A live stream is loaded again. A viewer who does not follow is not moved |
| `_ReloadLocal()` | Load the video again. When it failed for everyone, this calls `_ReloadForEveryone()` instead |
| `SetUserOffset(seconds)` | The sync offset, from -5 to 5 |
| `SetFollowShared(follow)` | With `false`, this viewer stops following the shared position. With `true`, they go back to it |
| `LocalSetPaused(paused)`, `LocalSeek(seconds)` | Pause and seek for a viewer who does not follow. Otherwise they do nothing |
| `SetLocalBackend(backendHint)`, `SetUrlChoice(choice)` | The video player, an `AsoK.BACKEND_*` value, and the link: `AsoK.URL_AUTO`, `URL_MAIN` or `URL_ALT` |
| `SetLocalVariant(maxResolution, lowLatency)` | The highest resolution as a height in pixels, 0 for automatic, and low latency |
| `SetLocalLoading(load)` | With `false`, unload the video and load nothing more. With `true`, join at the shared position |
| `Audio._SetVolume(volume)`, `Audio._SetMuted(muted)` | Sound. The volume goes from 0 to 1 |

The others do not wait for a viewer who loads nothing. An [Aso Area](screens-and-speakers.md#a-player-per-room) calls `SetLocalLoading` each time the viewer enters or leaves it, so do not call it yourself for a player with areas.

Useful properties:

- The video: `UrlMain`, `UrlAlt`, `Title`, `Duration` (0 for a stream and while the length is unknown), `IsLive`, `AddedBy` (a player id), `ListIndex`, `TrackIndex`.
- Shared playback: `Phase` (an `AsoK.PHASE_*` value), `IsPaused`, `SharedPosition`, `Speed`, `RepeatMode`, `Shuffle`, `ABStart`, `ABEnd`, `StereoMode`, `StereoFull`, `Projection`, `BackendHint`.
- Access: `IsLocked`, `LocalTier`, `TierOf(player)`, `IsGranted(playerId)`, `Authority`, `IsAuthority`, and `CanDo(action)` with an `AsoK.ACT_*` value. A tier is an `AsoK.TIER_*` value.
- This viewer: `Position`, `LocalState` (an `AsoK.L_*` value), `LocalFailClass`, `IsBuffering`, `UserOffset`, `FollowsShared`, `LocalPaused`, `LocalBackend`, `UrlChoice`, `LocalMaxResolution`, `LocalLowLatency`, `LocalLoading`, `Audio.Volume`, `Audio.Muted`.
- Subtitle links: `SubtitleUrlCount`, `SubtitleUrlAt(i)`, `SubtitleLangAt(i)`, `SubtitleAddedByAt(i)`.
- Lists: `Queue` and `History` have `Count`, `IdAt(i)`, `MainAt(i)`, `AltAt(i)`, `TitleAt(i)` and `AddedByAt(i)`. `Queue` holds the entries that wait, without the one that plays.

Get the picture from `VideoTexture`: reading it once keeps the texture up to date from then on.

## Events

Extend `AsoListener` and override what you need. This script switches lights off while a video plays:

```csharp
using Asoyon;
using UdonSharp;
using UnityEngine;

[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class RoomLights : AsoListener
{
    public GameObject lights;

    public override void OnAsoPlay(AsoPlayer p)
    {
        lights.SetActive(false);
    }

    public override void OnAsoPause(AsoPlayer p)
    {
        lights.SetActive(true);
    }

    public override void OnAsoEnd(AsoPlayer p)
    {
        lights.SetActive(true);
    }

    public override void OnAsoStop(AsoPlayer p)
    {
        lights.SetActive(true);
    }
}
```

Place it below the player, or add it to **Listeners** on the tab **Integrations**. At runtime, use `player._AddListener(listener)` and `player._RemoveListener(listener)`. Events run on every client, so a listener needs no network event of its own.

| Event | When |
|---|---|
| `OnAsoMediaChanged(p)` | Another video, or none |
| `OnAsoLoading(p)`, `OnAsoReady(p)` | This viewer's video loads, is ready |
| `OnAsoPlay(p)`, `OnAsoPause(p)`, `OnAsoSeek(p, seconds)` | Shared playback changed |
| `OnAsoEnd(p)`, `OnAsoStop(p)` | The video ended by itself, was stopped |
| `OnAsoError(p, failClass)`, `OnAsoRetry(p, failClass, delay)` | This viewer's video failed, will be tried again after `delay` seconds. After the error the player keeps trying about once a minute, unless the link is blocked or cannot play on this device. See `AsoK.FAIL_*` |
| `OnAsoLiveChanged(p, live)`, `OnAsoDurationChanged(p, seconds)`, `OnAsoTitleChanged(p, title)` | Facts about the video |
| `OnAsoSpeedChanged(p, speed)`, `OnAsoRepeatChanged(p, mode, shuffle)`, `OnAsoABChanged(p, start, end)`, `OnAsoVideoModeChanged(p, stereo, projection)` | Shared settings |
| `OnAsoLockChanged(p, locked)` | Locked, unlocked, or someone was given or lost control |
| `OnAsoAuthorityChanged(p, authority)` | Another client keeps the state |
| `OnAsoQueueChanged(p)` | The queue or the history |
| `OnAsoTextureChanged(p, texture)` | The picture came or went. Without a picture, `texture` is null |
| `OnAsoVolumeChanged(p, volume, muted)`, `OnAsoLocalStateChanged(p, localState)` | This viewer's sound, state or settings |
| `OnAsoSubtitle(p, text)`, `OnAsoSubtitleTracksChanged(p)` | Subtitles |
| `OnAsoLoop(p)` | This viewer's video started again with Repeat One |
| `OnAsoBackendSwitchFailed(p, backend)` | The backend that was chosen could not play the video, and the one before is back |
| `OnAsoRequestResult(p, reqId, result)` | The answer to a request, `AsoK.RES_OK` or a reason |

## Hooks

A hook is asked before an action and can stop it. This one limits the speed:

```csharp
using Asoyon;
using Asoyon.Core;
using UdonSharp;
using VRC.SDKBase;

[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class SpeedLimit : AsoHook
{
    public float fastest = 1.5f;

    public override void _AsoBefore(AsoPlayer player, int action, VRCPlayerApi caller, VRCUrl main, VRCUrl alt, float value, int id)
    {
        if (action == AsoK.ACT_SPEED && value > fastest) cancel = true;
    }
}
```

Add it to **Hooks** on the tab **Integrations**, or at runtime with `player._AddHook(hook)` and `player._RemoveHook(hook)`. Unlike a listener, a hook is not found by itself.

`action` is one of the `AsoK.ACT_*` values. `value` and `id` depend on it: for `ACT_SEEK` the value is in seconds, for `ACT_PAUSE` it is 1 or 0, and for `ACT_PLAY_TRACK` the value is the playlist and the id is the video. For `ACT_TITLE` the id is the entry in the queue, or 0 for the current video.

The hook runs after the permission check, on the client that keeps the state. That can be anyone, and it changes when people leave. Decide only on things that are the same for everyone, such as the arguments, fixed settings or synced variables. Hooks see requests of players. They do not see a playlist that goes on by itself.

## Link filter

A filter decides whether a link that someone enters may play:

```csharp
using Asoyon;
using UdonSharp;
using VRC.SDKBase;

[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class HttpsOnly : AsoUrlFilter
{
    public override bool _AsoAllowUrl(AsoPlayer player, VRCPlayerApi caller, VRCUrl main, VRCUrl alt)
    {
        return IsSecure(main) && IsSecure(alt);
    }

    private bool IsSecure(VRCUrl url)
    {
        string text = url.Get();
        return string.IsNullOrEmpty(text) || text.StartsWith("https://");
    }
}
```

Add it to **Link filters** on the tab **Integrations**, or at runtime with `player._AddUrlFilter(filter)` and `player._RemoveUrlFilter(filter)`. It runs after the built-in filter, on the same client as a hook. A subtitle link that a viewer adds comes as `main`. Videos of a playlist are not filtered.

## Udon Graph

Send these events to the `AsoPlayer` behaviour on `Sync` with `SendCustomEvent`: `_Play`, `_Pause`, `_PlayPause`, `_Next`, `_Previous`, `_Stop`, `_Lock`, `_Unlock`, `_RepeatNone`, `_RepeatOne`, `_RepeatAll`, `_ShuffleOn`, `_ShuffleOff`, `_ClearAB`. `_Play` goes on with a paused video, and plays a video that ended once more. It does nothing after a stop.

For anything with a value, put the component **Aso Graph Bridge** on an object of its own, not on `Sync`. With more than one player in the scene, set its **Player** or make it a child of the player. Set a variable on it, then send the event:

| Variables | Events |
|---|---|
| `asoInUrl`, `asoInUrlAlt`, `asoInLive` | `_AsoPlayUrl`, `_AsoEnqueue` |
| `asoInSeconds` | `_AsoSeek` |
| `asoInFloat` | `_AsoSetSpeed`, `_AsoSetVolume`, `_AsoSetOffset` |
| `asoInInt` | `_AsoSetRepeat` |
| `asoInInt` for the playlist, `asoInInt2` for the video | `_AsoPlayTrack` |
| `asoInBool` | `_AsoSetLocked`, `_AsoSetMuted`, `_AsoSetShuffle` |

To receive events, add your graph to **Targets** of the bridge. It gets `_AsoOnMediaChanged`, `_AsoOnReady`, `_AsoOnPlay`, `_AsoOnPause`, `_AsoOnSeek`, `_AsoOnEnd`, `_AsoOnStop`, `_AsoOnError`, `_AsoOnLockChanged`, `_AsoOnAuthorityChanged`, `_AsoOnQueueChanged` and `_AsoOnTitleChanged`. Tick a value such as **Write Title**, and the bridge writes it to the variable `asoOutTitle` of your graph before each event. Your graph needs a variable with that name. The others are `asoOutUrl`, `asoOutPhase`, `asoOutPaused`, `asoOutLive`, `asoOutPosition`, `asoOutDuration`, `asoOutSpeed`, `asoOutLocked`, `asoOutAuthority`, `asoOutError`, `asoOutVolume` and `asoOutMuted`.
