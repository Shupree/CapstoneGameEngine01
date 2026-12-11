# Claude 협업 작업 지침

이 문서는 협업자의 Claude가 프로젝트를 수정할 때 지켜야 할 규칙과 기존 시스템의 연결 계약을 정리한다. **2026-11-12에 확인한 코드 기준**(커밋 `8d4b2b0`)이다. 구현이 바뀌면 관련 설명도 함께 갱신한다.

사용자의 최신 요청과 [AGENTS.md](AGENTS.md)를 먼저 확인한다. 작업 전 현재 코드와 씬의 실제 연결을 읽고, 이전 대화나 과거 문서만으로 구현 상태를 추정하지 않는다.

## 1. 작업 범위와 변경 보존

- 메인 시스템은 프로젝트 소유자가 담당한다. 미니게임 작업을 요청받았다면 개별 게임 구현을 중심으로 수정하고, 공통 매니저·씬 전환·목숨·입력 정책을 임의로 재설계하지 않는다.
- 공통 코드 수정이 필요한 경우 변경 이유와 다른 게임에 미치는 영향을 설명하면서 요청 범위 안에서 최소한으로 수정한다.
- 시작 전에 `git status --short`와 대상 파일의 diff를 확인한다. 기존 미커밋 변경을 자신의 작업으로 오인하거나 되돌리지 않는다.
- 요청과 무관한 리팩터링, 이름 변경, 일괄 포맷 변경, 패키지 업그레이드, 프로젝트 설정 변경을 섞지 않는다.
- `.unity`, `.prefab`, `.asset`을 통째로 다시 생성하거나 기존 `.meta`를 삭제하지 않는다. 파일을 이동할 때는 `.meta`도 함께 보존해 GUID와 Inspector 참조가 유지되게 한다.
- `Library`, `Temp`, `Logs`, `obj`, 빌드 출력물은 소스와 구분한다. 테스트·캡처·검증용 임시 파일을 납품 소스에 섞지 않는다.
- 문서나 주석만 요청받았다면 실행 로직, Inspector 설정값, 씬, 프리팹을 변경하지 않는다.

## 2. 한국어 주석 규칙

[AGENTS.md](AGENTS.md)의 규칙을 모든 코드 작성·수정에 적용한다.

- 작성하거나 수정하는 코드에는 개발자 간 공유를 위한 **한국어 주석**을 포함한다.
- 주요 함수의 역할, 기존 시스템과의 연결 지점, 입력·상태 전환의 주의점을 해당 코드 가까이에 설명한다.
- 단순 대입을 반복 설명하지 말고 구현 이유와 호출 책임을 짧게 적는다.
- 동작을 수정하면 관련 주석도 함께 갱신한다. 구현과 다른 과거 설명을 그대로 두지 않는다.

## 3. 게임 구조와 현재 구현 범위

게임은 같은 화면에서 동시에 표시되는 두 영역으로 구성된다.

- **MainGame**: 주인공이 밤늦게 엄마 몰래 게임하는 상황. 엄마의 말이나 접근에 대응하고 자는 척해야 하는 메인 게임이다.
- **MiniGame**: 주인공이 게임기로 플레이하는 게임. MainGame 위에 Additive 씬으로 로드된다.

기본 흐름은 다음과 같다.

```text
Lobby(타이틀 화면)
→ TitleScreen.StartGame() (게임 시작 버튼, 난이도 선택 펼침)
→ 난이도 선택 표시 → TitleScreen.StartSelectedDifficulty() (보통/어려움/하드코어 확정, 검은 페이드)
→ MenuManager.NextScene()
→ MainGame 로드
→ MiniGameManager.Start()
→ 미니게임 무작위 선택 및 Additive 로드
→ 성공: 클리어 수 증가 후 다음 미니게임
→ 실패: 목숨 1개 차감, 목숨이 남으면 같은 미니게임 재시도
→ 목숨 소진 또는 다른 패배 조건: 게임오버
→ R 또는 Retry? 클릭 → MainGame 전체 재생성
```

- 기획상 미니게임 목표는 **18개**다. 현재 9개가 MainGame 매니저의 `miniGameSceneNames`와 Build Settings에 모두 등록되어 있고, 각각 공통 `MiniGameController`가 연결되어 있다.

| 씬 | 게임 | 스크립트 폴더 |
| --- | --- | --- |
| `MiniGame01` | 스네이크 | `Snake` |
| `MiniGame02` | 플래피 버드 | `FlappyBird` |
| `MiniGame03` | 좌우 분류 | `Sorting` |
| `MiniGame04` | 크롬 공룡 게임 | `Dino` |
| `MiniGame05` | 길 건너기 | `Cross` |
| `MiniGame06` | 우주 방어전(인베이더) | `Invaders` |
| `MiniGame07` | 폭탄 해체 | `Bomb` |
| `MiniGame08` | 구애의 춤 | `Dance` |
| `MiniGame09` | 2048(128 만들기) | `Merge2048` |

- 씬 목록은 계속 늘어날 수 있다. 과거의 두 씬·네 씬 구성이나 MiniGame02가 빈 테스트 씬이라는 가정을 새 구현·테스트에 사용하지 않는다.
- 모든 미니게임은 공통 R 시작·재시도를 쓰며, 플레이 중 Space는 각 게임의 조작 입력이다. Z+X+C 동시 입력은 Editor·개발 빌드 전용 클리어 치트(`DEV_CLEAR_CHEAT`)다.
- 현재 목표 판정은 **누적 18회 클리어**다. 선택 풀이 소진되면 다시 채우므로, 서로 다른 18개를 한 번씩 완료했는지 검사하는 구현은 아니다.
- `OnGameEnding()`은 승리 로그와 `GameFinished` 알림을 보내 엄마 이벤트를 중단한다. 마지막 미니게임의 게임 로직·구독·BGM·기존 UI를 닫되 카메라와 씬은 유지하고, `MainGameAllClear`가 그 카메라의 게임기 화면 안에 검정 0.5초 → 배경만 0.5초 → HTML 기반 문구·축하 효과·소리 → 1초 후 둥근모 홈 버튼을 표시한다. 단계별 대기는 Inspector에서 조절한다. 게임기는 든 채 유지하고 방 전체를 암전하지 않으며 Shift 숨김도 해제한다. 기존 Celebration Image로 검정을 표시해 새 Image를 만들지 않는다. 홈 복귀는 MenuManager가 이전 MiniGameManager 싱글턴과 마지막 미니게임 씬까지 정리한 뒤 Lobby를 로드한다. 엄마 이벤트와 발각 게임오버(점프스케어 연출 포함)는 구현되어 있다.
- Lobby 씬은 타이틀 화면이다. 과거 임시 페이지(`PageLobby` 프리팹, `PageBase`)는 Lobby에서 빠졌고 프리팹·스크립트는 남아 있다. `PageBase.FakeLoad()`는 임시 로딩 표시이며 게임 성공·실패나 게임오버를 판단하는 함수가 아니다.

## 4. 코드의 책임과 어셈블리 경계

