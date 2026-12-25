<p align="center">
  <img src=".github/logo.svg" width="176" alt="asoyon">
</p>

<h1 align="center">asoyon</h1>

<p align="center">VRChat ワールド向けの、自動で復帰する同期ビデオプレイヤー。<br>YouTube、Twitch、ライブ配信、プレイリスト、共有キュー、字幕に対応し、PC、Quest、スマホで使えます。</p>

<p align="center">
  <a href="README.md">English</a> | 日本語 | <a href="README.ko.md">한국어</a> | <a href="README.zh-CN.md">简体中文</a> | <a href="README.es.md">Español</a>
</p>

<p align="center">
  <a href="#導入方法">導入方法</a> · <a href="docs/getting-started.md">はじめに</a> · <a href="https://y0f.github.io/asoyon/">ウェブサイト</a>
</p>

<p align="center">
  <img src=".github/demo.jpg" width="800" alt="asoyon のデモシーン：雨の街を見下ろすネオンの部屋と、スクリーンと操作パネル">
</p>

## できること

- 動画とライブ配信を再生し、全員の再生位置をそろえます。
- エディターで作るプレイリスト、みんなで使うキュー、履歴、リピート、シャッフル、A-B リピート、再生速度の変更。
- 複数スクリーン、3D 動画と 360 度動画、ほかのシェーダーから使える共有ビデオテクスチャ。
- デスクトップ、VR、スマホそれぞれに専用の操作パネルがあり、19 言語に対応しています。確認済みなのは英語だけです。ほかの言語は下書きで、見る人が設定から選べます。
- ビルドのたびにシーンを自動でチェックします。エラーがあるとビルドは止まります。メッセージにはコードが付き、[コード一覧](docs/codes.md)で説明しています。
- インポートしてそのまま作り込めるデモルームが付いています。

## asoyon の特長

- **再生が止まらない。** 時刻を管理している人が抜けても、ほかの人が引き継ぎます。ある人だけ読み込みに失敗した動画は、ほかの人が見ている間に自動で読み込み直します。
- **誰でも見られる。** Quest とスマホ用に動画ごとの別リンク、デスクトップ・VR・スマホそれぞれの操作パネル、見る人が選べる言語の字幕。[字幕](docs/subtitles.md)
- **来場者より先に問題に気づける。** ビルドのたびにシーンを確認し、多くの場合はボタンひとつで直せます。[メッセージ一覧](docs/codes.md)
- **大きなワールドにも対応。** 部屋の外にいる人は動画を読み込みません。数千曲のプレイリストを検索でき、24 の操作それぞれに権限レベルがあります。[権限](docs/permissions.md)
- **テスト済み。** 3,900 件を超える自動テストがあり、その多くは遅延、途中参加、退出のある部屋を再現して行います。

## テーマ

インスペクターで 4 種類のテーマから選ぶか、好きな 3 色を設定できます。見る人も設定でダークとライトを切り替えられます。

<p align="center">
  <img src=".github/controls.png" width="800" alt="4 種類のテーマとスマホでの操作パネル">
</p>

## 必要なもの

- Unity 2022.3
- VRChat SDK - Worlds 3.10.7 以降の 3.10 系

## 導入方法

**VRChat Creator Companion (VCC) を使う場合**

いちばん早い方法：[ウェブサイト](https://y0f.github.io/asoyon/#install)の **Add to Creator Companion** を押します。手動の場合：

1. **Settings > Packages > Add Repository** を開き、`https://y0f.github.io/asoyon/index.json` を入力します。
2. ワールドのプロジェクトを **Manage Project** で開き、**asoyon** を追加します。

**手動で入れる場合**

1. [リリース](https://github.com/y0f/asoyon/releases)から `io.github.y0f.asoyon-<version>.zip` をダウンロードします。
2. プロジェクトの `Packages/io.github.y0f.asoyon` に展開します。`package.json` がこのフォルダーの直下に来るようにしてください。

## 最初の動画を再生する

1. **GameObject > asoyon > Video Player** を選びます。シーンビューの正面にプレイヤーが置かれます。
2. インスペクターの **Playback** タブで **Start with** を **Default Url** にし、**Video link** に `.mp4` ファイルのリンクを貼り付けます。
3. Play を押します。

Unity エディターではライブ配信は再生できません。YouTube のリンクは、VRChat クライアントがインストールする `yt-dlp` を使って再生します。この PC で VRChat クライアントを一度起動しておいてください。

同じメニューには、プレイリスト付き、配信用、3 スクリーン、モバイル向けワールド用、持ち運べるスクリーンのプリセットもあります。続きは[はじめに](docs/getting-started.md)をどうぞ。

## 外部アセットとの連携

**Tools > asoyon > Set Up Integrations** で、次のアセットと接続できます。

[AudioLink](https://github.com/llealloo/audiolink) · [LTCGI](https://github.com/PiMaker/ltcgi) · [VRC Light Volumes](https://github.com/REDSIM/VRCLightVolumes) · [VRSL](https://github.com/AcChosen/VR-Stage-Lighting)

自作の UdonSharp スクリプトや Udon Graph からプレイヤーを操作したり、プレイヤーの動きに反応させたりすることもできます。[スクリプト](docs/scripting.md)をご覧ください。

## Quest とスマホ

- リンクは `https://` で始まるものを使ってください。Android と iOS では `http://` は再生できません。
- 誰でもそのまま読み込めるのは、YouTube、Twitch、Vimeo、VRCDN など、VRChat が決めたサイトの動画だけです。それ以外のサイトは、見る人がそれぞれ、使う端末の VRChat 設定で **Allow Untrusted URLs**（信頼されていない URL の許可）をオンにする必要があります。Public と Group Public のインスタンスでは、さらにワールドの許可ドメインにもそのサイトを登録しておく必要があります。登録は vrchat.com で行います。
- Quest とスマホの最大解像度は、初期設定では 720p です。**Playback** タブで変更でき、見る人も自分で変えられます。
- Quest とスマホで軽いファイルを再生させたいときは、プレイリストの動画に **Mobile link** を設定します。

## ドキュメント（英語）

[はじめに](docs/getting-started.md) · [プレイリスト](docs/playlists.md) · [権限](docs/permissions.md) · [スクリーンとスピーカー](docs/screens-and-speakers.md) · [字幕](docs/subtitles.md) · [外部アセットとの連携](docs/integrations.md) · [スクリプト](docs/scripting.md) · [トラブルシューティング](docs/troubleshooting.md)

## 困ったとき・開発への参加

まず[トラブルシューティング](docs/troubleshooting.md)をご覧ください。解決しない場合は [issue](https://github.com/y0f/asoyon/issues) を立て、asoyon と VRChat SDK のバージョン、端末、再生できないリンク、ログの `[asoyon]` を含む行を書いてください。

プルリクエストを歓迎します。大きな変更は、先に issue で相談してください。翻訳の修正は最初の一歩にぴったりです。テキストは `Packages/io.github.y0f.asoyon/Runtime/Localization` に、言語ごとのフォルダーで入っています。

## ライセンス

[MPL-2.0](LICENSE)。asoyon はどんなワールドでも使えます。非公開や有料のワールドでも構いません。asoyon のファイルに加えた変更は公開し、作者名の入った表記は残してください。

<p align="center">作者：<a href="https://github.com/y0f">y0f</a> (jonathan)</p>
