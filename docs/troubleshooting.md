# Troubleshooting

Start with **Tools > asoyon > Validate Scene**. Each message has a code, and the [list of codes](codes.md) explains what to do.

## A video does not play

The controls name the reason:

| Message | What to do |
|---|---|
| This host needs Allow Untrusted URLs | Each viewer turns on **Allow Untrusted URLs** in the VRChat settings and presses **Reload**. In Public and Group Public instances the site also has to be on the list of allowed domains of the world, on vrchat.com |
| Rate limited, retrying in ... s | Wait. VRChat allows each viewer one video load every five seconds, for all video players in the world together |
| This device cannot play http links. Use https. | Quest and phones need a link with `https://` |
| This device cannot play this kind of link | No backend of the player can play it. The Unity backend does not play streams, and it is the only one that works in the editor |
| This link does not work. Check it or try another. | Open the link in a browser. Videos that are private, limited by age or blocked in a country often fail |
| Stream offline, checking again in ... s | Wait. The player checks about once a minute and plays the stream at the first check after it is back |
| Slow connection, trying again in ... s | Wait, or choose a lower **Maximum resolution** in the settings. The video stopped to buffer for too long, so the player loads it again |
| This did not play for anyone. A host can start it again. | Ask someone who may play videos to press **Reload** |
| The server did not answer. Press Reload. | Press **Reload**. The video did not load in time |

When a video file plays for others and not for you, the player tries a few times and then keeps trying about once a minute. The controls then show the reason, followed by **Trying again in ... s**. **Reload** loads the video again for you without the wait. **Reload for all** under **Host** in the settings does it for everyone. When the video failed for everyone, **Reload** starts it again for everyone, and only someone who may play videos can press it.

## It plays for some people only

Someone at the level of **Who can check viewers** can press **Roll call** under **Host** in the settings. It asks every viewer for their state and shows who plays, who is blocked and who is behind.

If only Quest and phone viewers fail, add a **Mobile link** and check that both links start with `https://`.

If the player has areas, a viewer outside all of them loads nothing and sees the standby picture. See [A player per room](screens-and-speakers.md#a-player-per-room).

## Viewers are not in step

Press **Resync** (F7 on desktop). For a live stream it loads the stream again for you. If one device is always early or late, set **Sync offset** in the settings on that device, up to 5 seconds either way. Live streams have no shared time, so viewers can be some seconds apart.

## The buttons are grey

The player is locked or your level is too low. See [Permissions](permissions.md). If nobody can unlock a public instance, add your display name to **Allowlist**.

## The editor plays nothing

- Only the Unity backend works in the editor. Streams play only in VRChat.
- For pages such as YouTube, `yt-dlp` has to be found. See **Tools > asoyon > Settings**.
- Test with a direct `https://` link to an `.mp4` file.

## There is no sound

Each backend needs a speaker. Check the tab **Audio**, and that the Audio Source of the speaker reaches the place where you stand.

## Speed has no effect on some videos

To change the speed on AVPro, asoyon needs a small file in `Assets/AvProVideo`, which it installs by itself. If it is missing, the check shows [ASO0015](codes.md#aso0015). Live streams always play at normal speed. AVPro loads a video again for a new speed, so the video stops for a moment and goes on at the same place.

## The controls are in English

A language that is still a draft is not chosen by itself. If there is a draft in the language of your VRChat, the controls show a button with its name until you choose a language. You can also pick it under **Language** in the settings. A language that is switched off under **Languages of the controls** on the tab **Subtitles** is not in the world.

## No title for a link

With **Look up titles** on, on the tab **Content**, the player reads the title from the page of the video. It does so for YouTube, Twitch, Vimeo, Niconico, SoundCloud, Dailymotion and Mixcloud. A link to a file has no title.

The person who added the video looks up the title and needs **Allow Untrusted URLs** on. A video in the queue shows its link until then. For the video that plays, the host looks it up if that person could not. Titles you write in a playlist always show.

## Changes have no effect

- Playlists and settings are stored in the world when you build. Upload the world again.
- Volume, language and other choices are saved for each viewer, so a new default does not reach people who changed them before.

## Report a problem

Turn on **Debug panel** on the tab **Advanced** to see what the player is doing. Then open an [issue](https://github.com/y0f/asoyon/issues) with:

- the version of asoyon and of the VRChat SDK
- the device and the kind of instance
- the link, if you can share it
- the lines with `[asoyon]` from the VRChat log or the Unity Console

These lines name the site of each link, and in the Unity Console the whole link. Remove what you do not want to share.