| 위치 | 책임과 주의사항 |
| --- | --- |
| `Assets/Scripts/Audio`, `Assets/Resources/Audio/GameAudio.asset`, `Assets/Audio/GameAudio.mixer` | `SoundManager`는 실행 전 자동 생성되어 전체·그룹 음량과 공용 음원 조회를 소유한다. 기존 AudioSource에는 `SoundSource`로 MainEvent·Heartbeat·MiniGame·UI·GameOver 분류를 지정한다. 재생·취소·3D 위치·페이드는 기존 이벤트가 소유하고 `isPlaying` 대기를 유지한다. Tab은 MiniGame 그룹만 정지하며 MainEvent·게임오버 음향은 진행한다. 전체 음량의 기존 PlayerPrefs 키와 선형 `AudioListener.volume`은 유지한다. 기본 그룹 밸런스는 `GameAudio.asset > Groups > Default Volume`, 교체 음원은 `Sounds > Clip`에서 수정한다. 합성 소리는 비어 있으면 기존 합성을 사용한다. 자세한 연결·확장 규칙은 MainGame README의 공용 음원 절을 따른다. |
| `Assets/Scripts/MainGame/DoorMovementAudio.cs` | `MainGameEvents/DoorMovementAudio`의 전용 MainEvent 3D 소스. Door_7의 이동 시작·완료 이벤트로 Door_Open·Door_Close를 재생하며 등록한 DoorVisit·DoorRush·ClosetVisit·ComputerVisit·CeilingVisit에만 적용한다. 전체 음량과 이벤트별 열림·닫힘의 배율·시작/완료 기준·추가 지연은 이 컴포넌트 Inspector에서 조절한다. DoorController의 StateSetImmediately는 효과음을 재생하지 않고 예약을 취소한다. 게임오버·게임 완료에서도 남은 잔향과 지연을 정리하며 기존 발각·문 속도를 변경하지 않는다. |
| Lobby의 `TitleCanvas/ButtonClickAudio` | UI 그룹의 클릭음 전용 2D 소스. TitleScreen이 유효한 버튼 동작에서 UIClick(Click_8bit)을 재생하며 제공 파일의 실제 클릭 구간 0.25초만 사용한다. 음량은 이 AudioSource, 재생 시간은 TitleScreen에서 조절한다. CloseAllPanels는 초기화·Esc용 무음 경로이고 닫기 버튼만 ClosePanelsFromButton을 호출한다. 시작·종료는 클릭 구간을 보장한 뒤 실행한다. 타이틀 재생성 시 GameAudioSetup.ConfigureLobbyClickAudio로 연결을 보충한다. |
| `Assets/Scripts/Title/LobbyMusic.cs`, `Assets/_Art/Editor/LobbyMusicBuilder.cs` | Lobby의 `TitleCanvas/LobbyMusic` 배경음(MainEvent, 2D). 드론(`LobbyDrone`)을 계속 반복하고 오르골(`LobbyMusicBox`)은 간격을 두고 반복한다. TitleScreen의 시작 페이드 불투명도를 조회만 해 화면이 덮이는 만큼 줄이며 입력·클릭음·전환은 바꾸지 않는다. 배치는 `Tools > Art > Place Lobby Music`이고 `Build Title Screen`도 다시 배치한다. |
| `Assets/Scripts/Manager/MenuManager.cs` | Lobby → MainGame의 상위 씬 전환. 미니게임 재시도나 다음 미니게임 선택을 이곳에 연결하지 않는다. |
| `Assets/Scripts/Title/TitleScreen.cs`, `Assets/_Art/Editor/TitleScreenBuilder.cs` | Lobby의 `TitleCanvas`에 붙은 타이틀 메뉴(게임 시작·설정·크레딧·게임 종료). `Start`에서 `MenuManager.currentScene = Lobby`를 지정하고, 게임 시작은 연속 클릭을 막고 unscaled 페이드 뒤 `MenuManager.NextScene()`을 부른다. 설정은 전체 음량(`AudioListener.volume`, PlayerPrefs `Settings.MasterVolume`)만 다루며 Esc는 열린 패널만 닫는다. 화면은 `Tools > Art > Build Title Screen (Lobby)`가 만든다: MainGame `Map`을 프리팹 연결째 복제한 `TitleRoom`(문·옷장·창문 제어 제거, 1인칭 `PlayerInBed` 끔), MainGame과 같은 달빛·주변광·Volume·카메라 설정, 침대 위 `TitleConsoleGlow`. 방을 고치면 다시 실행한다(MainGame은 저장하지 않는다). 제목 `엄마 몰래`는 임시다. EventSystem은 Lobby 최상위에 있다. |
| `Assets/Scripts/Manager/MiniGameManager.cs` | Additive 씬 관리, 클리어 집계, 목숨, MainGame의 Tab·Shift 입력, 게임오버·전체 재시작. 공통 성공 시 MiniGameClearAudio(MiniGame 그룹)에서 Clear_8bit 전체 재생 동안 기존 PASS를 유지한 뒤 한 번 집계·전환한다. 마지막 성공도 같은 경로이며 음원 교체·Pitch를 실제 재생 종료에 반영한다. 성공 대기 중 직접 OnMiniGameCleared 중복 호출은 무시하고 게임오버·씬 교체 시 소리와 대기를 함께 취소한다. BGM에는 실제 컨트롤러 상태만 전달하며 개별 미니게임에 BGM 코드를 복제하지 않는다. |
| `Assets/Scripts/Audio/MiniGameBgmController.cs` | MainGame의 Manager/MiniGameManager/MiniGameBgmAudio에 있는 MiniGame 그룹 전용 소스. Inspector의 기본 음량 0.096, 이벤트 중 배율 0.25, 게임별 곡·배율로 관리한다. SoundManager 공용 BGM 여섯 곡(Playful·Tension·02·Dance Drive·Bubble Circuit·Neon Switch)을 사용한다. Focus·원곡 01은 미사용 확인 후 제거했다. 02는 긴 후행 무음을 제거한 WAV이며 기존 GUID를 유지한다. R 시작·재도전에서 재생, Tab은 기존 위치 재개, Shift는 진행 유지, 결과·게임오버·언로드에서는 정리한다. 엄마 이벤트 동안 BGM만 감쇠하며 효과음 음량·타이밍은 바꾸지 않는다. |
| `Assets/Scripts/MainGame/MainGameDayTransition.cs` | 씬의 검은 배경과 둥근모 일차 문구를 유지한 뒤 함께 페이드한다. 기본 유지 1초·페이드 1.5초. 첫 진입 1일차, 확정된 전체 Retry만 일차 증가, 로비 새 게임은 1일차다. |
| `Assets/Scripts/Utilities/SingletonMono.cs` | 싱글턴 생성·중복 방지·수명 관리. 상속 클래스의 `Awake`와 `OnDestroy`에서 기존 기본 처리를 보존한다. |
| `Assets/Scripts/Commons/ComEnum.cs` | `ESceneType`, 확장 가능한 패배 원인 `EGameOverReason`. |
| `Assets/Scripts/MainGame/MainGameEventDirector.cs` | 이벤트 완료 뒤 대기, 기본 가중치와 발생 이력으로 선택. 실제 시작 성공마다 다음 확률을 기본 4%p 줄이고 1% 하한·합계 100%를 보장한다. 동시 실행 방지와 숨김 상태 기반 공통 발각 판정을 담당한다. |
| `Assets/Scripts/MainGame/MainGameEventBase.cs` | 개별 이벤트의 실행·완료·취소·발각 구간 계약. 새로운 이벤트는 이 타입을 상속해 Director 목록에 등록한다. `ApplyDifficulty`는 필요한 시간만 초기화할 때 사용한다. |
| `Assets/Scripts/MainGame/MainGameDifficulty.cs`, `MainGameDifficultyProfile.cs` | 로비 확정 난이도와 어려움 전용 설정. 보통은 기존 씬 값을 보존하고 어려움은 `Assets/Settings/MainGame/HardDifficulty.asset`을 Director의 Awake에서 최초 예약 전에 적용한다. Retry는 난이도를 유지한다. 어려움 설정을 보통 씬에 덮어 저장하지 않는다. 하드코어는 어려움 설정에 목숨 1개다(`UsesHardProfile`). 시작 목숨은 난이도별(보통 4·어려움 3·하드코어 1, 매니저 Inspector)이고 미니게임·클리어 목표는 공통이다. 로비는 `<`/`>` 화살표로 한 단계씩 바꾸며 끝 단계의 화살표는 숨긴다. |
| `Assets/Scripts/MainGame/MotherDoorVisitEvent.cs` | 발걸음 → 문 열기 → 침대 관찰 → 퇴장 → 문 닫기의 순서와 발각 시간. |
| `Assets/Scripts/MainGame/MotherDoorRushEvent.cs` | 같은 문 방문 경고 → 완전 개방 뒤 뜸 → 빠른 왕복·짧은 관찰. 별도 가중치 항목이며 공용 배우·문·경로를 사용한다. |
| `Assets/Scripts/MainGame/MotherWindowPeekEvent.cs` | 노크 두 번 → 무음 개방 → 수평 상체·얼굴을 방 안으로 들이밀기(생성 클립 `Peek` 자세) → 퇴장 → 무음 닫힘. 표시 시작부터 완전 닫힘까지 발각 구간이다. |
| `Assets/Scripts/MainGame/MotherWindowScareEvent.cs` | 같은 노크 두 번과 간격 → 무음 개방 → 완전 개방 뒤 1초 유지 → 무음 닫힘. 엄마 참조 없이 항상 무발각이며 간격·유지·개폐 시간을 Inspector에서 조절한다. |
| `Assets/Scripts/MainGame/MotherClosetVisitEvent.cs`, `ClosetDoors.cs` | 옷장 소리 세 번 → 두 문짝 개방·등장 → 침대 앞 돌진·관찰 → 방문으로 퇴장. 컴퓨터 등장과 함께 `DoorVisitWaypoints/ExitDoorWait`에서 문이 완전히 열릴 때까지 대기한 뒤 `InsideDoor`로 합류한다. `InsideDoor`를 개방 전 대기 위치로 되돌리면 문짝과 몸이 겹칠 수 있다. `ClosetDoors`는 문짝 한 쌍의 개폐만 담당한다. |
| `Assets/Scripts/MainGame/MotherClosetScareEvent.cs` | 75% 음량 소리 두 번 → 원래 음량 소리와 빈 옷장 개방 → 완전 개방 뒤 1초 유지 → 완전 폐쇄 뒤 0.5초 → 마지막 소리. 엄마 참조 없이 항상 무발각이며, 네 대기 시간은 Inspector에서 설정한다. |
| `Assets/Scripts/MainGame/MotherComputerVisitEvent.cs`, `ComputerCrawlPose.cs` | 모니터 잡음·회색 화면 경고 → 작은 크기에서 커지며 모니터에서 기어 나옴 → 침대 관찰 → 방문 퇴장. `ComputerCrawlPose`는 컴퓨터·천장 이벤트가 공용 Humanoid 관절을 덮어쓰고 종료 시 복원할 때 사용한다. 덮어쓸 기준은 Animator가 그 프레임에 새로 쓴 자세라, `Standing`에서 가중치가 줄면 생성 클립 `GetUp`이 드러난다. |
| `Assets/Scripts/MainGame/MotherCeilingVisitEvent.cs` | Step_Walk 종료 → 대기 → 책장 위에서 성장·발각 시작 → 거꾸로 천장 이동 → 공용 Bedside에 하강·관찰 → ExitDoorWait에서 완전 개방 대기 → 방문 퇴장·완전 폐쇄. `CeilingVisitWaypoints`는 거꾸로 된 루트 자세이며 크기·관절·위치·회전은 취소 시 복원한다. 초기 확률은 보통·어려움 모두 문 방문에서 10%p 이동한 10%, 어려움 시간은 `HardDifficulty.asset/천장 등장`이다. |
| `Assets/Scripts/MainGame/MotherComputerScareEvent.cs` | 같은 모니터 경고·잡음 → 화면 복원과 동시에 의자 이동 → 도착 후 0.5초 유지 → 복귀. 항상 무발각이며 목표는 `ComputerScareWaypoints/ChairMovedPosition`, 네 시간은 Inspector에서 조절한다. 취소 시 모니터·소리·의자 위치를 복원한다. |
| `Assets/Scripts/MainGame/HandheldConsoleView.cs` | `Base/Main Camera/HandheldConsoleRig`(게임기 + 쥔 손)에 붙어, 게임기 화면이 매니저의 `MiniGameViewportRect`를 덮도록 매 프레임 위치·크기를 맞춘다. `IsMiniGameHidden`을 조회하며 올클리어에서는 게임기를 든 채 유지한다. 숨김이면 게임기를 이불 쪽으로 눕히며 내린 뒤(기본 0.3초) 게임기·손 렌더러를 끄고 `PlayerInBed/Arms`(배 위 쉬는 팔)를 켜며, 해제 시 0.12초 만에 다시 든다. 이 연출은 화면용이며 숨김·발각 판정 시점은 매니저의 Shift 처리 그대로다. 게임기가 움직이는 동안에만 미니게임 카메라의 `targetTexture`를 RenderTexture로 빌려 게임기 화면에 그리고, 제자리에 오면 null로 되돌린다(rect·depth·enabled는 건드리지 않음). 미니게임 카메라의 출력 대상을 다루는 다른 코드를 추가할 때는 이 동작과 겹치지 않는지 확인한다. viewport·카메라·숨김 정책은 바꾸지 않는다. `SetForceLowered(bool, immediate)`는 연출용 강제 내림으로, 켜 둔 동안 Shift와 상관없이 내린 상태(쉬는 팔)를 유지하며 발각 점프스케어·목숨 소진 장면만 쓴다. `ForceLowerOver(seconds)`는 같은 강제 내림을 지정 시간에 걸쳐 하고(내리치기), `SetExternalShake(degrees)`는 연출용 손 떨림으로 0보다 큰 동안 미니게임 화면을 게임기 화면 텍스처로 옮겨 그린다. 리그는 그림자를 드리우지 않는다. 프리팹은 `Tools > Art > Build Player In Bed`, 씬 배치는 `Tools > Art > Place Handheld Console Rig`로 만든다. |
| `Assets/Scripts/MainGame/MotherJumpscare.cs`, `Assets/_Art/Editor/MotherJumpscareBuilder.cs` | `MainGameEvents/MotherJumpscare`. 매니저의 `GameOverTriggered`를 구독해 `CaughtByMother`에만 정적(0.12초)→달려듦(0.16초)→충돌 번쩍임·큰 흔들림·충격 Volume(색수차·렌즈 왜곡, `JumpscareImpactVolume`) 뒤 떨림(1초)→노이즈(0.45초, 중간에 붉은 얼굴 잔상 0.06초)를 unscaled time으로 재생한다. 번쩍임·잔상은 새 Image 없이 같은 `JumpscareView`의 텍스처·색만 바꾼다. 게임오버 판정·`timeScale`·오버레이 표시는 매니저 그대로이며, `GameOverOverlay`의 마지막 자식 `JumpscareView`(RawImage, raycastTarget 끔, 평소 비활성)만 덮어 R·`Retry?`가 연출 중에도 동작한다(건너뛰기). 전용 `JumpscareCamera`(평소 꺼짐, Untagged)가 Main Camera 시점을 복사해 RenderTexture에 그리고, 연출 전용 `JumpscareMother`(MotherRealistic 인스턴스, PropertyBlock으로 피부 `Skin Brightness` 0.35·눈 1.6배로 밝힘)를 쓰며 공용 배우는 건드리지 않는다. 연출 카메라의 레트로 효과는 `Screen Effect Intensity`(0.35)로만 낮추고 MainGame 카메라 값은 그대로 둔다. 얼굴 조명은 세기 3이다. 연출 동안 `HandheldConsoleView.SetForceLowered`로 게임기를 내린다. `End Distance`를 0.45m보다 줄이면 모델 안쪽이 보이므로 확대는 `Fov Punch`로 한다. 소리 클립을 비우면 합성 비명·잡음을 쓴다. 배치는 `Tools > Art > Place Mother Jumpscare`(저장 안 함). |
| `Assets/Scripts/MainGame/MotherLivesDepletedScene.cs`, `Assets/_Art/Editor/LivesDepletedSceneBuilder.cs` | `MainGameEvents/LivesDepletedScene`. `GameOverTriggered`의 `LivesDepleted`에만 분노 떨림→게임기 내리치기(쿵)→정적(0.6초)→점점 커지는 발소리(3초, 문 쪽으로 고개)→문 벌컥(쾅)·복도 역광(`HallwayGlow`)→문간 엄마 실루엣으로 점점 빨라지는 줌인과 작게 시작해 커지는 이명(2.6초, 합성 `LivesDepletedRinging`)을 unscaled time으로 재생하고, 끝나면 원인 화면(`GameOverCauseScreen`)을 거쳐 다음 일차를 시작한다(`Advance To Next Day`를 켜면 원인 화면 없이 바로 `RestartMainGame()`). 점프스케어의 `JumpscareCamera`·`JumpscareView`·`JumpscareMother`·`JumpscareImpactVolume`을 함께 쓰며(원인별로 하나만 재생), 판정·`timeScale`·오버레이는 매니저 그대로라 R·`Retry?`로 건너뛴다. 문은 `SetOpenImmediate`로 열고 종료·취소 시 닫는다. 문 아래 틈 불빛은 기본으로 켜지 않으며(`Light Door Gap` 끔), 켜면 `HallwayDoorLight.SetOverrideLevel`/`ClearOverride`로 제어한다. 쿵·쾅은 공용 목록 음원(비면 합성), 발소리는 일반 방문의 `Step_Walk`. 배치는 `Tools > Art > Place Lives Depleted Scene`(점프스케어·피드백 도구 다음, 저장 안 함). |
| `Assets/Scripts/MainGame/PlayerDrowsiness.cs`, `FallAsleepScene.cs`, `Assets/_Art/Editor/DrowsinessBuilder.cs` | 졸음 게이지와 잠드는 장면. `MainGameEvents/Drowsiness`의 `PlayerDrowsiness`는 Shift 숨김 동안 차고(기본 20초에 가득, Director 이벤트 실행 중에는 0.25배) 게임기를 든 동안 천천히 빠진다(60초). 전역 시간이라 게임오버·일차 전환 중에는 멈추고 새 MainGame마다 0이다. 표시는 UI 없이 검은 Vignette 전역 Volume(우선순위 30, `DrowsinessProfile.asset`) 가중치(50%까지 옅게, 이후 급격히)와 블러·울렁거림이다. 블러는 비네트 곡선을 따르며 화면 가장자리부터 흐리고(중앙은 또렷), 울렁거림은 60%부터 따로 늘어난다. 미니게임 화면은 `RetroScreenMiniGameApplier.SetDrowsyEffect`로 레트로 패스 안에서 블러·출렁임·비네트를 넣고(색·viewport·하트 위치 불변, 플레이 불이익), 목숨 하트는 졸음 동안만 `UI/GE/DrowsyBlur` 머티리얼 사본으로 같은 효과를 받는다(하트 코드 불변). 방은 `Drowsiness/Blur`의 `Retro Screen` blur로 흐리며 Lens Distortion 출렁임은 게임기를 내린 만큼만 넣는다. 가득 차면 `TriggerGameOver(EGameOverReason.FellAsleep)`를 한 번 요청한다. `MainGameEvents/FallAsleepScene`은 `FellAsleep`에만 점프스케어의 `JumpscareCamera`·`JumpscareView`를 빌려 깜빡임(`JumpscareView` 색)·고개 처짐 뒤 원인 화면(`GameOverCauseScreen`)을 거쳐 다음 일차를 시작한다(R·`Retry?`로 건너뜀). 게임기는 `SetForceLowered`로 내린 채 둔다. 숨김·발각 판정은 바꾸지 않는다. 배치는 `Tools > Art > Place Drowsiness`(저장 안 함). |
| `Assets/Scripts/MainGame/GameOverSummary.cs`, `DayTransitionClock.cs`, `DetectionWarningVignette.cs`, `HallwayDoorLight.cs`, `Assets/_Art/Editor/MainGameFeedbackBuilder.cs` | 상태를 읽기만 하는 피드백 연출. 게임오버 화면 사망 원인 아래 `N일차 · 클리어 n/18`(`GameOverOverlay/Game over summary`, 목표 수는 매니저의 읽기 전용 `TotalMiniGamesToClear`), 일차 화면 아래 깜빡이는 밤 시계(`DayTransitionCanvas/ClockText`), Shift 숨김 중 발각 구간의 붉은 Vignette 전역 Volume 맥동(`MainGameEvents/DetectionWarningVignette`), 방문 아래 틈 불빛(`MainGameEvents/HallwayDoorLight`, 엄마가 올 때 자동 점등은 `Glow On Approach`로 기본 꺼짐, 목숨 소진 장면도 `Light Door Gap`으로 기본 끔). 사망 원인 문구(`사망 원인 · 엄마에게 발각`/`목숨 소진`/`잠들어 버림`)는 `MainGameArtworkHUD`가 쓰며 어떤 엄마 이벤트인지는 표시하지 않는다. 추가 UI는 Text뿐이고 Image는 없다. 배치는 `Tools > Art > Place MainGame Feedback FX`(저장 안 함, 도구가 만든 오브젝트만 재생성). |
| `Assets/Scripts/MainGame/MainGameAmbience.cs`, `Assets/_Art/Editor/RoomAmbienceBuilder.cs` | `MainGameEvents/RoomAmbience`의 방 환경음 루프 4층(방 공기음 2D·창밖 풀벌레·복도 냉장고·책상 시계, 모두 MainEvent). 공용 목록 ID `AmbienceRoomTone·Crickets·Fridge·Clock`에서 음원을 받고, 시작 2초 페이드 인, 게임오버·목표 달성 시 0.4초(unscaled) 페이드 아웃한다. 상태 조회만 하며 Tab·Shift에 반응하지 않는다. 층별 크기는 자식 AudioSource, 배치는 `Tools > Art > Place Room Ambience`(저장 안 함). |
| `Assets/Scripts/MainGame/PlayerFoley.cs`, `Assets/_Art/Editor/PlayerFoleyBuilder.cs` | `MainGameEvents/PlayerFoley`의 주인공 동작음(MainEvent, 2D). 숨김 상태가 바뀐 프레임에 이불 바스락(`PlayerBlanketLower`/`Raise`)을 한 번 내고, 숨긴 상태에서 엄마가 와 있을 때(Director의 발각 구간)만 숨소리(`PlayerBreathing`)를 반복한다. 상태 조회만 하며 숨김·발각 판정과 게임기 연출을 바꾸지 않는다. 게임오버·완료로 풀릴 때는 바스락을 내지 않는다. 배치는 `Tools > Art > Place Player Foley`(저장 안 함). |
| `Assets/Scripts/MainGame/GameOverCauseScreen.cs`, `Assets/_Art/Editor/GameOverCauseBuilder.cs` | `MainGameEvents/GameOverCause`. 게임오버 화면의 `GameOverOverlay/Game over cause` Text(사망 원인과 요약 사이)에 이 판이 끝난 이유를 한 줄로 쓴다. 엄마 발각은 어떤 등장에 들켰는지(Inspector `Event Causes` 목록: 문 방문·돌진·창문·옷장·모니터·천장, 없으면 `엄마에게 들켰다`), 목숨 소진은 마지막 목숨을 잃은 미니게임 제목(로드된 `MiniGame##` 씬의 `MiniGameScreenUI.startTitle`), 잠듦은 고정 문구다. 발각 대상은 Director가 이벤트를 먼저 정리해도 되도록 직전 프레임의 `ActiveEvent`를 기억해 쓴다. 세 게임오버 연출(점프스케어·목숨 소진·잠듦)이 끝나면 원인 화면을 `Hold Seconds`(4초, 실제 시간) 보여 준 뒤 `RestartMainGame()`으로 다음 일차를 시작한다(`Auto Advance`로 끔, 그 전에 R·`Retry?`로 넘어갈 수 있음). 목숨 소진·잠드는 장면은 `Advance To Next Day`를 꺼 이 화면을 거친다. 재시작이 확정돼 일차 화면이 준비되면(`Phase == Prepared`) 오버레이를 끈다. 두 Canvas의 정렬 순서가 같아(32767) 검은 일차 화면 위에 Retry 화면이 잠깐 남던 문제를 막기 위해서다. 판정·`timeScale`·매니저 코드는 바꾸지 않는다. 배치는 `Tools > Art > Place Game Over Cause`(Feedback FX·점프스케어·목숨 소진·졸음 도구 다음, 저장 안 함). |
| `Assets/Scripts/MainGame/ScreenTransitionAudio.cs`, `Assets/_Art/Editor/ScreenTransitionAudioBuilder.cs` | `MainGameEvents/ScreenTransitionAudio`의 화면 전환 소리(2D). 일차 문구가 보이는 동안 시계 소리(`TransitionDayClock`, UI)를 재생하고 페이드에 맞춰 줄인다. 게임오버 스팅어(`GameOverStinger`, GameOver)는 세 게임오버 연출(점프스케어·목숨 소진·잠듦)이 끝나 원인 화면이 드러날 때 한 번 낸다(연출 중 R·`Retry?`로 넘어가 재시작 중이면 내지 않음). 상태 조회만 하며 전환 시간·판정·오버레이를 바꾸지 않는다. 배치는 `Tools > Art > Place Screen Transition Audio`(저장 안 함). |
| `Assets/Scripts/MainGame/MainGameHeartbeat.cs` | Shift 숨김 동안 심장 소리를 반복하고 Director의 발각 구간에 따라 음량만 바꾼다. 발각 판정을 하지 않는다. |
| `Assets/Scripts/MainGame/WindowController.cs` | 기존 아래 창짝의 수직 슬라이드와 열림 상태. 소리와 독립된 Inspector 개폐 시간을 이벤트에서 전달한다. |
| `Assets/Scripts/MainGame/MotherAppearance.cs`, `MotherAppearanceProfile.cs` | 모든 엄마 프리팹의 공통 어두운 외형. 공유 프로필과 PropertyBlock을 사용해 원본 머티리얼·텍스처·알파를 보존한다. |
| `Assets/Scripts/MainGame/MotherFootstepsOnlyEvent.cs` | 접근 발소리 → 1초 대기 → 돌아가는 발소리. 문·엄마를 제어하지 않고 발각 판정은 항상 false다. |
| `Assets/Scripts/MainGame/MotherActorController.cs` | Inspector 이동 지점을 따라 이동·회전한다. 이동 중 Animator `Speed`에 실제 이동 속도(m/s)를 넣어 `Locomotion` 블렌드 트리(0 Idle·1.2 Walk·4+ Run)가 고르게 하고, `Animator.speed`는 일반 0.45·돌진은 이벤트 값·그 외 1로 유지한다(테스트가 이 값을 검사한다). `LookAt`은 `lookTurnSpeed`로 제자리에서 돈다. `PlayPose`/`SetPoseProgress`로 Peek·GetUp에 들어가고 다음 이동·`ShowAt`에서 Locomotion으로 돌아온다. 이벤트 주기나 게임오버를 관리하지 않는다. |
| `Assets/_Art/Editor/MotherAnimationBuilder.cs` | `Tools > Art > Build Mother Generated Animations`. Idle·Run을 바탕으로 Humanoid 근육 값으로 `Generated/Mother_Walk·Peek·GetUp`을 만들고 `Mother.controller` Base Layer를 다시 구성한다. Walk 배율은 실측 보폭으로 일반 방문의 발 미끄러짐을 없애게 계산한다. 클립을 덮어써 GUID를 유지한다. 근육 부호와 조절 기준은 [MainGame 가이드](Assets/Scripts/MainGame/README.md)의 엄마 애니메이션 절을 따른다. |
| `Assets/Scripts/MainGame/DoorController.cs` | 기존 경첩 회전과 Open/Close/IsOpen/IsClosed API. 입력과 발각 판정은 외부 책임이다. |
| `Assets/Scripts/MainGame/MainGameDeveloperTools.cs` | Editor·Development Build 전용 텍스트 버튼 UI. 시작·Retry에는 상단 버튼과 패널을 모두 숨기고 MainGame의 P 입력으로 열고 닫는다. 루트는 입력 수신을 위해 활성 상태를 유지하며, 패널이 열리면 기존 카메라가 커서를 해제한다. 이벤트 즉시 실행과 지정 미니게임 로드를 매니저 API에 위임한다. |
| `Assets/Scripts/MainGame/MiniGameScreenGlow.cs` | `Base/MiniGameScreenLight`(Point Light)에 붙어 미니게임 viewport의 평균 색을 화면 복사·비동기 읽기로 샘플링해 조명 색·세기로 옮긴다. 매니저는 Inspector 참조로 조회만 하며(`IsMiniGameHidden`, `MiniGameViewportRect`), 숨김·게임오버·미니게임 없음이면 꺼진다. 방 주변광·달빛 값은 [셰이더 가이드 9장](Assets/Rendering/RetroScreen/SHADER_GUIDE.md)을 따른다. |
| `Assets/Scripts/MainGame/MainGameCameraLookController.cs` | Shift 숨김에서 커서를 중앙에 숨겨 고정하고 상대 마우스 입력과 방향키로 상하좌우 시선을 제어한다. 화면을 올리면 커서를 풀고 마지막 각도를 유지한다. |
| `Assets/Scripts/MiniGames/Common` | `IMiniGame`, `MiniGameController`, 결과·상태 계약, 단독 실행용 UI. 변경 시 모든 미니게임에 미칠 영향을 확인한다. |
| `Assets/Scripts/MiniGames/Common/RetroSfx.cs`, `Assets/_Art/Editor/MiniGameSfxBuilder.cs` | 미니게임 동작 효과음(8bit 71종 `RetroSound`: 공통 기본 3종 + 게임별 전용 소리, 반음 변형 지원)을 파일 없이 코드로 합성·캐시한다. 게임끼리 소리를 공유하지 않으며 새 게임은 전용 항목을 추가한다. 각 게임은 `MiniGameController.PlaySfx`로 모델 호출 전후 공개 값의 변화에 맞춰 재생하며, 소스는 각 MiniGame01~18 씬 컨트롤러 아래 `MiniGameSfx`(MiniGame 그룹, 컨트롤러 `sfxSource` 연결)다. 씬에 소스가 없으면 처음 소리를 낼 때 컨트롤러가 자식 소스를 만들고 `MiniGameController.SfxSourceCreated`로 알려, 메인 쪽 `Assets/Scripts/Audio/MiniGameSfxRouting.cs`가 SoundSource(MiniGame)를 붙인다(리플렉션·싱글턴 직접 호출 아님). 게임별 PlaySfx가 없는 미니게임은 공통 기본 소리(새 입력 삑·진행도 증가 득점음·실패음)를 내고, 직접 연결한 게임은 `UseDefaultSfx => false`로 끈다. 공통 시작·클리어·실패 알림음은 내지 않으며 마지막 득점은 매니저의 Clear_8bit이 맡는다. 새 미니게임 씬은 `Tools > Art > Place MiniGame Sfx Sources`(씬 저장함, MiniGame00 제외)로 소스를 붙인다. |
| `Assets/Scripts/MiniGames/<게임>` | 게임별 Model(규칙)·Game(공통 계약 연결)·View(화면 표시). 전체 목숨이나 다음 씬을 직접 관리하지 않는다. 게임별 규칙은 `Assets/MiniGames/<게임>/README.md`가 있는 경우 그 문서를 따른다. |
| `Assets/Scripts/MiniGames/Editor` | Editor 전용 씬 구성·검증 도구. 런타임 코드와 분리한다. |

