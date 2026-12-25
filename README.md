# Clipdock

Windows에서 YouTube 링크 하나로 영상과 음성을 최고 품질로 받아 한 파일로 저장합니다. 다운로드가 허용된 영상에만 사용하세요.

**[Windows x64 실행 파일 다운로드](https://github.com/ImGdevel/Clipdock/releases/latest/download/Clipdock.exe)** · [릴리스 및 체크섬](https://github.com/ImGdevel/Clipdock/releases/latest)

![Clipdock 다운로드 화면](docs/clipdock.png)

## 실행 환경

Windows 10 또는 11 x64와 .NET Framework 4.8이 필요합니다. yt-dlp는 앱에 포함되어 있습니다. FFmpeg와 FFprobe, 최신 Node.js 또는 Deno는 별도 설치가 필요합니다. 이미 설치되어 있고 PATH에서 찾을 수 있으면 곧바로 실행하세요.

필요한 도구가 없다면 PowerShell에서 아래 명령으로 설치한 뒤 앱을 다시 여세요.

```powershell
winget install --id Gyan.FFmpeg -e
winget install --id DenoLand.Deno -e
```

## 사용법

1. Clipdock.exe를 열고 YouTube 영상 링크를 붙여넣습니다.
2. Enter 키 또는 ‘최고 화질로 다운로드’를 누릅니다.
3. 완료 후 ‘파일 보기’를 누르면 탐색기에서 파일을 선택해 보여 줍니다.

기본 저장 위치는 Windows 다운로드 폴더입니다. ‘변경’으로 선택한 폴더는 다음 실행에도 유지합니다. 같은 이름의 파일이 있으면 번호를 붙입니다. 긴 영상은 저장할 공간을 충분히 확보하세요. 병합하는 동안 원본 트랙과 최종 파일을 동시에 보관합니다.

## 동작과 제한

- 일반 영상과 Shorts, 공유 링크, 종료된 라이브 영상 링크를 지원합니다. 재생목록 정보는 제외합니다.
- 현재 접근할 수 있는 형식 중 해상도와 프레임률을 우선해 고릅니다. 별도 음성 트랙을 받아 FFmpeg로 합칩니다. 별도 트랙을 구할 수 없으면 음성이 포함된 형식을 사용합니다. 진행률은 영상과 음성 각각에 대해 표시합니다.
- 형식에 따라 MP4, WebM, MKV 등으로 저장될 수 있습니다. YouTube에 올리기 전 파일의 품질을 복원하지는 않습니다.
- 진행 중인 방송, 로그인이나 별도 권한이 필요한 영상은 지원하지 않습니다. 브라우저 쿠키를 가져오지 않습니다.
- %LOCALAPPDATA%\Clipdock에 마지막 저장 위치와 내장한 yt-dlp 실행 파일의 검증된 사본을 둡니다. 앱에 자동 업데이트 기능은 없습니다. YouTube가 변경되면 엔진을 갱신해야 할 수 있습니다.

## 소스에서 빌드

Windows PowerShell에서 소스 폴더로 이동한 뒤 아래 명령으로 빌드합니다.

```powershell
.\Build.ps1
```

빌드 스크립트는 공식 GitHub 릴리스에서 yt-dlp.exe를 받아 SHA-256을 확인한 다음 .NET Framework C# 컴파일러로 Clipdock.exe를 만듭니다. 버전을 변경하려면 공식 배포판의 체크섬을 확인해 Build.ps1의 버전과 해시, Engine.cs의 Hash 값을 함께 바꾸세요.

## 외부 구성 요소

Clipdock contains an unmodified standalone yt-dlp.exe 2026.12.12, executed as a separate process. The bundled executable includes GPLv3+ components. See COPYING.GPLv3 and the upstream licensing and source links below. FFmpeg, Node.js and Deno are external programs and are not bundled.

- [yt-dlp release and source archive](https://github.com/yt-dlp/yt-dlp/releases/tag/2026.12.12)
- [Corresponding source, build scripts and dependencies](https://github.com/yt-dlp/yt-dlp/tree/2026.12.12)
- [Licensing](https://github.com/yt-dlp/yt-dlp/blob/2026.12.12/README.md#licensing)
- [FFmpeg](https://ffmpeg.org/)
- [Node.js](https://nodejs.org/)
- [Deno](https://deno.com/)
