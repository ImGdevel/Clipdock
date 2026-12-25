# Clipdock

Windows, macOS, Linux에서 YouTube 영상 정보를 확인하고 원하는 형식과 화질로 저장하는 데스크톱 앱입니다. 기존 영상 파일의 기술 정보는 인터넷 연결 없이 조회할 수 있습니다.

**[최신 릴리스](https://github.com/ImGdevel/Clipdock/releases/latest)**  ·  [자동 빌드](https://github.com/ImGdevel/Clipdock/actions/workflows/release.yml)  ·  [MIT 라이선스](LICENSE)

## 내 컴퓨터에 맞는 파일

| 컴퓨터 | Intel / AMD 64비트 | ARM64 |
|---|---|---|
| Windows | [Clipdock.exe](https://github.com/ImGdevel/Clipdock/releases/latest/download/Clipdock.exe) | [Windows ARM64](https://github.com/ImGdevel/Clipdock/releases/latest/download/Clipdock-win-arm64.exe) |
| macOS | [Intel Mac](https://github.com/ImGdevel/Clipdock/releases/latest/download/Clipdock-osx-x64.zip) | [Apple Silicon](https://github.com/ImGdevel/Clipdock/releases/latest/download/Clipdock-osx-arm64.zip) |
| Linux | [Linux x64](https://github.com/ImGdevel/Clipdock/releases/latest/download/Clipdock-linux-x64.tar.gz) | [Linux ARM64](https://github.com/ImGdevel/Clipdock/releases/latest/download/Clipdock-linux-arm64.tar.gz) |

Windows에서는 실행 파일을 열고, macOS와 Linux에서는 압축을 푼 뒤 Clipdock을 실행하세요. .NET 런타임이 포함되어 있습니다. Linux는 glibc, X11 또는 XWayland, 한글 글꼴이 필요합니다. 배포 파일에 공인 Windows 서명 또는 Apple Developer ID 서명·공증이 없어 보안 경고가 표시되거나 실행이 제한될 수 있습니다. 릴리스에서 SHA256SUMS.txt를 확인하세요.

## 설치

FFmpeg와 FFprobe, 최신 Node.js 또는 Deno가 필요합니다. 이미 PATH에서 찾을 수 있다면 건너뛰세요.

- Windows PowerShell에서 `winget install Gyan.FFmpeg`와 `winget install DenoLand.Deno`를 실행합니다.
- macOS에서 Homebrew를 사용한다면 `brew install ffmpeg deno`를 실행합니다.
- Linux에서는 배포판에 맞는 FFmpeg와 [Deno](https://deno.com/)를 설치합니다.

앱을 다시 열고 링크를 입력하세요. 최초 조회 시 GitHub에서 공식 yt-dlp 2026.12.12를 받아 SHA-256을 검증합니다. 일치하는 기존 사본이 있다면 재사용합니다.

## 사용법

1. 일반 영상, Shorts 또는 공유 링크를 붙여넣고 **다운로드**를 누르세요. 재생목록 링크에 영상 ID가 있으면 해당 영상만 처리합니다.
2. 화질은 링크 옆에서 고릅니다. 기본값은 최고 화질입니다. 링크를 확인하면 실제로 제공되는 화질만 표시하고, 고른 화질이 없으면 그보다 낮은 화질 중 가장 좋은 것을 선택합니다. 제목, 채널, 썸네일과 예상 용량은 버튼 아래에 나타납니다.
3. 저장 위치와 파일 형식은 오른쪽 위 **⋯** 메뉴에서 바꾸며 다음 실행에도 유지됩니다. 기본 형식은 **MP4**입니다. H.264 호환성이 필요하면 **MP4 (H.264)**를 선택하세요. WebM, MKV, 자동도 지원합니다. 영상과 음성을 재인코딩하지 않으므로 형식에 따라 제공 화질이 달라집니다. 기존 파일과 이름이 겹치면 번호를 붙입니다.
4. 일부만 필요하면 링크 확인 후 나타나는 **구간**에 `1:23`처럼 시작과 끝을 입력하세요. 한쪽을 비우면 처음부터 또는 끝까지 받습니다. 해당 구간만 내려받으며, MP4가 가장 정확합니다. WebM과 MKV는 앞부분이 몇 초 더 포함될 수 있습니다. **회전**은 재인코딩 없이 재생 방향만 기록하므로, 회전 정보를 무시하는 일부 재생기에서는 원래 방향으로 보일 수 있습니다.
5. 완료 후 **영상 정보**에서 실제 파일의 해상도, FPS, 코덱, 비트레이트, 색상, 크기를 확인하세요. **⋯** 메뉴의 **파일 정보 열기**로 기존 영상도 검사할 수 있습니다. 이전 버전 파일은 파일명에 남은 영상 ID로 원본 링크를 추정합니다. 채널 정보가 없다면 **YouTube 정보 조회**를 누르세요.
6. **⋯** 메뉴의 **다운로드 기록**에는 최근 100건의 경로와 출처 정보가 이 기기에만 보관됩니다. 기록 삭제는 동영상 파일이나 내장된 메타데이터를 지우지 않습니다.

## 권한과 개인정보

[YouTube 서비스 약관](https://www.youtube.com/t/terms)은 자동 접근과 다운로드를 제한합니다. 서비스와 해당 권리자로부터 필요한 허가를 받은 범위에서만 사용하세요. Clipdock의 라이선스는 콘텐츠의 소유권이나 이용 허가를 제공하지 않습니다. 로그인, 멤버십, 진행 중인 라이브 방송은 지원하지 않습니다.

유효한 링크 입력 시 YouTube와 썸네일 서버에 조회가 전송됩니다. 브라우저 쿠키를 읽지 않습니다. 새 파일에는 컨테이너가 지원하는 범위에서 제목, 채널, 설명, 원본 주소 등 출처 태그를 기록합니다. 다운로드한 파일을 공유할 경우 이 정보가 포함될 수 있습니다. 설정과 기록, 엔진 사본은 OS의 로컬 응용 프로그램 데이터 아래 Clipdock 폴더에 저장합니다.

## 빌드 및 배포

.NET 10 SDK 이상에서 `dotnet restore --locked-mode`, `dotnet run`으로 실행합니다. 단일 파일은 `dotnet publish -c Release -r win-x64 --self-contained true`처럼 대상 RID를 지정합니다. 빌드한 앱의 `--self-test`는 외부 영상에 접속하지 않고 URL, 화질 선택, 라이선스 리소스, 화면 구성을 검사합니다.

[GitHub Actions](.github/workflows/release.yml)는 main 푸시와 PR에서 6개 환경을 병렬로 검증합니다. 프로젝트 버전과 일치하는 v로 시작하는 태그를 푸시하면 모든 테스트가 성공한 후에만 릴리스와 SHA-256 목록을 만듭니다.

## 라이선스

Copyright (c) 2026 Clipdock contributors

Clipdock 자체 코드는 v1.1.0부터 [MIT](LICENSE)입니다. [외부 구성 요소 고지](NOTICE.md) 및 [개별 라이선스](docs/licenses)를 참조하세요. yt-dlp와 FFmpeg, Node.js, Deno는 독립된 외부 프로그램입니다. 이전 버전 v1.0.0의 내장 yt-dlp 실행 파일에는 [당시 배포본](https://github.com/yt-dlp/yt-dlp/releases/tag/2026.12.12)의 GPLv3+ 조건이 적용됩니다.
