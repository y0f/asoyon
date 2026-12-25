# Playlists

A player can have several playlists. Each is an object below `Content` with the component **Aso Playlist**.

## Add videos

Open **Tools > asoyon > Playlist Editor**. It shows all playlists of a player in one table.

- **New playlist** adds an empty playlist.
- **Add videos...** reads videos from one of these sources:

| Source | What it takes |
|---|---|
| Paste links | One video per line. A title before the link is taken over. A second link on the line is the one for Quest and phones. Rows from a spreadsheet work too |
| YouTube playlist | The address of a playlist that is Public or Unlisted. Mixes cannot be read |
| File | A `.json` file made with **Export...**, or a `.txt` or `.csv` file with one video per line |

You can also copy links and press Ctrl+V in the table. Drag videos to change their order or to put them in another playlist. Dragging is off while the search or a filter other than **All videos** is in use. Ctrl+D duplicates, Delete removes, and every step can be undone.

## Settings of a video

| Field | Meaning |
|---|---|
| Title | Shown to viewers. When it is empty, the list shows the link, and the player looks the title up when the video plays, unless **Look up titles** on the tab **Content** is off. See [No title for a link](troubleshooting.md#no-title-for-a-link) |
| Link | The video |
| Mobile link | Optional. Another link for Quest and phones |
| Live | A stream without an end. **Add videos...** and Ctrl+V turn it on for a Twitch channel, a VRCDN stream and an `rtsp://` or `rtmp://` link |
| Backend | **Auto** is right for almost every link |

Select one video to add [subtitles](subtitles.md) and **Other versions**: extra links for a device, a backend, a resolution or viewers with low latency on. The version that fits a viewer best plays in place of the link above it.

A link may hold a start time, such as `t=90` or `t=1m30s`.

## Tools in the window

Select a playlist or several videos to see **Fetch titles** and **Check links**.

- **Fetch titles** fills in titles that are empty.
- **Check links** tests whether each link still answers. This does not prove that VRChat can play it.
- When the same video is twice in one playlist, a button in the bar at the bottom selects the later copies. Delete removes them.
- **Make links** builds mobile links or other versions from a template, for several selected videos.
- **Export...** saves all playlists to a file for another project.

**Fetch titles**, **Check links** and the YouTube import contact the sites of your links. The window asks first.

## Start a playlist by itself

On the tab **Playback** of the player, set **Start with** to **Playlist** and pick it. **Repeat** and **Shuffle** are on the same tab. As long as no playlist has started, **Repeat** on **All** plays the queue round, or a single video again. A queued video that failed or was skipped does not come back.

The queue goes before the playlist. When the queue is empty, the playlist goes on where it was.

## Good to know

- A playlist whose object is switched off is left out of the world. The editor still shows it.
- Playlists are part of the world. VRChat does not let a running world create links, so a change needs a new upload.
- With more than 5,000 videos in one player, the check gives the warning [ASO0024](codes.md#aso0024): the world gets larger and joining takes longer.
- In the controls, a search field shows when a playlist has more videos than fit on the panel. It searches the titles, and the link of a video without a title.
- Playlist videos are not checked by **Filter** on the tab **Permissions**, unless someone adds them to the queue. In the queue they play without their **Other versions**.