**어셈블리 의존성 방향을 유지한다.**

- 메인 매니저는 `Assembly-CSharp`, 미니게임 코드는 `GE.MiniGames.asmdef`에 속한다.
- `GE.MiniGames`에서 `Assembly-CSharp`의 `MiniGameManager`를 직접 참조할 수 없다. 미니게임 코드에 싱글턴 직접 호출을 넣거나, 이를 우회하려고 리플렉션을 런타임 연결 방식으로 추가하지 않는다.
- 미니게임은 공통 결과 이벤트로 알리고 매니저가 수신한다. 메인 참조를 가능하게 만들기 위해 `.asmdef`를 삭제하거나 스크립트를 다른 어셈블리로 대량 이동하지 않는다.
- 통합 테스트가 메인 타입에 리플렉션으로 접근하는 것은 테스트 어셈블리의 경계 처리를 위한 것이다. 이를 게임 구현 패턴으로 복사하지 않는다.
- `SingletonMono.Singleton` 접근은 인스턴스가 없으면 새 오브젝트를 생성한다. 미니게임 단독 실행에서 Inspector 참조가 없는 메인 매니저를 실수로 생성하지 않도록 주의한다.

## 5. 미니게임 성공·실패·재시도 계약

새 미니게임도 현재 공통 컨트롤러 계약에 맞춰 연결한다. 로드된 씬에는 매니저가 식별할 대표 `MiniGameController`를 하나 둔다.

