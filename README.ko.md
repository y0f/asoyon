<p align="center">
  <img src=".github/logo.svg" width="176" alt="asoyon">
</p>

<h1 align="center">asoyon</h1>

<p align="center">스스로 복구하는 VRChat 월드용 동기화 비디오 플레이어.<br>YouTube, Twitch, 라이브 방송, 재생목록, 공유 대기열, 자막을 PC, Quest, 휴대폰에서 지원합니다.</p>

<p align="center">
  <a href="README.md">English</a> | <a href="README.ja.md">日本語</a> | 한국어 | <a href="README.zh-CN.md">简体中文</a> | <a href="README.es.md">Español</a>
</p>

<p align="center">
  <a href="#설치">설치</a> · <a href="docs/getting-started.md">시작하기</a> · <a href="https://y0f.github.io/asoyon/">웹사이트</a>
</p>

<p align="center">
  <img src=".github/demo.jpg" width="800" alt="asoyon 데모 씬: 비 내리는 도시 위 네온 조명의 방과 스크린, 플레이어 조작 패널">
</p>

## 주요 기능

- 동영상과 라이브 방송을 재생하고, 모두가 같은 장면을 보도록 맞춥니다.
- 에디터에서 만드는 재생목록, 함께 쓰는 대기열, 재생 기록, 반복, 셔플, A-B 구간 반복, 재생 속도 조절.
- 여러 개의 스크린, 3D 및 360도 동영상, 다른 셰이더에서도 쓸 수 있는 공유 비디오 텍스처.
- 데스크톱, VR, 휴대폰에 각각 맞춘 조작 패널을 19개 언어로 제공합니다. 검수가 끝난 언어는 영어뿐입니다. 나머지는 초안이며, 보는 사람이 설정에서 고를 수 있습니다.
- 빌드할 때마다 먼저 씬을 검사합니다. 오류가 있으면 빌드가 중단됩니다. 메시지마다 코드가 있고, [코드 목록](docs/codes.md)에 설명이 있습니다.
- 가져와서 바로 고쳐 쓸 수 있는 데모 룸이 들어 있습니다.

## asoyon의 장점

- **재생이 끊기지 않습니다.** 시간을 관리하던 사람이 나가도 다른 사람이 이어받습니다. 한 사람에게만 불러오기가 실패한 동영상은 다른 사람들이 보는 동안 자동으로 다시 불러옵니다.
- **누구나 볼 수 있습니다.** Quest와 휴대폰을 위한 동영상별 두 번째 링크, 데스크톱·VR·휴대폰 각각의 조작 패널, 보는 사람이 고르는 언어의 자막. [자막](docs/subtitles.md)
- **방문자보다 먼저 문제를 찾습니다.** 빌드할 때마다 씬을 검사하고, 많은 경우 버튼 하나로 고칠 수 있습니다. [메시지 목록](docs/codes.md)
- **큰 월드에도 맞습니다.** 방 밖에 있는 사람은 동영상을 불러오지 않습니다. 수천 곡의 재생목록을 검색할 수 있고, 24개 동작마다 권한 수준이 있습니다. [권한](docs/permissions.md)
- **테스트를 거쳤습니다.** 3,900개가 넘는 자동 테스트가 있으며, 그중 다수는 지연, 중간 입장, 퇴장이 있는 방을 재현해 실행합니다.

## 테마

인스펙터에서 네 가지 테마 중 하나를 고르거나 원하는 색 세 가지를 정할 수 있습니다. 보는 사람도 설정에서 어둡게 또는 밝게 바꿀 수 있습니다.

<p align="center">
  <img src=".github/controls.png" width="800" alt="네 가지 테마와 휴대폰의 조작 패널">
</p>

## 요구 사항

- Unity 2022.3
- VRChat SDK - Worlds 3.10.7 이상의 3.10 버전

## 설치

**VRChat Creator Companion(VCC)으로 설치**

