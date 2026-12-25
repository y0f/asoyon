# Playlists

A player can have any number of playlists. Each is an object below `Content` with the component **Aso Playlist**.

## Add videos

Open **Tools > asoyon > Playlist Editor**. It shows all playlists of a player in one table.

- **New playlist** adds an empty playlist.
- **Add videos...** reads videos from one of these sources:

| Source | What it takes |
|---|---|
| Paste links | One video per line. A title before the link is taken over. A second link on the line is the one for Quest and phones. Rows from a spreadsheet work too |
| YouTube playlist | The address of a playlist that is Public or Unlisted. Mixes cannot be read |
| File | A `.json` file made with **Export...**, or a `.txt` or `.csv` file with one video per line |

You can also copy links and press Ctrl+V in the table. Drag videos to change their order or to put them in another playlist. Ctrl+D duplicates, Delete removes, and every step can be undone.

## Settings of a video

| Field | Meaning |
|---|---|
| Title | Shown to viewers. When it is empty, the player looks it up while the video plays |
| Link | The video |
| Mobile link | Optional. Another link for Quest and phones |
| Live | A stream without an end. On when you import a Twitch channel or a VRCDN stream |
| Backend | **Auto** is right for almost every link |

Select one video to add [subtitles](subtitles.md) and **Other versions**: extra links for a device, a backend, a resolution or viewers with low latency on. The version that fits a viewer best plays in place of the link above it.

A link may hold a start time, such as `t=90` or `t=1m30s`.

## Tools in the window

- **Fetch titles** fills in titles that are empty.
- **Check links** tests whether each link still answers. This does not prove that VRChat can play it.
- **Select repeats** in the bar at the bottom selects videos that are twice in one playlist.
- **Make links** builds mobile links or other versions from a template, for several selected videos.
- **Export...** saves all playlists to a file for another project.

These tools and the YouTube import contact the sites of your links. The window asks first.

## Start a playlist by itself

On the tab **Playback** of the player, set **Start with** to **Playlist** and pick it. **Repeat** and **Shuffle** are on the same tab. **Repeat** on **All** also plays the queue round, or a single video again. A queued video that failed or was skipped does not come back.

The queue goes before the playlist. When the queue is empty, the playlist goes on where it was.

## Good to know

- A playlist whose object is switched off is left out of the world. The editor still shows it.
- Playlists are part of the world. VRChat does not let a running world create links, so a change needs a new upload.
- With more than 5,000 videos the check gives a warning, because joining takes longer.
- Playlist videos are not checked by the link filter on the tab **Permissions**, unless someone adds them to the queue. In the queue they play without their **Other versions**.