```text
개별 게임의 규칙 판정
→ MiniGameController.Finish(Success 또는 Failure, 사유)
→ Completed(MiniGameResult)
→ MiniGameManager.HandleMiniGameCompleted()
   ├─ 성공: OnMiniGameCleared()
   └─ 실패: OnMiniGameFailed()
```

- `Completed`는 **실행당 한 번** 전달한다. `GameId`, `RunId`, `Outcome`과 상태의 일치를 유지한다.
- 같은 결과를 이벤트와 싱글턴 호출 양쪽으로 중복 전달하지 않는다. 성공을 UI 표시 여부로 판단하거나, 실패를 매 프레임 보고하지 않는다.
- 현재 매니저는 다른 씬·이전 컨트롤러·과거 실행의 결과를 거르고, 같은 실패 실행의 목숨 중복 차감을 막는다. 이 검증을 제거하지 않는다.
- 성공 후 다음 씬 선택·언로드는 매니저 책임이다. 개별 게임에서 `SceneManager.LoadScene*`을 호출하거나 전체 클리어 수를 직접 증가시키지 않는다.
- 로컬 재시도는 `StartGame()`을 사용한다. 몸·점수·타이머 등 해당 게임만 초기화하고 `RunId`를 증가시킨다. 전체 목숨과 누적 클리어 수를 초기화하지 않는다.
- `ResetGame()`은 시작 대기 상태로 복원한다. 즉시 플레이 시작과 같은 의미로 취급하지 않는다.
- `StopGame()`은 로컬 자원 정리이며 새로운 성공·실패 결과를 보내지 않는다.
- 성공·실패 UI를 바꿔도 게임 결과 이벤트 자체는 독립적으로 동작해야 한다.
- 전환·언로드 시 이벤트 구독과 게임 자원을 정리한다. 비활성화·재활성화 뒤 입력이 몰리거나 이벤트가 중복 구독되지 않게 한다.