가장 빠른 방법: [웹사이트](https://y0f.github.io/asoyon/#install)에서 **Add to Creator Companion**을 누릅니다. 직접 추가하려면:

1. **Settings > Packages > Add Repository**를 열고 `https://y0f.github.io/asoyon/index.json`을 입력합니다.
2. **Manage Project**에서 월드 프로젝트를 열고 **asoyon**을 추가합니다.

**직접 설치**

1. [릴리스](https://github.com/y0f/asoyon/releases)에서 `io.github.y0f.asoyon-<version>.zip`을 내려받습니다.
2. 프로젝트의 `Packages/io.github.y0f.asoyon`에 압축을 풉니다. `package.json`이 이 폴더 바로 아래에 있어야 합니다.

## 첫 동영상 재생하기

1. **GameObject > asoyon > Video Player**를 선택합니다. 씬 뷰 앞쪽에 플레이어가 생깁니다.
2. 인스펙터의 **Playback** 탭에서 **Start with**를 **Default Url**로 바꾸고, **Video link**에 `.mp4` 파일 링크를 붙여넣습니다.
3. Play를 누릅니다.

Unity 에디터에서는 라이브 방송이 재생되지 않습니다. YouTube 링크는 VRChat 클라이언트가 설치하는 `yt-dlp`로 재생되므로, 이 컴퓨터에서 클라이언트를 한 번 실행해 두세요.

같은 메뉴에 재생목록 포함, 방송용, 스크린 3개, 모바일 월드용, 들고 다니는 스크린 프리셋도 있습니다. 다음 단계는 [시작하기](docs/getting-started.md)에서 이어집니다.

## 외부 에셋 연동

**Tools > asoyon > Set Up Integrations**로 다음 에셋과 플레이어를 연결합니다.

[AudioLink](https://github.com/llealloo/audiolink) · [LTCGI](https://github.com/PiMaker/ltcgi) · [VRC Light Volumes](https://github.com/REDSIM/VRCLightVolumes) · [VRSL](https://github.com/AcChosen/VR-Stage-Lighting)

직접 만든 UdonSharp 스크립트나 Udon Graph로 플레이어를 조작하거나 플레이어의 상태에 반응하게 할 수도 있습니다. [스크립팅](docs/scripting.md)을 참고하세요.

## Quest와 휴대폰

- 링크는 `https://`로 시작해야 합니다. Android와 iOS에서는 `http://` 링크가 재생되지 않습니다.
- YouTube, Twitch, Vimeo, VRCDN 등 VRChat이 정해 둔 사이트의 동영상은 누구에게나 재생됩니다. 그 밖의 사이트는 보는 사람이 각자 사용하는 기기의 VRChat 설정에서 **Allow Untrusted URLs**(신뢰할 수 없는 URL 허용)를 켜야 합니다. Public과 Group Public 인스턴스에서는 월드의 허용 도메인 목록에도 그 사이트가 있어야 하며, 이 목록은 vrchat.com에서 수정합니다.
- Quest와 휴대폰의 최대 해상도는 기본값이 720p입니다. **Playback** 탭에서 바꿀 수 있고, 보는 사람도 각자 바꿀 수 있습니다.
- Quest와 휴대폰에서 더 가벼운 파일을 재생하려면 재생목록의 동영상에 **Mobile link**를 지정하세요.

## 문서(영어)

[시작하기](docs/getting-started.md) · [재생목록](docs/playlists.md) · [권한](docs/permissions.md) · [스크린과 스피커](docs/screens-and-speakers.md) · [자막](docs/subtitles.md) · [외부 에셋 연동](docs/integrations.md) · [스크립팅](docs/scripting.md) · [문제 해결](docs/troubleshooting.md)

## 도움말과 기여

먼저 [문제 해결](docs/troubleshooting.md) 문서를 읽어 보세요. 그래도 해결되지 않으면 [이슈](https://github.com/y0f/asoyon/issues)를 열고 asoyon과 VRChat SDK 버전, 기기, 재생되지 않는 링크, 로그에서 `[asoyon]`이 들어 있는 줄을 적어 주세요.

풀 리퀘스트를 환영합니다. 큰 변경이라면 먼저 이슈를 열어 주세요. 번역 수정은 첫 기여로 좋습니다. 텍스트는 `Packages/io.github.y0f.asoyon/Runtime/Localization`에 언어별 폴더로 들어 있습니다.

## 라이선스

[MPL-2.0](LICENSE). asoyon은 어떤 월드에서든 쓸 수 있습니다. 비공개 월드나 유료 월드도 괜찮습니다. asoyon 파일을 고친 내용은 공개해야 하고, 제작자 이름이 들어간 표기는 그대로 두어야 합니다.

<p align="center">제작: <a href="https://github.com/y0f">y0f</a> (jonathan)</p>
