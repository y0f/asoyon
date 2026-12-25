<p align="center">
  <img src=".github/logo.svg" width="176" alt="asoyon">
</p>

<h1 align="center">asoyon</h1>

<p align="center">A synced video player for VRChat worlds that recovers by itself.<br>YouTube, Twitch, live streams, playlists, a shared queue and subtitles, on PC, Quest and phones.</p>

<p align="center">
  English | <a href="README.ja.md">日本語</a> | <a href="README.ko.md">한국어</a> | <a href="README.zh-CN.md">简体中文</a> | <a href="README.es.md">Español</a>
</p>

<p align="center">
  <a href="#install">Install</a> · <a href="docs/getting-started.md">Getting started</a> · <a href="https://y0f.github.io/asoyon/">Website</a>
</p>

<p align="center">
  <img src=".github/demo.jpg" width="800" alt="The asoyon demo scene: a neon-lit room high above a rainy city, with a screen and the player controls">
</p>

## What it does

- Plays videos and live streams in sync for everyone.
- Playlists made in the editor, a shared queue, a history, repeat, shuffle, A-B loop and playback speed.
- Several screens, 3D and 360 video, and a shared video texture for other shaders.
- Separate controls for desktop, VR and phones, in 19 languages. English is reviewed. The other languages are drafts that a viewer can choose in the settings.
- A check of your scene before every build. An error stops the build. Each message has a code, and the [list of codes](docs/codes.md) explains it.
- A demo room to import and build on.

## Why asoyon?

- **It keeps playing.** When the person who keeps the time leaves, someone else takes over. A video that fails for one viewer is tried again by itself while the others watch on.
- **Everyone can watch.** A second link per video for Quest and phones, separate controls for desktop, VR and phones, and subtitles in the language each viewer picks. [Subtitles](docs/subtitles.md)
- **You find mistakes before your visitors do.** Your scene is checked before every build, often with a button that fixes the problem. [Messages](docs/codes.md)
- **It fits large worlds.** Viewers outside a room load nothing, playlists of thousands of tracks can be searched, and each of 24 actions has its own permission level. [Permissions](docs/permissions.md)
- **It is tested.** More than 3,900 automated tests, many of them in a simulated room with lag, late joiners and people who leave.

## Themes

Choose one of four themes in the inspector, or set three colours of your own. Every viewer can switch to dark or light in the settings.

<p align="center">
  <img src=".github/controls.png" width="800" alt="The controls in the four themes, and on a phone">
</p>

## Requirements

- Unity 2022.3
- VRChat SDK - Worlds 3.10.7 or a later 3.10 version

## Install

**With the VRChat Creator Companion**

Fastest: press **Add to Creator Companion** on the [website](https://y0f.github.io/asoyon/#install). Or by hand:

1. Open **Settings > Packages > Add Repository** and enter `https://y0f.github.io/asoyon/index.json`.
2. Open your world project under **Manage Project** and add **asoyon**.

**By hand**

1. Download `io.github.y0f.asoyon-<version>.zip` from the [releases](https://github.com/y0f/asoyon/releases).
2. Unpack it into `Packages/io.github.y0f.asoyon` in your project, so that `package.json` lies directly in that folder.

## Your first video

1. Choose **GameObject > asoyon > Video Player**. The player appears in front of the scene view.
2. In the inspector, on the tab **Playback**, set **Start with** to **Default Url** and paste a **Video link** to an `.mp4` file.
3. Press Play.

Live streams do not play in the Unity editor. YouTube links play there with the `yt-dlp` that the VRChat client installs, so start the client once on this computer.

The menu also has presets with a playlist, for streams, with three screens, for mobile worlds and with a screen to carry around. [Getting started](docs/getting-started.md) goes on from here.

## Integrations

**Tools > asoyon > Set Up Integrations** connects the player to:

[AudioLink](https://github.com/llealloo/audiolink) · [LTCGI](https://github.com/PiMaker/ltcgi) · [VRC Light Volumes](https://github.com/REDSIM/VRCLightVolumes) · [VRSL](https://github.com/AcChosen/VR-Stage-Lighting)

Your own UdonSharp scripts and Udon Graphs can control the player and react to it. See [Scripting](docs/scripting.md).

## Quest and phones

- Links have to start with `https://`. Android and iOS refuse `http://`.
- VRChat loads videos from a fixed list of sites for everyone, among them YouTube, Twitch, Vimeo and VRCDN. For any other site each viewer has to turn on **Allow Untrusted URLs** in the VRChat settings, on that device. In Public and Group Public instances the site also has to be on the list of allowed domains of your world, which you edit on vrchat.com.
- The highest resolution on Quest and phones starts at 720p. You change it on the tab **Playback**, and each viewer can change it too.
- Give a video in a playlist a **Mobile link** if Quest and phones should play a lighter file.

## Documentation

[Getting started](docs/getting-started.md) · [Playlists](docs/playlists.md) · [Permissions](docs/permissions.md) · [Screens and speakers](docs/screens-and-speakers.md) · [Subtitles](docs/subtitles.md) · [Integrations](docs/integrations.md) · [Scripting](docs/scripting.md) · [Troubleshooting](docs/troubleshooting.md)

## Help and contributing

Read [Troubleshooting](docs/troubleshooting.md) first. If that does not help, open an [issue](https://github.com/y0f/asoyon/issues) with the version of asoyon and of the VRChat SDK, the device, the link that fails and the lines with `[asoyon]` from the log.

Pull requests are welcome. For a larger change, open an issue first. Corrections to a translation are a good start: the texts are in `Packages/io.github.y0f.asoyon/Runtime/Localization`, one folder per language.

## Licence

[MPL-2.0](LICENSE). Use asoyon in any world, also a closed or paid one. Changes to the files of asoyon stay open, and the notices that name the author stay in place.

<p align="center">Made by <a href="https://github.com/y0f">y0f</a> (jonathan)</p>