## 6. 입력·일시정지·숨김과 시간 처리

기존 **New Input System**을 사용한다. 입력 문제를 해결한다는 이유로 Legacy Input이나 프로젝트의 입력 처리 설정을 임의로 변경하지 않는다.

| 상황 | 현재 동작과 보존할 조건 |
| --- | --- |
| MainGame에서 Tab | `MiniGameManager`가 눌림 순간을 처리하고 컨트롤러의 정지·재개 API를 호출한다. 키를 길게 눌러도 한 번만 전환한다. |
| Tab 정지 | 미니게임만 멈춘다. `Time.timeScale`을 0으로 만들어 MainGame까지 정지시키지 않는다. |
| Shift 누름 | 미니게임의 Camera·Canvas만 숨긴다. 루트·로직·물리·전역 시간은 계속 진행된다. |
| Shift 해제 | 게임기를 다시 표시한다. 숨기기 전에 Tab으로 정지했다면 정지 상태를 유지한다. |
| Shift로 숨긴 동안 | Tab으로 정지 상태를 바꾸지 않는다. MainGame에 배치한 정지 오버레이도 함께 숨긴다. |
| 숨긴 동안 좌우 화살표·마우스 이동 | 커서를 중앙에 고정하며 클릭 없이 움직인 방향으로 수평 회전한다. 왼쪽은 책상·모니터, 오른쪽은 창문까지 제한하며 마지막 각도를 유지한다. 두 입력이 겹치면 화살표를 우선한다. |
| 숨긴 동안 졸음 | `PlayerDrowsiness`가 게이지를 채운다(엄마 이벤트 중에는 느리게). 게임기를 들면 천천히 빠지고, 가득 차면 `FellAsleep` 게임오버 → 잠드는 장면 → 원인 화면 → 다음 일차다. |
| 숨긴 동안 심장 소리 | `MainGameHeartbeat`가 반복 재생한다. 안전 구간은 기준 음량의 56.25%, 발각 구간은 100%이며 Shift 해제·게임오버·목표 달성 시 멈춘다. |
| MainGame 게임오버 | 현재 전체 진행을 `Time.timeScale = 0`으로 정지한다. 클릭 UI는 계속 작동해야 한다. |
| MiniGame01 단독 실행 | 메인 매니저를 만들지 않고 R 시작·재시도와 자체 Tab 정지·재개를 유지한다. |

- MainGame에 연결되면 `ExternalPauseControl = true`로 컨트롤러 자체 Tab 처리를 막는다. 한 입력을 매니저와 컨트롤러가 동시에 처리하지 않게 한다.
- `MiniGameTestUI.SetExternalPauseOverlay(true)`는 기존 **정지 화면만** 숨긴다. 이를 시작·실패 화면 전체를 끄는 처리로 바꾸지 않는다.
- 정지 중 들어온 입력은 재개 시 누적 적용하지 않는다. 기존 `FlushInput()`과 첫 틱 건너뛰기 처리를 보존한다.
- 매니저의 `[DefaultExecutionOrder(-100)]`은 컨트롤러보다 먼저 입력을 처리하기 위한 것이다. 실행 순서를 바꿀 때는 정지 프레임의 추가 진행 여부도 검사한다.

- 숨기기 전에 Tab을 눌러야 숨긴 동안에도 미니게임이 정지한다. Shift만 누르면 보이지 않는 미니게임도 실패할 수 있다.
- 외부 숨김 조회는 `IsMiniGameHidden`이다. 과거 `IsHidingAndPaused`·`PauseAndHideMiniGame` 이름으로 되돌리지 않는다.
- 숨김 해제 시 각 Camera·Canvas의 기존 enabled 상태를 복원한다. 새 Additive 씬도 첫 렌더링 전에 숨기고, 로딩 중에도 Shift 상태를 갱신한다.

## 7. 목숨·게임오버·전체 재시작

- 시작 목숨은 로비 난이도로 정한다(보통 `startingLives = 4`, 어려움 `hardStartingLives = 3`, 하드코어 `hardcoreStartingLives = 1`). 현재 목숨은 매니저의 `currentLives` 정수로 관리한다. 외부 조회는 `CurrentLives`, 이번 시작 목숨은 `StartingLives`를 사용한다. 하트 HUD는 4칸 중 시작 목숨 칸만 보인다.
- 유효한 실패 한 번에 `OnMiniGameFailed()`에서 1개만 차감한다. 미니게임이 별도로 목숨을 차감하지 않는다.
- 목숨이 남으면 같은 씬에서 R 재시도를 허용한다. 다음 미니게임으로 자동 넘어가거나 전체 MainGame을 리셋하지 않는다.
- 목숨이 0개면 `TriggerGameOver(EGameOverReason.LivesDepleted)`로 진입한다.
- 엄마 발각 등 다른 패배 원인도 같은 `TriggerGameOver`를 사용한다. 별도의 게임오버 플래그·화면·재시작 경로를 중복 구현하지 않는다.

현재 `MainGameEventDirector`는 활성 이벤트의 발각 구간에 게임기가 보이면 아래 공통 게임오버를 요청한다. Inspector의 매니저 참조를 사용하며 없는 싱글턴을 생성하지 않는다.

```csharp
// MainGame에서 엄마에게 발각됐다고 판정한 시점에 공통 게임오버를 요청합니다.
MiniGameManager.Singleton.TriggerGameOver(EGameOverReason.CaughtByMother);
```

