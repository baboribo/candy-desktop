# Candy

Candy는 osu!framework로 만든 Windows용 비공식 YouTube Music 플레이어입니다. 탐색 화면, 대기열, 개인 플레이리스트, 재생 바와 동기화 가사는 Candy 창에서 조작합니다. 검색한 온라인 곡은 메인 창 하단에 내장된 YouTube Music 플레이어에서 재생되며, Candy의 재생 바에서 조작합니다.

**[Windows x64 다운로드](https://github.com/baboribo/candy-desktop/releases/latest/download/Candy-win-x64.zip)** · [릴리즈 노트](https://github.com/baboribo/candy-desktop/releases/latest)

![Candy의 곡 선택 화면. 왼쪽에 선택한 곡의 커버와 재생 버튼, 오른쪽에 곡 목록, 아래에 현재 재생 중인 곡이 있습니다.](docs/song-select.webp)

곡 선택 화면은 osu!lazer의 툴바, 곡 패널과 제목 웨지를 사용합니다. 하단의 재생 카드는 lazer의 Now Playing 플레이어이며, 오른쪽 목록 버튼을 누르면 현재 대기열이 펼쳐집니다. 빈 커버 영역을 길게 누르면 곡 정보와 목록이 물러나 앨범 아트를 볼 수 있습니다. 원본 클래스와 Candy 곡 데이터가 연결되는 위치는 설계 노트에 정리했습니다. [UI 설계 노트](https://github.com/baboribo/candy-desktop/blob/main/docs/lazer-design.md)

## Windows에서 실행

1. Windows 10 또는 11 x64에서 `Candy-win-x64.zip` 전체를 압축 해제합니다.
2. `Candy` 폴더 안의 `Candy.exe`를 실행합니다. .NET 10 런타임은 배포본에 포함돼 있습니다.
3. **곡 선택** 화면에서 클릭이나 위·아래 방향키로 곡을 살펴봅니다. 선택한 곡을 한 번 더 클릭하거나 Enter를 누르면 재생합니다. 곡 옆 ▶ 버튼으로 바로 들을 수도 있습니다.
4. 온라인 곡을 선택하면 하단 왼쪽에 공식 미디어 화면이 나타납니다. Candy의 재생 바에서 일시 정지, 탐색, 볼륨과 다음 곡을 조작합니다. 서비스가 동의나 직접 재생을 요청하면 하단 펼치기 버튼으로 같은 창에서 진행합니다.
5. 오른쪽 위 **로그인** 또는 `Ctrl+Shift+A`로 계정 화면을 엽니다. **Google 로그인**을 누르면 Candy 안에서 Google이 계정을 확인합니다. 로그인 후 **내 계정 → 좋아요 표시한 음악**에서 곡을 골라 재생합니다. Google이 해당 환경의 로그인을 제한하면 계정 화면에 안내가 표시됩니다.

온라인 재생에는 Microsoft Edge WebView2 Evergreen Runtime이 필요합니다. Windows에 런타임이 없으면 Microsoft 설치 프로그램을 실행한 뒤 곡을 다시 선택하세요. Google이 제공하는 콘텐츠와 재생 권한은 접속 국가, 계정, 이용권에 따라 달라집니다. [Microsoft 온라인 설치 프로그램](https://go.microsoft.com/fwlink/p/?LinkId=2124703) · [오프라인 설치 프로그램 x64](https://go.microsoft.com/fwlink/?LinkId=2124701)

## 듣기와 보관함

| 원하는 작업 | 조작 |
| --- | --- |
| 곡 찾기 | `Ctrl+K`로 검색을 열고 곡·아티스트를 입력한 뒤 Enter를 누릅니다. 동영상 공유 링크도 붙여넣을 수 있습니다. |
| 온라인 재생목록이나 앨범 듣기 | 공개 YouTube Music 재생목록·앨범 링크를 검색란에 붙여넣습니다. 재생 가능한 곡을 앞에서부터 최대 200곡까지 읽고, 선택한 곡 다음부터 원래 순서대로 대기열에 넣습니다. |
| 현재 곡 조작 | 하단의 재생 버튼 또는 Space를 누릅니다. 진행 막대를 클릭하거나 드래그해 이동합니다. `Ctrl+←`와 `Ctrl+→`로 이전·다음 곡으로 이동합니다. 텍스트 입력 중에는 Space로 띄어쓰기를 합니다. |
| 이어서 듣기 | 곡 옆의 + 버튼으로 대기열 끝에 추가합니다. 대기열에서 원하는 행의 ▶를 눌러 그 지점부터 듣거나 × 버튼으로 제외할 수 있습니다. |
| 셔플·반복 | 재생 카드의 셔플 버튼으로 남은 대기열을 섞습니다. 하단의 반복 버튼은 현재 곡을 반복합니다. |
| 곡 보관 | 하트로 이 PC의 좋아요에 보관합니다. 곡을 우클릭하고 **플레이리스트에 추가**를 선택하면 듣던 곡을 계속 들으면서 목록을 만들거나 기존 목록을 고를 수 있습니다. |
| 내 플레이리스트 편집 | 상단 **플레이리스트**에서 이름을 바꾸거나 곡 순서를 조절합니다. **현재 곡 담기**와 **대기열 담기**로 듣고 있는 선곡을 보관할 수 있습니다. |
| 가사 보기 | 하단 마이크 아이콘을 누릅니다. Candy 가사가 있는 곡은 원문, 등록된 발음·번역, 가수 정보를 보여 줍니다. 타이밍이 있는 줄을 클릭하면 해당 시점으로 이동합니다. |
| 탐색 화면 이동 | 상단 화살표 또는 `Alt+←`, `Alt+→`를 사용합니다. |
| 네트워크 없이 듣기 | **Candy 오리지널**의 **믹스 재생**에는 Candy Sound System의 오리지널 연주곡 4곡이 들어 있습니다. |

좋아요, 최근 재생, 개인 플레이리스트, 대기열, 볼륨과 재생 위치는 이 PC의 Candy 저장소에 남습니다. 일반 Windows 설치의 기본 위치는 `%APPDATA%\Candy`입니다. YouTube Music 계정의 좋아요는 서버에서 최대 200곡까지 읽습니다. 로그아웃하면 계정에서 가져온 좋아요 목록을 비웁니다. 그 목록에서 이미 재생하거나 대기열에 넣은 곡은 이 PC의 재생 기록과 대기열에 남습니다. 로그인 정보는 Candy 전용 WebView2 프로필에서 Google이 관리합니다.

## Candy 가사 서버

배포본의 `candy-server.json`에는 Candy 프로젝트 URL과 앱에 배포하는 Supabase publishable 키가 들어 있습니다. 플레이어는 `POST /functions/v1/lyrics-song`에 영상 ID를 보내 현재 가사판을 조회합니다. 서버가 보낸 판 번호와 format 3 문서, 원곡과 다른 영상의 시간 매핑을 사용합니다. 서버에 가사가 없는 곡에는 조회 결과를 안내합니다. 가사 관리는 기존 Candy 관리 사이트에서 담당합니다.

참조 곡은 **곡 선택 → YouTube Music 추천곡**의 **Big Trickcal · 코드**입니다. 재생한 뒤 마이크 아이콘을 누르면 운영 서버의 가사를 볼 수 있습니다. [참조 곡](https://music.youtube.com/watch?v=RgOQ-ArGc9s) · [Candy 서버](https://github.com/baboribo/candy-server) · [Candy 관리 사이트](https://github.com/baboribo/candy-admin) · [Candy Android](https://github.com/baboribo/music-prototype-android)

## 소스 빌드

.NET 10 SDK와 PowerShell이 있는 환경에서 아래 명령을 실행합니다. Windows용 자체 포함 배포본을 `dist/Candy-win-x64.zip`에 만듭니다. 소스를 IDE에서 열 때는 `Candy.slnx`를 선택합니다.

```powershell
.\build.ps1
```

가사 연결은 다음 명령으로 재검증할 수 있습니다. 공개 키 설정을 읽어 실제 곡의 판 번호, 줄 수와 시간 정보의 유효성을 확인합니다.

```powershell
.\verify-lyrics.ps1
```

| 프로젝트 | 역할 |
| --- | --- |
| Candy.Desktop | osu!framework UI, BASS 기반 내장 음원 재생, 로컬 보관함, 동기화 가사 |
| Candy.Online | YouTube Music 검색·앨범·재생목록 조회, 메인 창과 재생 엔진 사이의 사용자 전용 named pipe |
| Candy.Web | Candy 창에 내장된 Microsoft WebView2 미디어·계정 화면, 재생 상태와 제어 전달 |

## 구현과 검증

2026년 12월 4일 기준으로 osu!framework 2026.1203.0, Microsoft.Web.WebView2 1.0.4370.26을 사용했습니다. 프레임워크가 가져오는 이미지 디코더는 보안 수정판 ImageSharp 3.2.1로 고정했습니다. 일부 간접 의존성은 최신 프레임워크 배포본에서도 오래된 버전을 사용합니다. 목록과 유지보수 확인 결과, BASS를 포함한 재배포 조건은 `THIRD-PARTY-NOTICES.md`와 `licenses`에 들어 있습니다. [osu!framework](https://github.com/ppy/osu-framework) · [WebView2 릴리스](https://learn.microsoft.com/microsoft-edge/webview2/release-notes/)

Windows CI는 소스에서 자체 포함 ZIP을 만든 뒤 압축을 풀고 Candy.exe를 실행합니다. Candy 창의 네이티브 검색으로 참조 곡을 선택하고, 계정 화면의 열기·닫기, 하위 창의 소속과 위치, 내장곡 재생을 검사합니다. WebView2에서는 테스트 미디어의 시간 증가·일시 정지·탐색·재개를 검사합니다. 실제 YouTube Music 참조 곡의 스트리밍 결과와 Google 로그인 페이지의 도달 단계는 검증 로그에 따로 기록합니다. [Windows 검증 기록](https://github.com/baboribo/candy-desktop/actions/workflows/windows.yml)

실제 YouTube Music 검색과 공개 앨범 12곡, 재생목록 55곡 및 200곡 가져오기를 검증했습니다. Candy 운영 서버에서 참조 곡의 12판을 받아 원문과 번역을 표시했고, 시간표가 있는 가사 줄을 누르면 플레이어 위치가 해당 시점으로 이동하는 것을 확인했습니다.
