# Getting started

You need Unity 2022.3 and the VRChat Worlds SDK 3.10.7 or a later 3.10 version. The [README](../README.md#install) explains how to install the package.

## Add a player

Choose **GameObject > asoyon**, then one of these:

| Entry | What you get |
|---|---|
| Video Player | The player with one screen, speakers and controls |
| Basic | The same, as a preset |
| With Playlist | Starts a playlist of three open films and repeats it. Replace them with your own videos |
| Stream | For live streams: AVPro, low latency, locked at the start |
| Multi-screen | Three screens |
| Mobile-first | At most 720p on PC and 480p on Quest and phones. Does not share the video with avatars |
| Pickup Screen | A small screen that players can pick up |

The first player also adds the object `AsoyonScheduler` to the scene. VRChat allows each viewer one video load every five seconds for the whole world, and this object hands out the turns. Keep exactly one.

## Set it up

Select the player. All settings are in the inspector of its root object, the component **Aso Config**, in nine tabs. You do not need to change the objects below it, except playlists, screens and speakers.

To play something when the world opens, go to the tab **Playback** and set **Start with**:

- **Default Url** plays one **Video link**. **Link for Quest and phones** is optional.
- **Playlist** starts one of the [playlists](playlists.md).

**Backend** can stay on **Auto**. AVPro plays streams and most sites. The Unity backend plays plain video files.

## Try it in the editor

Press Play. Only the Unity backend works in the editor, so live streams do not play there.

A link to a page, such as YouTube, first has to become a link to a file. asoyon does this with the `yt-dlp` that the VRChat client installs, so start the client once on this computer. **Tools > asoyon > Settings** shows whether it was found and lets you pick another one or switch this off.

## Check the scene

**Tools > asoyon > Validate Scene** lists what is wrong, often with a button that repairs it. The same check runs before every build, and an error stops the build. The [list of codes](codes.md) explains each message.

Then test with **Build & Test** or a private upload, on every device you support.

## What a viewer can do

- Paste a link and press **Play now** or **Add to queue**, unless the player is locked.
- Change their own volume, resolution, sync offset, subtitles, brightness and language in the settings. VRChat saves these choices for this world.
- Stop following the others with **Follow shared playback**, and pause or seek alone.
- In VR, turn on a remote for the left or right hand with **Remote hand**.

On desktop these keys work within 10 metres of a screen:

| Key | Action |
|---|---|
| F6 | Subtitles on or off |
| F7 | Resync |
| F8 | Fullscreen |
| `[` and `]` | Volume |
| `\` | Mute |

**Keyboard shortcuts (m)** on the tab **Advanced** changes the distance.

## Demo scene

In the Package Manager, select **asoyon** and import the sample **Demo scene**. It has a playlist, two screens and subtitles.