- 새 원인은 `EGameOverReason`에 추가한다. 현재 값은 `None`, `LivesDepleted`, `CaughtByMother`, `FellAsleep`(졸음 게이지)이다.
- 이미 게임오버가 됐거나 재시작 중이면 결과·입력·추가 종료 요청을 중복 처리하지 않는다. 먼저 확정된 패배 원인을 덮어쓰지 않는다.
- `LivesChanged`, `GameOverTriggered`를 연동할 수 있다. 구독한 쪽은 자신의 수명에 맞춰 구독을 해제한다.
- 전체 게임오버 화면의 R과 `Retry?` 클릭은 `RestartMainGame()`을 호출한다. 누르지 않아도 `GameOverCauseScreen`이 연출 뒤 원인 화면을 4초 보여 주고 같은 경로로 다음 일차를 시작한다. Additive 씬 정리 → MainGame 전체 재로드 → 새 매니저의 `Awake()`에서 목숨 3개와 클리어 수 0으로 초기화하는 흐름을 유지한다.
- 미니게임 로딩 중 발각된 경우와 Retry 연속 클릭도 고려한다. 기존 로드 대기·중복 재시작 차단을 제거하지 않는다.
- `DayTransitionCanvas`의 Image 한 개·흰 둥근모 Text 한 개는 요청된 일차 화면이다. `MiniGameManager`가 검은 화면 뒤에 `MiniGame00`을 먼저 로드하고 `MainGameDayTransition.PlayIntro()`를 기다린다. `IsTransitioning`은 이 연출과 입력 복원까지 포함한다. 엄마 타이머·개발자 도구·R/Shift 입력은 `IsDayIntroActive` 동안 대기한다. 일차 증가는 `RestartMainGame`의 중복 가드 뒤에서만 하고, 로비 새 게임은 `BeginNewSession`으로 초기화한다. 연출은 unscaled time을 사용하며 전역 시간 정지를 추가하지 않는다.
- 재시작 시 기존 싱글턴이 남아 새 매니저를 중복 인스턴스로 제거하는 문제가 생기지 않게 한다. `RoutineRestartMainGame()`의 씬 이동·정리 순서를 임의로 생략하지 않는다.
- 재시작·종료 뒤 0배 시간이 남지 않아야 한다. 미니게임만 초기화하고 MainGame 전체 재시작이 됐다고 보고하지 않는다.

## 8. UI·씬·카메라 수정 규칙

**사용자가 요청한 것 외의 Image 오브젝트는 되도록 생성하지 않는다. 추가가 필요하면 생성 목적을 사용자에게 알리면서 진행한다.**

- 현재 정지·게임오버 UI는 런타임 스크립트로 생성하지 않고 **MainGame 하이어라키에 미리 배치**한다.
- 같은 기능의 Canvas·Image·Text를 새로 만들기 전에 기존 오브젝트와 Inspector 참조를 확인한다.
- uGUI와 TextMeshPro를 사용한다. `Retry?`에는 Text 자체의 Button을 사용하므로 버튼 배경용 Image를 추가할 필요가 없다.
- 게임 텍스트는 두 글꼴로 나눈다. **미니게임 플레이 화면 밖의 설명·안내 문구는 둥근모**(`Assets/MiniGames/Fonts/DungGeunMo/DungGeunMo SDF.asset`), **그 밖의 모든 텍스트 UI는 갈무리**(`Assets/MiniGames/Fonts/Galmuri/Galmuri11 SDF.asset`)다.
  - 둥근모 대상: Lobby의 타이틀·메뉴·설정·크레딧, MainGame의 `DayTransitionCanvas`(일차·시계)·`MiniGamePauseCanvas`(정지·게임오버 문구)·`AllClearCanvas`, MiniGame00 시작 안내 전체, 각 미니게임 시작 화면의 설명 상자(`Start hint`). 미니게임 플레이 중 HUD·결과 문구, MainGame의 목숨 `LIFE`, 개발자 도구는 갈무리 그대로다.
  - `DungGeunMo SDF`도 갈무리와 같은 방식의 **Static** 아틀라스(같은 글자 목록, 4096×2048, 포인트 48, 패딩 5)이며, 둥근모에 없는 기호(`·`, `×` 등)는 대체 폰트(Fallback)로 건 `Galmuri11 SDF`가 그린다. 글자가 네모로 보이면 `Tools > Art > Bake DungGeunMo Font (Static)`, 새 안내 문구를 만들었으면 `Tools > Art > Apply DungGeunMo Font To Description Text`(`DungGeunMoFontApplier.cs`, 씬 저장함)를 실행한다. `Apply Galmuri Font To All Text`는 둥근모 텍스트를 되돌리지 않는다. 원본은 `DungGeunMo.ttf`(SIL OFL)이다.
- 갈무리 쪽 규칙: 미니게임 공용 `Screen UI SDF`·`Start UI SDF`도 갈무리로 만든 Static 폰트라 그대로 둔다. `Galmuri11 SDF`는 **Static** 아틀라스다(KS X 1001 완성형 2,350자 + ASCII·호환 자모·자주 쓰는 기호 + 씬·프리팹·스크립트(미니게임 포함) 문자열의 글자, 4096×2048, 포인트 크기 48, 패딩 5). Dynamic으로 되돌리지 않는다. Dynamic이면 실행할 때마다 글리프가 추가되고 빌드·테스트 때 지워져 커밋에 의미 없는 변경이 섞인다. 새 문구에 목록 밖 글자가 있어 네모로 보이면 `Tools > Art > Bake Galmuri Font (Static)`(`Assets/_Art/Editor/MainUIFontBaker.cs`)을 다시 실행한다. 기본 글자 목록은 `Assets/_Art/Editor/MainUIFontCharset.txt`에서 고친다. 이 도구는 에셋을 제자리에서 다시 채워 GUID와 머티리얼 참조를 유지한다. 새 텍스트를 만들었거나 다른 폰트가 섞였으면 `Tools > Art > Apply Galmuri Font To All Text`(`GalmuriFontApplier.cs`)로 빌드 씬과 프리팹의 TMP 글꼴·머티리얼만 갈무리로 맞춘다(프리팹 텍스트는 원본 프리팹에서 바꾸고 인스턴스 덮어쓰기는 해제). 예전 메인 UI 폰트 `SpoqaHanSansNeo-BoldBlack SDF`와 게임별 `<게임>UI SDF`는 남아 있지만 화면 텍스트에서는 쓰지 않는다.
- MainGame 목숨 하트(`MainGameArtworkHUD`의 `Lives`)는 미니게임 화면 효과(`RetroScreenMiniGameApplier`의 청록 틴트) 뒤인 MainGame 오버레이에 그려 원래 색을 유지한다. 위치는 실제 게임 필드 왼쪽 위 기준이며, `HandheldConsoleView.RestToCurrentScreenPoint`로 게임기 내림·떨림에 맞춰 위치·크기·기울기를 매 프레임 옮기고, 게임기를 끝까지 내려 감추면 함께 숨긴다. 하트를 미니게임 카메라 안에 그리면 틴트 때문에 갈색으로 보이므로 옮기지 않는다. 시작 안내(MiniGame00)에서는 표시하지 않는다.
- Inspector 참조, Button의 저장된 `OnClick`, `.meta` GUID를 보존한다. 필드 이름 변경 시 직렬화 데이터의 이전도 함께 고려한다.

현재 하이어라키는 다음과 같다.

```text
MainGame
└─ Manager
   └─ MiniGameManager
      └─ MiniGamePauseCanvas
         ├─ PauseOverlay       : 검은 Image, 불투명도 50%, 미니게임 영역
         │  └─ PauseText       : 중앙의 -PAUSED-
         └─ GameOverOverlay    : 전체 화면을 덮는 검은 Image
            └─ RetryText       : 중앙의 Retry? + Button
```

- `miniGamePauseOverlay`, `gameOverOverlay`, `gameOverRetryButton`의 참조와 `RestartMainGame` 클릭 연결을 유지한다.
- 오버레이의 기본 저장 상태는 비활성이다. 검증을 위해 켠 상태를 그대로 저장하지 않는다.
- 현재 오버레이 Canvas는 Screen Space - Overlay, 정렬 순서 `32767`이다. 정지·게임오버 UI가 미니게임 뒤에 가리지 않게 한다.
- 정지 Image는 미니게임 viewport만, 게임오버 Image는 MainGame 전체를 덮어야 한다. 해상도가 바뀌어도 텍스트가 중앙에 있어야 한다.
- 정지 Image·Text는 불필요한 클릭을 가로채지 않아야 한다. 게임오버 배경은 아래 화면 클릭을 막고 `Retry?` Text는 클릭을 받아야 한다.
- MainGame과 Additive 미니게임을 합쳐 **활성 EventSystem은 하나**로 유지한다. 매니저가 미니게임 씬의 EventSystem과 입력 모듈을 런타임에 비활성화하는 처리를 보존한다.
- MainGame의 기존 EventSystem은 씬 최상위에 둔다. 비활성화할 수 있는 `UIsRoot`·개발자 패널·정지/게임오버 오버레이 아래로 다시 넣지 않는다. Canvas를 숨기면 다른 Canvas의 버튼까지 입력을 잃는 문제가 재발한다.
- 미니게임 카메라는 매니저가 지정하는 viewport를 따른다. 현재 기본값은 `(0.15, 0.15, 0.7, 0.7)`, depth는 `1`이다. 전체 화면으로 덮어쓰지 않는다.
- 새 미니게임 카메라가 `Camera.main` 선택을 방해하지 않도록 태그를 확인한다. 카메라·Canvas·조명·오디오 등 Additive 씬 간 간섭을 함께 확인한다.
- `Base/Main Camera`의 시선은 `MainGameCameraLookController`가 담당한다. Y축 회전 한계는 `Left Yaw Offset`(음수, 책상)과 `Right Yaw Offset`(양수, 창문)이다. 상하는 `Look Up Limit Degrees`(기본 위 20도)·`Look Down Limit Degrees`(기본 0도, 최초 각도까지 복귀)로 조절한다. ↑·마우스 위 이동은 올려다보고 ↓·마우스 아래 이동은 내려다본다. 방향키 각속도는 두 축 모두 약 66.89도/초다. `Mouse Sensitivity`와 `Mouse Dead Zone Pixels`도 각 축에 독립적으로 같은 값을 적용하며, 방향키 우선권은 누른 축에만 적용한다. 화면 재표시·미니게임 교체는 마지막 상하좌우 시선을 유지하고 전체 Retry에서 최초 구도로 돌아온다. 위치·롤·FOV·미니게임 카메라에는 관여하지 않는다.
- Shift로 미니게임을 숨기면 `CursorLockMode.Locked`로 커서를 중앙에 숨겨 고정한다. 상대 마우스 델타 방향으로 회전하며 고정 직후 프레임의 델타는 버린다. 화면 복원·게임오버·목표 달성·포커스 상실·카메라 비활성화 때 커서를 해제한다. 개발자 패널은 게임기를 든 상태에서 먼저 펼치며, 펼친 동안 커서를 풀어 버튼을 조작하게 한다.
- 방 소품의 단색 placeholder(천장 URP 기본 Lit, 침대 커버·매트리스·베개, 의자, 키보드·마우스·모니터 테두리, 천장등, 벽 바깥면)는 `Assets/_Art/Materials/Room/`의 머티리얼로 씬 렌더러에 직접 지정했다(`Tools > Art > Build And Apply Room Detail Materials`). FBX 임포터 리맵으로 바꾸지 않는다. 다른 오브젝트가 다른 FBX의 내장 머티리얼을 직접 참조하고 있어 리맵하면 그 참조가 누락(분홍)된다. 모니터 화면 슬롯(1번, 컴퓨터 등장 이벤트가 교체), 유리, 문·옷장 손잡이는 그대로 둔다.
- 창밖 풍경은 `Map/NightView`의 Unlit 배경판(그림자 끔)이다. 카메라나 창의 위치를 옮기면 `Tools > Art > Build Night Window Views (Active Scene)`를 다시 실행한다. 조절 방법은 [셰이더 가이드 9장](Assets/Rendering/RetroScreen/SHADER_GUIDE.md)을 따른다.
- 씬 구성 도구를 실행하기 전에 기존 씬의 저장 상태를 확인한다. 기존 씬을 파괴하고 다시 만들어 UI 문제를 해결하지 않는다.

