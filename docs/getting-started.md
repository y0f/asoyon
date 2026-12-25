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
| Mobile-first | Highest resolution 720p on PC and 480p on Quest and phones, until a viewer changes it. Does not share the video with avatars |
| Pickup Screen | A small screen that players can pick up. The controls and speakers move with it |

The first player also adds the object `AsoyonScheduler` to the scene. VRChat allows each viewer one video load every five seconds for the whole world, and this object hands out the turns. Keep exactly one.

## Set it up

Select the player. All settings are in the inspector of its root object, the component **Aso Config**, in nine tabs. You do not need to change the objects below it, except playlists, screens and speakers.

To play something when the world opens, go to the tab **Playback** and set **Start with**:

- **Default Url** plays one **Video link**. **Link for Quest and phones** is optional.
- **Playlist** starts one of the [playlists](playlists.md).

A video starts when everyone has loaded it. **Wait for slower viewers (seconds)** on the same tab limits how long the first ones wait, and 0 starts it without waiting.

**Backend** can stay on **Auto**. AVPro plays streams and most sites. The Unity backend plays plain video files.

The tab **Appearance** holds the colours of the controls. Press **Grayish black**, **Light**, **Pink** or **Green**, or pick your own **Accent**, **Background** and **Text**. The other tones follow from these three.

## Try it in the editor

Press Play. Only the Unity backend works in the editor, so live streams do not play there.

A link to a page, such as YouTube, first has to become a link to a file. asoyon does this with the `yt-dlp` that the VRChat client installs, so start the client once on this computer. **Tools > asoyon > Settings** shows whether it was found and lets you pick another one or switch this off.

## Check the scene

**Tools > asoyon > Validate Scene** lists what is wrong, often with a button that repairs it. The same check runs before every build, and an error stops the build. The [list of codes](codes.md) explains each message.

Then test with **Build & Test** or a private upload, on every device you support.

## What a viewer can do

- Paste a link and press **Play now** or **Add to queue**. While the player is locked, [the lock](permissions.md#the-lock) decides who can.
- Paste a Twitch channel or a VRCDN stream: **Live** turns on by itself. For another live stream, turn it on yourself.
- On desktop, copy the link of what plays from **Video link** at the bottom of the settings. Turn off **Show the video link** on the tab **Content** to hide it from everyone.
- Select a video in a playlist or in the history and press **Play now**, **Play again** or **Add to queue**.
- Select a video in the queue and press **Play next** to put it first in line.
- Search a playlist by title. The search field shows when the playlist is longer than the panel.
- In VR and on phones, go 10 seconds back or ahead with the keys beside **Play**.
- After a stop, press **Play** to go on with the queue or the playlist.
- Change their own volume on the controls, and the resolution, sync offset, subtitles, brightness, colours and language in the settings. VRChat saves these choices for this world.
- Set **Colours** to **World**, **Dark** or **Light**. World shows the colours you picked, and the choice changes the panels only for that viewer.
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

Esc also leaves fullscreen. With two players nearby, the keys work on the nearest one, or on the one in fullscreen.

**Keyboard shortcuts (m)** on the tab **Advanced** changes the distance.

## Demo scene

In the Package Manager, select **asoyon** and import the sample **Demo scene**. It is a lounge with a screen, a playlist, subtitles and a light switch.
