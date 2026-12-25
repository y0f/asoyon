<p align="center">
  <img src=".github/logo.svg" width="176" alt="asoyon">
</p>

<h1 align="center">asoyon</h1>

<p align="center">适用于 VRChat 世界、能自行恢复的同步视频播放器。<br>支持 YouTube、Twitch、直播、播放列表、共享队列和字幕，可在 PC、Quest 和手机上使用。</p>

<p align="center">
  <a href="README.md">English</a> | <a href="README.ja.md">日本語</a> | <a href="README.ko.md">한국어</a> | 简体中文 | <a href="README.es.md">Español</a>
</p>

<p align="center">
  <a href="#安装">安装</a> · <a href="docs/getting-started.md">入门</a> · <a href="https://y0f.github.io/asoyon/">网站</a>
</p>

<p align="center">
  <img src=".github/demo.jpg" width="800" alt="asoyon 演示场景：雨夜城市高处的霓虹房间，带有屏幕和播放器控制面板">
</p>

## 功能

- 播放视频和直播，并让所有人的进度保持一致。
- 在编辑器中制作的播放列表、共享队列、历史记录、循环、随机播放、A-B 循环和播放速度调节。
- 多屏幕、3D 和 360 度视频，以及可供其他着色器使用的共享视频纹理。
- 桌面、VR 和手机各有专用的控制面板，提供 19 种语言。目前只有英语经过校对，其他语言都是草稿，观众可以在设置中选用。
- 每次构建前自动检查场景。有错误时构建会中止。每条消息都有编号，[编号列表](docs/codes.md)中有对应的说明。
- 附带一个演示房间，导入后可以直接在上面搭建。

## 为什么选择 asoyon？

- **播放不中断。** 负责计时的人离开后，会由其他人接手。某位观众加载失败的视频会在其他人观看时自动重新加载。
- **人人都能看。** 每个视频可为 Quest 和手机另设链接，桌面、VR 和手机各有自己的控制面板，字幕语言由每位观众自己选择。[字幕](docs/subtitles.md)
- **比访客先发现问题。** 每次构建前都会检查场景，很多问题可以一键修复。[消息列表](docs/codes.md)
- **适合大型世界。** 房间外的观众不加载视频，数千首曲目的播放列表可以搜索，24 项操作各有自己的权限等级。[权限](docs/permissions.md)
- **经过测试。** 有 3,900 多项自动测试，其中许多在模拟的房间里进行，包含延迟、中途加入和离开的人。

## 主题

可以在检查器中选择四种主题之一，或自定三种颜色。每位观众都能在设置中切换深色或浅色。

<p align="center">
  <img src=".github/controls.png" width="800" alt="四种主题以及手机上的控制面板">
</p>

## 环境要求

- Unity 2022.3
- VRChat SDK - Worlds 3.10.7 或更高的 3.10 版本

## 安装

**使用 VRChat Creator Companion（VCC）**

最快的方法：在[网站](https://y0f.github.io/asoyon/#install)上点击 **Add to Creator Companion**。手动添加：

1. 打开 **Settings > Packages > Add Repository**，输入 `https://y0f.github.io/asoyon/index.json`。
2. 在 **Manage Project** 中打开你的世界项目，添加 **asoyon**。

**手动安装**

1. 从 [Releases](https://github.com/y0f/asoyon/releases) 下载 `io.github.y0f.asoyon-<version>.zip`。
2. 解压到项目的 `Packages/io.github.y0f.asoyon` 文件夹，确保 `package.json` 直接位于该文件夹下。

## 播放第一个视频

1. 选择 **GameObject > asoyon > Video Player**，播放器会出现在场景视图的正前方。
2. 在检查器的 **Playback** 选项卡中，将 **Start with** 设为 **Default Url**，然后在 **Video link** 中粘贴一个 `.mp4` 文件的链接。
3. 按下 Play。

Unity 编辑器中无法播放直播。YouTube 链接在编辑器中靠 VRChat 客户端安装的 `yt-dlp` 播放，所以请先在这台电脑上启动一次客户端。

同一菜单中还有其他预设：带播放列表、直播用、三块屏幕、面向移动端的世界，以及可以拿着走的屏幕。后续步骤请看[入门](docs/getting-started.md)。

## 集成

**Tools > asoyon > Set Up Integrations** 可将播放器连接到：

[AudioLink](https://github.com/llealloo/audiolink) · [LTCGI](https://github.com/PiMaker/ltcgi) · [VRC Light Volumes](https://github.com/REDSIM/VRCLightVolumes) · [VRSL](https://github.com/AcChosen/VR-Stage-Lighting)

你自己的 UdonSharp 脚本和 Udon Graph 也可以控制播放器，并响应它的状态变化。详见[脚本](docs/scripting.md)。

## Quest 和手机

- 链接必须以 `https://` 开头，Android 和 iOS 不接受 `http://`。
- VRChat 有一份固定的网站名单，名单上的视频所有人都能加载，其中包括 YouTube、Twitch、Vimeo 和 VRCDN。对于其他网站，每位观众都要在自己所用设备的 VRChat 设置中开启 **Allow Untrusted URLs**（允许不受信任的 URL）。在 Public 和 Group Public 实例中，该网站还必须在你的世界的允许域名列表里，这个列表在 vrchat.com 上编辑。
- Quest 和手机的最高分辨率默认为 720p。你可以在 **Playback** 选项卡中修改，观众也可以自行调整。
- 如果想让 Quest 和手机播放更小的文件，可以为播放列表中的视频设置 **Mobile link**。

## 文档（英文）

[入门](docs/getting-started.md) · [播放列表](docs/playlists.md) · [权限](docs/permissions.md) · [屏幕和扬声器](docs/screens-and-speakers.md) · [字幕](docs/subtitles.md) · [集成](docs/integrations.md) · [脚本](docs/scripting.md) · [故障排除](docs/troubleshooting.md)

## 帮助与贡献

请先阅读[故障排除](docs/troubleshooting.md)。如果仍未解决，请提交 [issue](https://github.com/y0f/asoyon/issues)，并写明 asoyon 和 VRChat SDK 的版本、所用设备、无法播放的链接，以及日志中带有 `[asoyon]` 的行。

欢迎提交 Pull Request。如果改动较大，请先开 issue 讨论。修正翻译是很好的入手点：文本位于 `Packages/io.github.y0f.asoyon/Runtime/Localization`，每种语言一个文件夹。

## 许可证

[MPL-2.0](LICENSE)。asoyon 可以用在任何世界里，包括不公开或收费的世界。对 asoyon 文件的修改必须保持公开，带有作者姓名的声明必须保留。

<p align="center">作者：<a href="https://github.com/y0f">y0f</a> (jonathan)</p>