## 9. Unity 환경과 연결 문제

- 개발자 도구는 MainGame의 `DeveloperToolsCanvas`에 미리 배치한다. 일반 빌드에서는 숨긴다. 강제 미니게임 교체 버튼은 현재 MiniGame01~04 네 개만 있으며, 목숨·클리어 수·엄마 이벤트를 보존하고 R 시작 대기로 연다. 이벤트 즉시 실행은 기존 이벤트를 취소한 뒤 무작위 실행한다.
- `MainGameEvents/PlayerHeartbeat`는 Shift로 게임기를 숨긴 동안 `Heartbeat_Fast`를 반복한다. Audio Source의 Volume을 기준으로 안전 구간에는 56.25%, Director가 보고하는 발각 구간에는 100%로 재생한다.
- 이벤트 간격과 침대 관찰 시간의 Inspector 설정 위치·개발자 도구 동작은 [MainGame 가이드](Assets/Scripts/MainGame/README.md)를 따른다.
- 개발자 도구에는 무작위 실행 외에 아홉 이벤트의 지정 실행 버튼이 있다. `eventShortcuts` 목록으로 버튼·이벤트를 연결하고 OnClick에 `RunEventImmediately(MainGameEventBase)`와 대상을 저장한다. Director의 `TryRunEventForDevelopment`는 가중치를 무시하되 등록·활성·참조·게임 종료 상태를 검사하고, 유효한 요청만 기존 이벤트를 취소한 뒤 실행한다. 같은 종류도 재실행하며 기본 가중치·진행도는 유지한다. 실제 시작 성공은 일반 실행처럼 발생 횟수와 확률 감소에 반영한다. 새 이벤트 버튼에 타입별 분기나 전용 메서드를 추가하지 않는다.
- 시작 가중치는 일반 문 방문 38, 돌진 방문 7, 창문 등장 10, 옷장 등장 10, 컴퓨터 등장 10으로 엄마 등장 합계 75다. 안전 연출은 발소리만 8, 빈 옷장 7, 빈 창문 5, 컴퓨터·의자 5로 합계 25다. 실행 성공마다 `Probability Reduction Percent`(기본 4%p)를 줄이고 `Minimum Event Probability Percent`(기본 1%)를 하한으로 적용한다. 줄인 확률은 다른 후보들에게 나눠 합계 100%를 보장하므로 진행 중 엄마/안전 비율도 바뀐다. 기본 가중치를 변경하지 않고 현재 후보·발생 이력으로 재계산하며, 전체 MainGame 재시작으로 이력을 초기화한다. 각 항목의 `Current Probability Percent`·`Occurrence Count`는 조회용이다. 가중치 0은 계속 제외하며 후보가 하나면 100%다. 기존 `events` 목록은 자동 이전용으로 보존하고 Director에 이벤트 타입별 선택 분기를 추가하지 않는다.
- 옷장 등장은 `Closet_Sound`를 75% 음량으로 두 번 재생한 뒤 원래 음량과 함께 두 문짝을 연다. 공용 `DoorVisitWaypoints/Bedside`에서 멈춘 뒤 방문으로 나간다. 발각 구간은 옷장 문틈으로 배우가 보일 때부터 방문이 완전히 닫힐 때까지다.
- 컴퓨터 등장은 `Computer_Noise`와 모니터 화면 슬롯의 회색 재질로 경고한 뒤 공용 Humanoid의 크기와 관절을 잠시 바꿔 기어 나온다. `ComputerVisitWaypoints`에서 등장·책상 끝·바닥에 서는 자세를 편집한다. 발각은 배우가 보일 때부터 방문이 닫힐 때까지 유지한다. 취소 시 임시 화면 재질과 배우 상태를 복원한다.
- `MotherDoorRush`의 뜸·관찰 시간은 기본 각 1초이며 Inspector에서 독립적으로 조절한다. 완전 개방 뒤 뜸을 세지만 발각은 기존처럼 문 열기 시작 +1초부터 완전 닫힘까지다. `MotherActorController.FollowPath`의 속도 인자는 이번 이동에만 적용하며 공유 배우의 기본 이동 속도·재생 속도를 덮어쓰지 않는다. 돌진·옷장 등장의 `Rush Playback Speed`는 MainGame에서 3배다(Run 보폭 약 2.4 m/s 기준, 8.25 m/s에서 발 미끄러짐을 줄이는 값). 취소·관찰 시 애니메이션 속도를 복원한다.
- 창문 이벤트는 침대 옆 `Map/wallWindowSlide/windowBottom`만 움직인다. `MotherWindowPeek`의 두 노크 뒤 대기·관찰·무음 개폐 시간은 각각 Inspector에서 조절한다. `Open_Window`는 어떤 단계에서도 재생하지 않는다. 기존 배우를 `BlendPose`로 수평 자세에 놓아 얼굴과 상체가 방 안으로 나오게 하며, 위치·회전은 `WindowPeekWaypoints`에서 조절한다. 다음 문 이벤트는 자신의 ShowAt 지점으로 서 있는 자세를 복원한다. 엄마가 사라진 후에도 창문이 완전히 닫힐 때까지 발각 구간을 유지하고, 종료·취소 시 소리·배우·창문을 함께 복원한다.
- 모든 엄마 외형은 `Assets/_Art/Settings/MotherDarkAppearance.asset`을 공유한다. 두 엄마 프리팹의 `MotherAppearance`를 유지하고 피부·머리·옷의 원본 공유 머티리얼을 직접 어둡게 덮어쓰지 않는다. 이 설정은 공용 배우를 쓰는 모든 등장(문 방문·돌진·창문·옷장·컴퓨터)에 함께 적용된다.

- Editor 버전은 `ProjectSettings/ProjectVersion.txt`를 따른다. 현재 `6000.3.23f1`이다.
- URP, New Input System, uGUI/TMP를 유지한다. 버전과 의존성은 `Packages/manifest.json` 및 `packages-lock.json`을 확인한다.
- Editor가 열려 있고 Unity CLI/MCP를 사용할 수 있으면 실제 Editor를 통해 씬·프리팹을 편집하고 저장한다. 저장되지 않은 Editor 상태와 디스크 YAML을 서로 덮어쓰지 않는다.
- 여러 프로젝트가 열려 있을 수 있으므로 CLI 호출에는 작업 중인 **실제 프로젝트 경로**를 지정한다. 다른 개발자의 절대 경로나 다른 프로젝트의 MCP 설정을 복사하지 않는다.
- 연결 실패만으로 Editor가 꺼졌다고 단정하지 않는다. Pipeline 패키지 상태, 컴파일 오류, Safe Mode, 저장 대화상자, 패키지 로딩, 로컬 연결 권한을 확인한다.
- Pipeline 서버가 시작돼 있어도 `Library/Pipeline/.unity-pipeline-port`가 없으면 CLI가 찾지 못할 수 있다. 이 파일은 서버가 생성하는 연결·인증 정보이므로 직접 조작하거나 저장소에 추가하지 않는다. 서버 재시작 후 연결 상태를 다시 확인한다.
- 저장 대화상자가 떠 있으면 자동 명령과 테스트가 멈출 수 있다. 미저장 변경을 임의로 버리거나 Editor를 강제 종료하지 말고 상황을 알린다.
- 새 미니게임 씬은 매니저의 씬 목록과 Build Profiles/Build Settings에 등록해야 한다. 파일이 존재한다고 로드 가능한 상태라고 단정하지 않는다.

## 10. 검증과 완료 보고

변경 범위에 맞춰 컴파일과 기존 테스트를 실행한다. 문서만 수정한 작업 때문에 불필요하게 씬을 열거나 테스트 환경을 변경하지 않는다.

Unity Test Runner의 주요 테스트는 다음과 같다.

