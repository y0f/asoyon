# Changelog

All notable changes to this package are listed here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the versions follow [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- A video player that keeps everyone in a world in sync, with controls for desktop, VR and phones in 19 languages.
- Four colour themes or your own colours, and a dark and a light one that each viewer can choose.
- Playlists, a shared queue, history, repeat, shuffle, A-B loop and playback speed.
- Search in long playlists, **Play next** in the queue, and keys for 10 seconds back and ahead in VR and on phones.
- The title of a link, looked up while it waits in the queue or plays.
- Unity and AVPro backends, with a second link per video for Quest and phones.
- Subtitles from `.srt` and `.vtt` files or from a link.
- A lock, and a permission level for every action.
- Several screens and speakers, 3D and 360 video, and a shared video texture.
- Less shimmer on small, distant and slanted screens, and smooth edges next to the black bars.
- The playlist editor, with imports from YouTube and from files.
- Areas for worlds with several rooms: viewers outside do not load the video.
- A video that failed for one viewer is tried again about once a minute while the others watch.
- Set-up for AudioLink, LTCGI, VRC Light Volumes and VRSL.
- Listeners, hooks, link filters and an Udon Graph bridge for your own scripts.
- A check of the scene before every build, and page links such as YouTube in the editor's play mode.
- The demo scene, a neon-lit room high above a rainy city.
