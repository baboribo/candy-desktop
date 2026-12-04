# Candy의 osu!lazer UI 설계 노트

곡을 고르는 동안 다음 세 가지가 각각 어디에 있는지 알아볼 수 있어야 한다. 내가 **듣고 있는 곡**, 지금 **살펴보는 곡**, 다음에 **실행할 동작**이다. osu!lazer는 이 셋을 화면 스택, 선택 모델, 입력 피드백에 나누어 표현한다. 이 문서는 그 동작을 관련 소스와 연결하고 Windows 음악 플레이어에서의 선택을 설명한다.

기준은 `ppy/osu`의 커밋 `78282ec7ff692bc06498313a341cb7b300f349b6`이다. 게임 루트에서 시작해 `Screens/Select`의 곡 선택 화면, 공용 캐러셀, 오버레이, 음악 컨트롤러, 메뉴와 시각 테스트까지 연결해 살폈다. 아래 **소스에서 확인한 동작**은 이 버전에 해당하며, **Candy의 설계**는 이 클라이언트에 관한 판단이다. [검토한 소스 트리](https://github.com/ppy/osu/tree/78282ec7ff692bc06498313a341cb7b300f349b6)

## 화면을 바꿔도 재생은 계속된다

**소스에서 확인한 동작.** `OsuGame`은 `OsuScreenStack`, 로고 컨테이너, 화면 하단 제어를 같은 부모 아래 여러 자식으로 둔다. 푸터가 본문 위에 그려지는 순서도 코드로 지정한다. 스택 자체는 배경 스택을 시차 컨테이너 안에 두고, 화면이 바뀔 때 그 화면의 시차 계수를 읽는다. 푸터와 배경을 개별 화면의 수명과 독립적으로 유지할 수 있는 구조다. [게임의 화면과 푸터](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/OsuGame.cs#L1118-L1145) · [스택과 배경의 관계](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Screens/OsuScreenStack.cs#L26-L67)

**Candy의 설계.** 검색 결과에서 가사를 읽다가 뒤로 돌아와도 사용자가 기대하는 것은 같은 곡의 같은 진행 상태다. `CandyGame`이 `MusicSession`을 만들고 하단 재생 바와 각 화면에 같은 인스턴스를 건넨다. 따라서 탐색 기록의 이전/다음과 재생 대기열의 이전/다음은 서로 다른 명령이다. 새 본문은 탐색 방향 쪽 32 단위 거리에서 320ms 동안 들어오고, 이전 본문은 반대쪽 18 단위로 160ms 동안 물러난다. 떠나는 본문은 즉시 입력 대상에서 제외한다. 곡 선택 화면으로 돌아왔을 때에는 저장한 곡 ID, 행 위치와 스크롤 위치를 복원하면서 하단 바는 같은 세션의 현재 시각을 계속 표시한다. [CandyGame](../Candy.Desktop/CandyGame.cs) · [MusicSession](../Candy.Desktop/Logic/MusicSession.cs)

**복귀할 때의 예외.** osu!lazer의 곡 선택 화면은 다시 열릴 때 메타데이터를 갱신한다. 해당 화면이 전역 음악을 제어하는 구성이라면 트랙 보정을 초기화하고 재생도 요청한다. 솔로 플레이에서는 선택된 곡으로 별도의 플레이어 로더를 스택에 올리므로 복귀 시 청취 문맥을 다시 만드는 흐름이 생긴다. Candy에서는 일시정지한 뒤 가사를 읽고 돌아오는 일 자체가 청취 문맥이다. 이 경우 복귀 동작이 일시정지를 유지해야 한다. [곡 선택 화면 재개](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Screens/Select/SongSelect.cs#L683-L701) · [플레이어로 진입](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Screens/Select/SoloSongSelect.cs#L99-L130)

## 곡 선택 화면은 두 가지 질문에 답한다

**소스에서 확인한 동작.** 화면 왼쪽의 `BeatmapTitleWedge`와 `BeatmapDetailsArea`는 기울기를 맞춘 컨테이너에 들어가고, 오른쪽에는 `BeatmapCarousel`이 놓인다. 그룹을 누르면 펼침 상태가 바뀐다. 곡 세트를 누르면 추천 난이도를 선택한다. 특정 난이도를 누르면 먼저 선택되고, 이미 선택한 난이도를 다시 누를 때 실행 요청이 발생한다. 하나의 클릭이 어떤 의미를 갖는지 결정하는 곳은 항목 모델이다. [곡 정보와 캐러셀의 배치](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Screens/Select/SongSelect.cs#L229-L290) · [모델별 활성화 규칙](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Screens/Select/BeatmapCarousel.cs#L361-L419)

**Candy의 설계.** 음악을 찾을 때는 “어느 곡인지 자세히 보기”와 “지금 듣기”가 모두 필요하다. 왼쪽에는 커버·곡명·아티스트와 재생 동작, 오른쪽에는 독립적으로 스크롤할 수 있는 목록을 둔다. 텍스트 입력에 포커스가 없을 때 위아래 방향키로 후보를 비교하고 Enter로 재생한다. 왼쪽의 큰 재생 버튼은 현재 곡일 때 일시정지도 수행한다. 마우스로 다른 행을 한 번 누르면 상세 정보가 바뀌고, 선택된 행을 다시 누르면 재생한다. 행의 ▶ 버튼은 첫 클릭에 재생한다. 사선은 배경에 적용하고 한글 제목은 수직획을 유지한다. osu!lazer가 정의한 공통 가로 기울기는 0.2이고, 원본 곡 목록은 그림 위에 별도의 경사진 음영 띠를 놓는다. [기울기 계수](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/OsuGame.cs#L113-L116) · [커버 위 음영](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Screens/Select/PanelSetBackground.cs#L89-L128)

대기열에는 같은 음원이 여러 번 들어갈 수 있다. 원하는 위치의 항목을 재생하거나 제거할 수 있도록 `MusicSession.PlayQueued`와 `RemoveQueued`는 위치를 받는다. [곡 선택](../Candy.Desktop/UI/ContentView.cs) · [곡 정보 패널](../Candy.Desktop/UI/ContentHero.cs) · [목록 행](../Candy.Desktop/UI/ContentTrackRow.cs)

**규모에 따른 선택.** osu!lazer의 캐러셀은 논리적 선택을 모델로 보존한다. 해당 모델이 필터로 가려져도 선택값을 유지할 수 있다. 표시 범위는 위아래 예비 영역까지 이진 탐색으로 계산한다. 또 중앙에서 먼 행일수록 원호 식으로 가로 위치를 이동시킨다. 이 세 기능은 각각 선택 복원, 그리기 비용, 시각적 초점을 해결한다. Candy의 탐색 화면은 이 원호·강조 처리와 원본 선택 자료형을 사용한다. 탐색 행은 개별적으로 만들고, 원격 커버가 보일 때에 가까워지면 이미지를 읽는다. 재생 바의 대기열과 개인 플레이리스트는 행 객체를 돌려 쓰는 가상 목록이다. [선택 모델](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/Carousel/Carousel.cs#L100-L134) · [원호와 표시 범위](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/Carousel/Carousel.cs#L1035-L1071) · [표시 객체 갱신](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/Carousel/Carousel.cs#L1073-L1117)

## 모션은 변화의 원인을 표시한다

**소스에서 확인한 동작.** 곡 패널은 포인터가 올라오면 100ms에 강조층을 켜고, 떠나면 1,000ms에 걸쳐 잔상을 없앤다. 선택 또는 펼침 상태의 테두리와 가로 위치는 별도로 바뀐다. 메타데이터 패널은 300ms 동안 가로 이동과 불투명도를 함께 조절한다. 툴바는 들어올 때 이동 시간의 4분의 1 만에 불투명해지고, 나갈 때는 전체 이동 시간 동안 흐려진다. 같은 `OutQuint`도 걸리는 시간과 움직이는 대상을 달리한다. [곡 패널의 선택과 호버](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Screens/Select/Panel.cs#L347-L392) · [곡 정보 패널의 전환](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Screens/Select/BeatmapMetadataWedge.cs#L260-L275) · [툴바의 진입과 이탈](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Overlays/Toolbar/Toolbar.cs#L287-L299)

**소스에서 확인한 동작.** `ToolbarButton`은 호버층과 클릭 섬광층을 분리한다. 호버는 300ms, 해제는 200ms다. 클릭하면 50ms 점등한 뒤 800ms 동안 감쇠한다. `ShearedButton`에서는 버튼 내부가 눌릴 때 축소되고 손을 떼면 `OutElastic`으로 복원된다. 움직임이 끝나야 명령이 실행되는 구조가 아니다. [툴바 버튼의 레이어](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Overlays/Toolbar/ToolbarButton.cs#L79-L100) · [툴바 입력 처리](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Overlays/Toolbar/ToolbarButton.cs#L172-L201) · [버튼의 눌림과 복원](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/UserInterface/ShearedButton.cs#L142-L171)

**Candy의 설계.** 포인터 아래 행, 살펴보는 곡, 재생 여부가 하나의 색을 덮어쓰면 빠르게 움직일 때 표시가 흔들린다. 조작부의 호버, 누름, 선택 표식을 서로 다른 요소로 둔다. 제목과 가사는 읽어야 하는 텍스트여서 큰 탄성 애니메이션의 대상으로 삼지 않는다. 작은 아이콘과 버튼에서 눌림을 전달하고, 화면 간 이동은 본문에 적용한다. 상단 탐색 탭은 원본과 같이 호버 300ms, 해제 200ms, 클릭 섬광 50ms + 800ms를 사용한다. 선택한 탭은 글자색과 별도 표시선으로도 구분한다. [Candy의 탐색 탭](../Candy.Desktop/UI/PlayerToolbar.cs) · [재생 버튼](../Candy.Desktop/UI/TransportBar.cs)

**배경을 잠깐 보는 동작.** 곡 선택 화면에서 다른 버튼이 점유하지 않은 배경을 200ms 동안 누르면 전경이 600ms 동안 확대되면서 200ms 동안 사라진다. 놓으면 500ms에 걸쳐 돌아온다. Candy의 `BackgroundReveal`은 입력 가능한 컨트롤 뒤에 둬서 곡 선택이나 검색 중의 마우스 누름이 배경 보기로 잘못 이어지지 않게 했다. [원본 SongSelect의 누르기·복귀](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Screens/Select/SongSelect.cs#L976-L1033) · [Candy의 적용 코드](../Candy.Desktop/ThirdParty/osu/Wedge/BackgroundReveal.cs)

## 툴팁과 오버레이에는 입력 규칙이 있다

**소스에서 확인한 동작.** 툴팁이 이미 절반쯤 보이면 다음 툴팁의 표시 대기 시간도 절반으로 줄어든다. 내용을 바꿀 때 보이는 상태라면 크기를 250ms 동안 바꾼다. 처음 보이는 프레임에는 커서 위치에 바로 놓고 이후에는 프레임 경과 시간으로 보간한다. `OsuFocusedOverlayContainer`는 바깥에서 마우스를 눌렀다가 바깥에서 놓은 경우에 닫는다. 툴바의 토글 버튼은 대상 오버레이의 표시 상태를 구독하므로 다른 경로로 닫아도 강조층이 사라진다. [툴팁 대기 시간과 크기](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/Cursor/OsuTooltipContainer.cs#L27-L58) · [위치와 표시 전환](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/Cursor/OsuTooltipContainer.cs#L99-L118) · [오버레이 입력](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/Containers/OsuFocusedOverlayContainer.cs#L67-L106) · [토글의 표시 상태](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Overlays/Toolbar/ToolbarOverlayToggleButton.cs#L24-L43)

**Candy의 설계.** 재생, 다음 곡, 반복 등 인접한 아이콘을 훑을 때 설명이 커서를 쫓아 화면을 가로질러 날아오면 읽기가 어렵다. 첫 등장은 포인터 바로 옆에서, 이동은 짧은 보간으로 처리하는 이유다. 텍스트 입력 중에는 스페이스가 검색어의 공백이 되어야 한다. `CandyGame`의 키 처리와 텍스트 입력 포커스 검사가 이 두 문맥을 가른다. 스크롤 손잡이는 바깥 컨테이너 색으로 호버를, 내부 상자 색으로 드래그를 표시해 두 상태를 함께 보여준다. [Candy 툴팁](../Candy.Desktop/ThirdParty/osu/OsuTooltipContainer.cs) · [Candy 스크롤 컨테이너](../Candy.Desktop/ThirdParty/osu/OsuScrollContainer.cs) · [원본 손잡이 입력](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/Containers/OsuScrollContainer.cs#L129-L155)

## 재생 바가 시계의 주인을 구별하는 방법

**소스에서 확인한 동작.** `NowPlayingOverlay`는 드래그 중에는 진행 바를 트랙 시각으로 덮어쓰지 않는다. 드래그 시 탐색 명령을 제한하고, 놓은 위치가 마지막으로 보낸 위치와 다를 때만 마지막 명령을 보낸다. `MusicController.SeekTo`도 실행 전인 이전 요청을 취소한다. 트랙이 바뀔 때 비동기로 받은 배경이 현재 곡과 다르면 그 배경을 폐기한다. [드래그와 최종 탐색](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Overlays/NowPlayingOverlay.cs#L227-L247) · [시계와 진행 바](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Overlays/NowPlayingOverlay.cs#L321-L347) · [곡 배경의 비동기 경쟁 처리](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Overlays/NowPlayingOverlay.cs#L381-L410) · [음악 컨트롤러의 탐색 명령](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Overlays/MusicController.cs#L127-L138)

**Candy의 설계.** 하단 중앙에는 원본 컴포넌트 구성을 옮긴 400 × 130 재생 카드가 있다. 개인 플레이리스트의 제목 아래에는 원본 `SectionHeader`가 곡 수와 시간을 표시하고, 목록 행의 텍스트는 원본 `OsuTextFlowContainer`로 그린다. 곡 커버와 제목, 아티스트, 이전·다음, 셔플과 대기열이 하나의 카드에 들어간다. 대기열 버튼을 누르면 그 위에 곡 목록이 펼쳐진다.

로컬 오디오는 osu!framework 트랙이 밀리초로 알려 준 위치를 읽는다. YouTube Music은 별도 프로세스가 보낸 재생 상태와 위치를 읽고, 재생 중 수신 사이의 시간을 보간한다. 사용자가 진행 바를 끌 때 보이는 시간은 포인터의 위치다. 손을 놓은 뒤 실제 위치로 다시 동기화한다. 곡을 연속으로 바꾸면 늦게 도착한 이전 곡의 이벤트가 새 곡을 대신하지 않도록 로컬 트랙은 재생 세대 값을, 온라인 요청은 동영상 ID를 확인한다. [재생 바](../Candy.Desktop/UI/TransportBar.cs) · [재생 세션](../Candy.Desktop/Logic/MusicSession.cs)

## 박자와 가사는 각자 근거가 되는 시간을 갖는다

**소스에서 확인한 동작.** `BeatSyncedContainer`는 재생 시각, 비트맵의 타이밍 지점과 박 길이에서 박 번호를 구한다. 같은 박을 중복 발생시키지 않으며, 설정에 따라 탐색 직후 박에서 크게 벗어난 이벤트를 거른다. 곡 선택의 `PulsatingBox`는 박자표와 행의 깊이에 따라 발광 빈도를 바꾼다. 메뉴 로고의 맥동은 재생 음량의 최댓값과 박 길이를 함께 사용한다. [박 계산과 탐색 처리](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Graphics/Containers/BeatSyncedContainer.cs#L96-L157) · [패널 발광 간격](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Screens/Select/Panel.cs#L189-L239) · [로고의 박자와 진폭](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Screens/Menu/OsuLogo.cs#L289-L329)

**Candy의 설계.** 기본 수록곡 네 곡에는 제작할 때 정한 템포가 있다. 곡 목록의 재생 중인 행은 그 템포와 현재 위치로 박 번호를 계산하고, 40ms 앞당겨 원본 패널의 강조층을 구동한다. 예를 들어 100 BPM인 Night Drive의 박 간격은 0.6초이고, 170 BPM인 Chrome Bloom은 약 0.35초다. YouTube Music 곡은 박을 추측해 패널을 점멸시키지 않는다. 가사의 현재 줄은 가사에 들어 있는 타임스탬프와 재생 위치로 선택한다. 사용자가 다른 소절을 읽으려고 직접 스크롤하면 자동 추적을 풀고, 현재 가사로 돌아가는 버튼으로 다시 따라간다. 타임스탬프가 없는 가사는 일반 텍스트로 읽는다. 가사 강조의 단위는 원문 데이터에 대응하는 행이다. [가사 시간 매핑](../Candy.Desktop/Logic/LyricsDocument.cs) · [가사 화면](../Candy.Desktop/UI/LyricsView.cs)

## 실제로 실행되는 원본 코드와 리소스

**소스에서 확인한 동작.** `OverlayColourProvider`는 한 색상각에 서로 다른 채도와 명도를 적용해 제목·본문·배경에 사용할 색을 만든다. 색상각 한 개로 여러 화면의 계층을 유지할 수 있다. osu! 프로젝트는 코드와 프레임워크에 MIT 라이선스를 적용하고, 브랜드와 게임 리소스에는 각각 별도의 조건을 명시한다. [역할별 색 계산](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Overlays/OverlayColourProvider.cs#L13-L54) · [HSL 변환](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Overlays/OverlayColourProvider.cs#L58-L71) · [브랜드와 리소스 안내](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/README.md#L141-L147) · [원본 MIT](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/LICENCE#L1-L18)

**Windows 배포 방식을 택한 이유.** NuGet에는 `ppy.osu.Game` 2026.1203.0이 있다. 패키지 메타데이터에 적힌 게임 커밋은 `05a723265bb4625647c734f6b7c73ef060207d6c`이며, 패키지에는 Realm, SignalR, AutoMapper, 전체 게임 리소스 등의 의존성이 선언돼 있다. 원본 `Toolbar`는 규칙 집합과 `OsuGame`의 오버레이를 입력으로 받는다. `BeatmapTitleWedge`도 선택한 난이도, 모드, 플레이 통계를 읽는다. Candy는 이 화면들의 그래픽 계층을 소스로 포함하고, 실제 탐색·재생 동작에 곡 ID와 대기열 모델을 연결한다. [배포된 게임 패키지 메타데이터](https://api.nuget.org/v3-flatcontainer/ppy.osu.game/2026.1203.0/ppy.osu.game.nuspec) · [원본 툴바의 의존성](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Overlays/Toolbar/Toolbar.cs#L52-L86) · [곡 정보의 의존성](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Screens/Select/BeatmapTitleWedge.cs#L180-L202)

| Candy에서 보이는 부분 | 원본과 적용 지점 |
| --- | --- |
| 상단 탐색 | `ToolbarButton`의 원본 클래스와 `ToolbarBackground`·`HoverInterceptor`를 사용한다. 아날로그 시계, 아이콘 컨테이너는 원본 파일 그대로다. 탭의 목적지와 단축키는 Candy에 연결했다. [탐색 셸](../Candy.Desktop/UI/PlayerToolbar.cs) · [툴바 소스](../Candy.Desktop/ThirdParty/osu/Toolbar) |
| 곡 선택 화면 | 원본 `CarouselItem`, `ICarouselPanel`, `WedgeBackground`, `ShearAligningWrapper`를 사용한다. 왼쪽 상단의 `BeatmapTitleWedge`에는 곡 출처·길이·장르를 연결했다. 오른쪽에는 높이 72인 `PanelBeatmapSet`에 곡을, 높이 54인 `PanelGroup`에 접고 펼 수 있는 목록 구분을 연결했다. 그룹 배경에는 원본 `TrianglesV2` 렌더러와 Candy에서 작성한 삼각 테두리 프래그먼트 셰이더를 쓴다. [캐러셀과 패널](../Candy.Desktop/ThirdParty/osu/Select) · [곡 정보 패널](../Candy.Desktop/ThirdParty/osu/Wedge/BeatmapTitleWedge.cs) · [삼각형 셰이더](../Candy.Desktop/Resources/Shaders/sh_TriangleBorder.fs) |
| 검색과 필터 | 원본 `FocusedTextBox`, `BasicSearchTextBox`, `BeatmapSearchFilterRow`로 입력창과 필터 탭을 구성한다. `OsuTextBox`의 커서는 500ms UI 시계를 사용하고 `SearchTextBox`에는 한국어 안내를 넣었다. Ctrl+K로 검색창을 열고 Enter로 제출한다. 곡 정보에서 아티스트를 눌러 시작한 검색도 같은 입력창에 반영된다. [검색 소스](../Candy.Desktop/ThirdParty/osu/Search) · [원본 필터 행](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game/Overlays/BeatmapListing/BeatmapSearchFilterRow.cs#L43-L70) |
| 재생 카드와 대기열 | `MarqueeContainer`, `ProgressBar`, `IconButton`는 원본 파일과 같다. `NowPlayingOverlay`, `PlaylistOverlay`, `Playlist`, `PlaylistItem`은 원본 제어와 목록 구조를 `MusicSession`에 연결했다. [재생 카드와 대기열](../Candy.Desktop/ThirdParty/osu/Music) · [제목 흐름 표시](../Candy.Desktop/ThirdParty/osu/MarqueeContainer.cs) |
| 가사 화면 | `OverlayTitle`, `HeaderButton`, `OsuHoverContainer`를 원본 그대로 사용한다. `OverlayHeader`는 원본 수평 여백 50을 직접 지정했다. 가사 행의 선택·현재 위치·따라가기는 Candy 가사 문서와 재생 시계에 연결한다. [가사 오버레이](../Candy.Desktop/ThirdParty/osu/Lyrics) · [가사 화면](../Candy.Desktop/UI/LyricsView.cs) |
| 공통 입력과 색 | `OsuScrollContainer`, `OsuTooltipContainer`, `OverlayColourProvider`, `OverlayColourScheme`, `OsuContextMenu`, `OsuMenu`, `DrawableOsuMenuItem`은 원본 파일과 바이트가 일치한다. 색상·서체 의존성은 부모에서 공급한다. [공용 컴포넌트](../Candy.Desktop/ThirdParty/osu) · [메뉴](../Candy.Desktop/ThirdParty/osu/Menus) |

**서체와 그림.** osu!resources의 릴리스 2026.1203.0에서 실제 Inter Regular·SemiBold·Bold 글리프 지도와 Noto 한글 지도, 해당 PNG를 가져왔다. 각각의 원본 라이선스는 SIL OFL 1.1과 Apache 2.0이다. 배포한 파일을 원본 Git blob 해시로 확인했고, 프레임워크가 사용하는 SharpFNT로 원본 100px 메트릭과 페이지 번호를 읽었다. 한글 지도에는 45개의 이미지와 12,041개의 글리프가 들어 있다. 상표와 상업 배포 라이선스가 별도로 명시된 Torus·Venera의 조건은 이 글꼴들에 적용되는 조건과 구분된다. 앱의 이름·마크와 기본 수록곡 커버는 Candy의 것이다. [원본 리소스 안내](https://github.com/ppy/osu-resources/blob/2eb0624c0d07b3a218a1ba87e0f1dde1bb60f902/README.md#L11-L17) · [포함한 글꼴](../Candy.Desktop/Resources/Fonts) · [Inter 고지](../licenses/osu-resources-Inter-OFL.txt) · [Noto 고지](../licenses/osu-resources-Noto-Apache-2.0.txt) · [원본 코드 라이선스](../licenses/osu-lazer-MIT.txt) · [다른 자산·패키지 출처](../THIRD-PARTY-NOTICES.md)

## 시각 테스트에서 가져온 검증 기준

osu!lazer의 테스트는 결과의 화면 위치, 최종 실행된 모델, 시간 오차까지 검사한다. 아래는 해당 테스트를 읽고 Candy의 작업으로 옮긴 검토 항목이다. 왼쪽 열은 원본 테스트가 실제로 확인하는 동작이고, 오른쪽 열은 이 설계에서 확인할 사용자 행동이다.

| osu!lazer의 테스트 시나리오 | Candy에서 관찰할 동작 |
| --- | --- |
| 사용자가 스크롤한 뒤 필터를 적용하고, 선택한 패널의 화면 좌표를 비교한다. [테스트](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game.Tests/Visual/SongSelect/TestSceneBeatmapCarouselScrolling.cs#L112-L131) | 긴 곡 목록을 읽을 때 재생 위치 갱신이나 호버 해제로 목록이 튀지 않는지 확인한다. |
| 다음 난이도를 선택하고 지연 시간이 지나기 전에 실행한 뒤, 두 번째 난이도가 로드됐는지 검사한다. [테스트](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game.Tests/Visual/SongSelect/TestSceneSongSelect.cs#L694-L728) | 연달아 A와 B를 선택할 때 제목·가사·시간이 B를 가리키는지 확인한다. |
| 시계를 음수로 탐색한 뒤 박 이벤트가 허용 오차 내에서 발생하는지 검증한다. [테스트](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game.Tests/Visual/UserInterface/TestSceneBeatSyncedContainer.cs#L62-L95) | 진행 바를 앞으로, 다시 뒤로 옮길 때 현재 가사가 즉시 해당 소절로 바뀌는지 확인한다. |
| 툴바에 포인터를 놓고 스크롤과 방향키의 음량 조절을 검사한다. [테스트](https://github.com/ppy/osu/blob/78282ec7ff692bc06498313a341cb7b300f349b6/osu.Game.Tests/Visual/Menus/TestSceneToolbar.cs#L168-L214) | 검색창에서 글자를 편집할 때 전역 음악 단축키가 같은 입력을 중복 소비하는지 확인한다. |

이 검토 항목과 실제 빌드에서 수행한 검증은 용도가 다르다. 실행 방법과 이번 배포의 검증 범위는 [README.md](../README.md)에 정리했다.