| 테스트 | 확인 대상 |
| --- | --- |
| EditMode `SnakeModelTests` | 스네이크 규칙·충돌·사과·성공 판정 |
| EditMode `SnakeLifecycleTests`, `SnakeTestUITests` | 상태 전환·결과 1회 통지·입력·로컬 재시도 |
| PlayMode `SnakeScenePlayModeTests` | 저장된 미니게임 씬의 입력·화면·viewport·언로드 |
| EditMode `<게임>Tests`, PlayMode `<게임>SceneTests` | MiniGame02~09 각 게임의 규칙(Flappy·Sorting·DinoCourse·Cross·Invaders·Bomb·Dance·Merge2048)과 저장된 씬 실행 |
| PlayMode `MiniGameClearIntegrationTests` | MainGame의 클리어 집계·다음 씬·중복/과거 결과 차단 |
| PlayMode `MiniGameRandomFlowTests` | 매니저 씬 목록과 Build Settings의 `MiniGame##` 씬 일치(하드코딩 없음), MainGame 18회·Lobby 진입 후 풀 한 바퀴 클리어 동안 묶음마다 등록된 모든 게임이 한 번씩 선택되는지, 재충전 직후 연속 선택 금지. 01~03은 실제 규칙으로 플레이하고, 04 이후(새 게임 포함)는 가상 키보드의 Z+X+C(`DEV_CLEAR_CHEAT`)로 같은 성공 경로를 탄다. 각 게임의 규칙 기반 성공은 `<게임>SceneTests`가 담당한다. |
| PlayMode `MiniGamePauseIntegrationTests` | Tab 정지·재개, Shift 숨김과의 조합, 정지 UI 수명 |
| PlayMode `MiniGameLivesIntegrationTests` | 목숨 차감·로컬 재시도·게임오버·전체 재시작·다른 패배 원인 |
| PlayMode `MainGameMotherEventIntegrationTests` | 실제 소리 종료·문 시작 기준 시간, 침대 관찰·퇴장, 닫힘 중 발각, Tab 상태의 발각, 재시작·목표 달성 시 이벤트 수명 |
| PlayMode `MainGameDoorRushEventTests` | 기존 문 경고·문 앞 대기·짧은 관찰·왕복 속도, Inspector 시간 적용·일반 방문 속도 보존, 뜸/닫힘 중 발각·Retry·전 단계 취소 |
| PlayMode `MainGameFootstepsEventTests` | 38:7:10:10:10:8:7:5:5 가중치 경계·엄마 등장 75%와 안전 연출 25%·0/비활성 제외·기존 참조 이전, 원본 소리 두 번 재생·1초 대기·무발각·문/엄마 정지·취소 |
| PlayMode `MainGameWindowScareEventTests` | 원본 노크 두 번과 기존 간격·완전 개방 후 1초 유지·무음 닫힘·무발각·모든 단계 취소 후 창문/음향 복원 |
| PlayMode `MainGameDayTransitionTests` | 중앙 흰 둥근모·1일차·유지/페이드/완료 캡처·입력/엄마 대기·입력 복원·Retry 2/3일차·중복 요청 한 번 증가 |
| PlayMode `MainGameComputerScareEventTests` | 지정 시간까지 잡음 반복·모니터 복원과 의자 이동 연결·목표 Transform과 유지 시간·무발각·정확한 복귀·모든 단계 취소 복원 |
| PlayMode `MainGameClosetScareEventTests` | 소리 네 번·Inspector 대기 시간·빈 옷장 개폐·게임기를 표시한 상태의 무발각·모든 단계 취소 후 문/음량 복원 |
| PlayMode `MainGameClosetVisitEventTests` | 세 번의 소리와 음량, 공용 침대 정지 지점, 방문 퇴장, 등장 즉시 발각과 취소 정리 |
| PlayMode `MainGameComputerVisitEventTests` | 3D 경고음·회색 화면 슬롯, 등장 크기·기어 나오는 관절과 책상 앞 착지, 침대 관찰·방문 닫힘·발각과 전환 정리 |
| PlayMode `MainGameWindowEventTests` | 원본 노크·무음 개폐·Inspector 시간, 수평 상체의 방 안 진입, 등장부터 닫힘까지 발각·Retry, 경고/닫힘 후 안전, 전 단계 취소·배우 공유·어두운 외형 |
| PlayMode `MainGameDeveloperToolsTests` | 버튼 연결·Raycaster, 실제 마우스로 메뉴·아홉 이벤트 지정 실행·기존 테스트 UI·Retry·재시작 후 클릭, 0 가중치/같은 이벤트 재실행·잘못된 대상 거부·문/창문/공용 배우 취소 정리, 미니게임 Ready 전환·진행도 보존, 종료 시 차단, Inspector 시간 적용 |
| PlayMode `MainGameDrowsinessTests` | 실제 Shift로 숨김 중 충전 속도·이벤트 중 감속·든 상태 감소와 비네트 가중치, 가득 참 → `FellAsleep` 게임오버·사망 원인 문구·게임기 고정·깜빡임·연출 중 스팅어 없음·원인 화면 뒤 다음 일차와 게이지 0 |
| PlayMode `MainGameGameOverCauseTests` | 발각(문 방문)·목숨 소진(스네이크)·잠듦의 원인 문구, 연출 중에는 대기 시간을 세지 않음, 목숨 소진 연출 뒤 즉시 넘어가지 않고 원인 화면 유지, `Hold Seconds` 뒤 자동 다음 일차와 그때 Retry 오버레이가 남지 않음 |
| PlayMode `MainGameHandheldConsoleTests` | 저장된 MainGame의 게임기 화면이 미니게임 viewport를 덮는지(Near Clip 포함), Shift 직후 게임기가 사라지지 않고 아래로 내려가는 중간 상태, Shift 프레임에 게임기 화면 빛 즉시 꺼짐과 해제 후 다시 켜짐, 올리는 동안 미니게임 화면을 게임기 화면 텍스처로 옮겨 그렸다가 제자리에서 viewport로 복귀(rect 불변), 다 내린 뒤 쉬는 팔로 교체, 해제 즉시 게임기 표시와 다 올린 뒤 정렬, 숨김 중 시선 회전 후 복원 정렬 |
| PlayMode `MainGameCameraLookTests` | 실제 숨김, 화살표·중앙 고정 마우스 방향과 속도, 커서 수명·포커스 복귀, Shift·발각에 따른 심장 소리, 수평 회전과 제한, 각도 보존·FOV 고정, Tab 정지·메인 시간·미니게임 교체·전체 재시작 |

관련 기능을 수정한 경우 다음을 확인한다.

1. Lobby → MainGame → Additive 미니게임 진입이 정상이다.
2. Tab을 길게 눌러도 한 번만 정지하며, MainGame 시간은 계속 흐른다.
3. Tab 정지 후 Shift로 숨겼다 돌아와도 정지 상태와 진행도가 유지된다.
4. 실패 한 번에 목숨이 정확히 하나 줄고, 중복·지난 결과는 반영되지 않는다.
5. 목숨이 남으면 R로 같은 게임을 재시도하며 목숨·전체 진행도는 유지된다.
6. 세 번째 실패 시 전체 화면 게임오버가 표시되고 R 또는 `Retry?` 클릭으로 재시작한다.
7. Retry 후 기존 MainGame 오브젝트와 Additive 씬이 제거되고, 새 실행은 난이도별 시작 목숨(보통 4)·클리어 수 0으로 시작한다.
8. 엄마 발각에 해당하는 공통 진입점과 로딩 중 게임오버도 같은 종료·재시작 경로를 따른다.
9. 미니게임 단독 실행과 다른 게임으로의 전환도 유지된다.

- UI 변경은 실제 Game View에서 확인한다. Play 진입이나 스크린샷 한 장만으로 게임이 진행 중이라고 판단하지 말고 프레임·시간·상태 변화도 확인한다.
- UI 클릭 검증은 저장된 Button 연결, Raycaster, EventSystem, 입력 액션과 Game View 포커스를 함께 확인한다. 컨트롤러의 키 입력이 된다고 마우스 UI도 된다고 가정하지 않는다.
- 테스트용 입력 장치·액션 필터·포커스 정책·백그라운드 실행·`Time.timeScale`을 원래 상태로 복원한다. 테스트 통과를 위해 제품의 입력 설정을 바꾸지 않는다.
- TMP 폰트·아틀라스 등 의도하지 않은 `.asset` 변경이 생겼는지 diff를 확인한다. 기존 변경은 보존하고 새로 생긴 부수 변경은 원인을 구분한다.
- 완료 시 수정 파일, 동작 변화, 실제 실행한 검증과 미검증 범위를 보고한다. 과거 문서의 테스트 결과를 이번 실행 결과처럼 사용하지 않는다.

## 11. 기존 문서를 읽을 때의 주의점

추가 배경은 [미니게임 README](Assets/MiniGames/README.md)와 [기존 전달 문서](Assets/MiniGames/DEVELOPER_HANDOFF.md)에 있다. 다만 두 문서에는 이전 구현 기준의 설명이 남아 있다.

- 현재 클래스 이름은 **`MiniGameManager`**다. 과거의 `MiniGameSceneManager`라는 이름으로 되돌리지 않는다.
- 현재는 실패 목숨 차감, MainGame의 Tab 정지 UI, 공통 게임오버와 전체 재시작이 구현돼 있다. 과거의 “메인 실패 함수 없음” 또는 “성공만 전달” 설명을 현재 계약으로 적용하지 않는다.
- 전체 목표는 사용자가 정한 **18개**다. 이전 README의 “나머지 6개”를 전체 기획으로 해석하지 않는다.
- 이전 문서의 줄 번호, 커밋 기준, 테스트 개수는 과거 기록이다. 현재 코드·씬·테스트를 직접 확인한다.
