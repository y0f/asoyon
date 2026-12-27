# Changelog

All notable changes to this package are listed here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the versions follow [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Fixed

- With shuffle on, a playlist plays every track before it ends. It often stopped early when shuffle was turned on during the playlist, or when a track was picked. With repeat all, some rounds left out a track.
- A playlist that starts by itself with shuffle on plays in random order, not from the first track to the last.

## [0.2.0] - 2026-12-27

### Added

- A remote that lies in the room, for VR, desktop and phones. Everyone can pick it up and pass it on. Add it with **GameObject > asoyon > Remote**.

### Fixed

- The panel says correctly whether everyone can load a subtitle link. It checked the list of video sites before.
- Undo after a change of a subtitle file's encoding brings the earlier text back, and a duplicated video keeps its own.
- **Check links** and play mode look at the one video of a YouTube link that was copied from a playlist, not at the whole playlist.
- Dragging the only playlist in the playlist window no longer causes an error.

### Removed

- The option **Remove when someone leaves**, which never did anything.

## [0.1.1] - 2026-12-25

### Fixed

- A viewer who plays on through a change of speed counts as ready again at once, not up to half a minute later.
- A viewer whose video failed reports it again when playback is resumed just before the video ends.

## [0.1.0] - 2026-12-25

### Added

- A video player that keeps everyone in a world in sync, for videos and live streams.
- Unity's video player and AVPro, with a second link per video for Quest and phones.
- Controls for desktop, VR and phones in 19 languages.
- Four colour themes or your own colours. Each viewer can switch to dark or light.
- Playlists, a shared queue, history, repeat, shuffle, A-B loop and playback speed.
- A search in playlists that are longer than the panel, **Play next** in the queue, and keys for 10 seconds back and ahead in VR and on phones.
- The title of a link to a site such as YouTube, Twitch or Vimeo, looked up while it plays or waits in the queue.
- Subtitles from `.srt` and `.vtt` files in a playlist, or from a link that a viewer adds.
- A lock, and a permission level for each of 24 actions.
- Several screens and speakers, 3D and 360 video, and a shared video texture.
- Less shimmer on small, distant and slanted screens, and a smooth edge around the picture.
- Areas for worlds with several rooms: viewers outside do not load the video.
- A video file that failed for one viewer is tried again about once a minute while the others watch.
- **Resync** loads a live stream again for the viewer who presses it.
- The playlist editor, with imports from pasted links, YouTube playlists and files.
- A check of the scene before every build.
- Links to pages such as YouTube play in the editor's play mode.
- Set-up for AudioLink, LTCGI, VRC Light Volumes and VRSL.
- Listeners, hooks, link filters and an Udon Graph bridge for your own scripts.
- The demo scene, a neon-lit room high above a rainy city.
