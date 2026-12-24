# Troubleshooting

Start with **Tools > asoyon > Validate Scene**. Each message has a code, and the [list of codes](codes.md) explains what to do.

## A video does not play

The controls name the reason:

| Message | What to do |
|---|---|
| This host needs Allow Untrusted URLs | Turn on **Allow Untrusted URLs** in the VRChat settings, on each device. For public instances the site also has to be on the list of allowed domains of the world, on vrchat.com |
| Rate limited, retrying in ... s | Wait. VRChat allows one load every five seconds per viewer, for all players in the world together. Another video player in the scene uses up the same turns |
| This device cannot play http links. Use https. | Quest and phones need a link with `https://` |
| This device cannot play this kind of link | The device has no backend for it. The Unity backend does not play streams |
| This link does not work. Check it or try another. | Open the link in a browser. Videos that are private, limited by age or blocked in a country often fail |
| Stream offline. Press Reload when it is back. | The stream did not answer after several attempts |
| The server did not answer. Press Reload. | Press **Reload**. If it stays, the site is slow or blocks VRChat |

**Reload** loads the video again for you. **Reload for all** under **Host** in the settings does it for everyone.

## It plays for some people only

Someone at the level of **Who can check viewers** can press **Roll call** under **Host** in the settings. It asks every viewer for their state and shows who plays, who is blocked and who is behind.

If only Quest and phone viewers fail, add a **Mobile link** and check that both links start with `https://`.

## Picture and sound are not in step

Press **Resync** (F7 on desktop). If one device is always early or late, set **Sync offset** in the settings, up to 5 seconds either way. Live streams have no shared time, so viewers can be some seconds apart.

## The buttons are grey

The player is locked or your level is too low. See [Permissions](permissions.md). If nobody can unlock a public instance, add your display name to **Allowlist**.

## The editor plays nothing

- Only the Unity backend works in the editor. Streams play only in VRChat.
- For pages such as YouTube, `yt-dlp` has to be found. See **Tools > asoyon > Settings**.
- Test with a direct `https://` link to an `.mp4` file.

## There is no sound

Each backend needs a speaker. Check the tab **Audio**, and that the Audio Source of the speaker reaches the place where you stand.

## Speed has no effect on some videos

VRChat has no official way to set the speed. For AVPro, asoyon needs a small file in `Assets/AvProVideo`, which it installs by itself. If it is missing, the check shows [ASO0015](codes.md#aso0015). Live streams always play at normal speed.

## The controls are in English

A language that is still a draft is not chosen by itself. Pick it under **Language** in the settings.

## No title for a link

The player reads the title from the page of the video. This works only when the person who added it, or the current host, has **Allow Untrusted URLs** on. Titles you write in a playlist always show.

## Changes have no effect

- Playlists and settings are stored in the world when you build. Upload the world again.
- Volume, language and other choices are saved for each viewer, so a new default does not reach people who changed them before.

## Report a problem

Turn on **Debug panel** on the tab **Advanced** to see what the player is doing. Then open an [issue](https://github.com/y0f/asoyon/issues) with:

- the version of asoyon and of the VRChat SDK
- the device and the kind of instance
- the link, if you can share it
- the lines with `[asoyon]` from the VRChat log or the Unity Console

A log can hold display names and links. Remove what you do not want to share.
