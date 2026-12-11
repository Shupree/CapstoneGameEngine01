# MainGame 이벤트

`MainGameEvents`는 씬에 미리 배치한 이벤트 구성이다. 추가 UI Image는 사용하지 않으며 게임오버는 기존 `MiniGameManager`의 `Retry?` 화면으로 연결한다.

## 책임과 연결

- `MainGameEventDirector`: 최초 진입 및 이벤트 완료 뒤 무작위로 기다린다. 기본 30~120초에서 미니게임 2개 클리어마다 Inspector의 최소·최대 시간 감소량(기본 0.5초·1초)을 적용한다. 매 일차 첫 자동 이벤트는 일반 `MotherDoorVisitEvent`로 고정하고, 그 이후 Inspector의 `이벤트별 선택 가중치` 목록에서 실행 가능한 항목 하나를 선택한다. 동시에 여러 이벤트를 실행하지 않는다.
- `MainGameEventBase`: `CanRun`, `TryBegin()`, `IsRunning`, `IsDetectionActive`, `Cancel()`의 공통 계약이다. 개별 연출은 `ExecuteEvent()`, 취소 정리는 `OnCancelled()`에서 구현한다.
- `MotherDoorVisitEvent`: 발걸음 재생, 문과 엄마의 방문 순서, 발각 구간을 관리한다.
- `MotherDoorRushEvent`: 같은 문 방문 경고 뒤 문 앞에서 뜸을 들이고, 빠르게 왕복하며 짧게 관찰하는 별도 이벤트다.
- `MotherWindowPeekEvent`: 노크 두 번, 무음 창문 개폐, 수평으로 들이미는 상체·얼굴과 발각 구간을 관리한다.
- `MotherWindowScareEvent`: 같은 노크와 간격으로 빈 창문을 열고, 완전 개방 뒤 1초 유지 후 닫는다. 엄마 등장과 발각은 없다.
- `MotherClosetVisitEvent`: 옷장 소리 세 번, 두 문짝 개폐, 침대 앞 돌진과 방문 퇴장을 관리한다.
- `MotherClosetScareEvent`: 옷장 소리 네 번과 빈 옷장 개폐만 제어하며, 엄마를 표시하거나 발각시키지 않는다.
- `MotherComputerScareEvent`: 기존 컴퓨터 경고 뒤 의자를 목표 위치로 부드럽게 왕복시킨다. 엄마를 표시하거나 발각시키지 않는다.
- `MotherCeilingVisitEvent`: 발소리 뒤 책장 위에서 작게 나타나 성장하고, 컴퓨터의 기는 자세를 뒤집어 천장을 이동한 뒤 침대 앞에 내려와 관찰하고 방문으로 퇴장한다.
- `MotherFootstepsOnlyEvent`: 같은 발걸음을 끝까지 재생 → 1초 대기 → 같은 발걸음을 다시 끝까지 재생한다. 엄마와 문을 제어하지 않고 발각 판정은 항상 꺼져 있다.
- `MotherActorController`: 모델의 이동·회전과 Animator를 제어한다. 이동 중 `Speed`에 실제 이동 속도(m/s)를 넣어 블렌드 트리가 걷기(일반 1.2)·달리기(돌진)를 고른다. `Animator.speed`는 일반 방문 0.45배, 돌진은 이벤트가 전달한 속도이며 관찰·자세·취소 뒤에는 1배로 복원한다. `LookAt`은 제자리에서 부드럽게 돌고, `PlayPose`/`SetPoseProgress`로 Peek·GetUp 자세에 들어간다. Root Motion은 사용하지 않는다. 자세한 구성은 아래 [엄마 애니메이션](#엄마-애니메이션)을 따른다.
- `DoorController`: 기존 문 회전 API를 재사용한다.
- `WindowController`: 창짝의 위치와 열림 정도를 관리한다. 개폐 시간은 이벤트의 Inspector 설정에서 전달한다.
- `MotherAppearance` / `MotherAppearanceProfile`: 모든 엄마의 공통 어두운 외형을 관리한다. 원본 머티리얼의 색·텍스처·알파는 보존하고 인스턴스의 색과 광택을 조절한다.
- `MiniGameManager`: Shift 숨김 상태를 제공하고 게임오버·전체 재시작을 담당한다. `GameOverTriggered`와 `GameFinished`를 받으면 Director가 진행 중 이벤트와 다음 타이머를 취소한다.
- `MainGameDeveloperTools`: Editor와 Development Build의 개발자 도구 표시·버튼 상태만 관리한다. 버튼의 실제 동작은 Director와 MiniGameManager의 공통 API에 위임한다.
- `MainGameCameraLookController`: MainGame 카메라의 시선만 제어한다. 미니게임이 숨겨지면 상하좌우 방향키와 중앙 고정 마우스 입력을 받는다.
- `MotherJumpscare`: 엄마 발각(`CaughtByMother`) 게임오버에만 게임오버 화면 위에 짧은 점프스케어를 보여 준다. 매니저의 `GameOverTriggered`를 구독할 뿐 게임오버 판정·Retry 흐름은 바꾸지 않는다. 아래 [발각 점프스케어](#발각-점프스케어)를 참고한다.
- `MainGameHeartbeat`는 게임기를 숨겼을 때 `Heartbeat_Fast`를 반복하고 Director의 발각 구간에 따라 음량을 조절한다.
- `MotherLivesDepletedScene`: 목숨 소진(`LivesDepleted`) 게임오버에만 게임기를 내리친 소리에 엄마가 문을 열고 들어오는 짧은 장면을 보여 준다. 아래 [목숨 소진 장면](#목숨-소진-장면)을 참고한다.
- `PlayerDrowsiness` / `FallAsleepScene`: 게임기를 내린 동안 차오르는 졸음 게이지와, 가득 차 잠들었을 때(`FellAsleep`) 눈을 깜빡이다 잠드는 장면이다. 아래 [졸음 게이지와 잠드는 장면](#졸음-게이지와-잠드는-장면)을 참고한다.
- `GameOverCauseScreen`: 게임오버 화면에 이 판이 끝난 이유(어떤 엄마 등장에 들켰는지, 어느 미니게임에서 목숨을 다 잃었는지, 잠들었는지)를 보여 주고 잠시 뒤 다음 일차로 넘긴다. 아래 [게임오버 원인 화면](#게임오버-원인-화면)을 참고한다.
- `GameOverSummary`, `DayTransitionClock`, `DetectionWarningVignette`, `HallwayDoorLight`: 게임오버 요약·일차 시계·발각 경고·문틈 불빛 연출이다. 모두 기존 상태를 읽기만 하고 판정·흐름을 바꾸지 않는다. 아래 [게임오버·경고 연출](#게임오버경고-연출)을 참고한다.

## 일차 표시와 시작 전환

MainGame 하이어라키의 `DayTransitionCanvas`에는 검은 `BlackBackground` Image와 중앙의 흰 `DayText` TextMeshPro를 미리 배치한다. 글씨는 `Galmuri11 SDF`를 사용하고, `MainGameDayTransition`의 CanvasGroup 알파로 배경과 글씨가 함께 사라진다. 편집 화면은 가리지 않도록 Canvas는 저장 시 꺼 두며 런타임 Awake에서 첫 화면 전에 표시한다.

첫 MainGame 진입은 `1일차`, 전체 게임오버 후 Retry 또는 R로 재시작하면 `2일차`, `3일차` 순서다. `MiniGameManager.RestartMainGame()`의 중복 요청 가드 뒤에서만 번호를 증가시키므로 버튼 연타로 건너뛰지 않는다. 목숨이 남은 미니게임 로컬 재도전은 일차를 바꾸지 않는다. 앱의 새 실행과 로비의 `MenuManager.NextScene()`으로 새 게임을 시작할 때는 1일차로 초기화한다. 디스크 저장이나 날짜 변경과는 무관한 실행 세션의 회차다.

`DayTransitionCanvas → Main Game Day Transition`에서 `Hold Seconds`(기본 1초)와 `Fade Seconds`(1.5초)를 조절한다. `MiniGame00`을 검은 화면 뒤에서 준비한 뒤 유지 시간을 세고 페이드아웃한다. 유지·페이드 중에는 시작 R, 시작 버튼, 개발자 도구와 엄마 이벤트를 대기시키며, 완료 후 준비 화면의 원래 키보드 입력을 복원한다. `MiniGameManager.IsTransitioning`은 씬 로드와 이 연출·입력 복원까지 포함하므로 초기화 대기는 이 속성을 사용한다. 전역 Time.timeScale은 변경하지 않는다.

## 로비 난이도 선택

로비의 `게임 시작`은 옆의 난이도 선택(`<` 이름 `>`)을 펼친다. 왼쪽(`DifficultyLeftButton`, `PreviousDifficulty`)은 한 단계 낮추고 오른쪽(`DifficultyArrowButton`, `NextDifficulty`)은 높여 `보통 → 어려움 → 하드코어` 순서로 바꾼다. 그 방향으로 더 바꿀 수 없으면 화살표 글자·클릭을 꺼 숨긴다(이름 위치는 그대로). 이름 색은 보통 기존색, 어려움 분홍, 하드코어 빨강(`TitleScreen`의 `Hard/Hardcore Label Color`). 난이도 문구 자체를 클릭하면 기존 검은 페이드와 1일차 화면을 거쳐 시작한다. `TitleCanvas/MainMenu/StartRow/DifficultySelector`에 버튼과 화살표를 미리 저장하며 추가 Image는 없다. 설정·크레딧을 열거나 Esc를 누르면 선택 UI를 접는다. `TitleScreenBuilder`로 로비를 다시 생성해도 이 구조와 버튼 연결이 유지된다.

- **보통**: MainGame 씬의 기존 Director·각 이벤트 설정을 그대로 사용한다. 현재 저장된 주기는 30~120초, 2개 클리어당 감소량은 1초·4초다. 코드의 새 컴포넌트 기본 감소량(0.5초·1초)과 구분한다.
- **어려움**: Project 창의 `Assets/Settings/MainGame/HardDifficulty.asset`을 선택해 Inspector에서 조절한다. `MainGameEvents/Main Game Event Director/Hard Difficulty Profile`에도 같은 에셋이 연결되어 있다. 주기·클리어당 단축·반복 확률 감소와 열 이벤트의 경고·대기·관찰·연출 시간을 한곳에서 설정한다. 변경값은 다음 MainGame 진입 또는 전체 Retry에 반영된다.
- **하드코어**: 엄마 이벤트는 어려움과 같은 `HardDifficulty.asset`을 쓰고 목숨만 1개다.
- **목숨**: 매니저의 `Starting Lives`(보통 4)·`Hard Starting Lives`(3)·`Hardcore Starting Lives`(1)에서 정한다. 하트 HUD는 4칸을 두고 이번 난이도의 시작 목숨 칸만 표시한다(`StartingLives` 조회).
- `MainGameDifficultySession`은 이번 실행의 선택만 보관한다. Retry는 난이도를 유지하고 새 앱 실행은 보통으로 초기화한다. 로비는 매번 보통 선택부터 표시한다. 미니게임 종류·규칙·R 시작·목표 18회는 난이도와 무관하다.

어려움의 현재 저장된 초기 대기는 15~60초이며 2개 클리어마다 0.5초·4초씩 줄어든다. 소리 자체의 길이는 유지하고 소리 종료 뒤 대응 시간을 줄인다. 문 방문 발각 유예는 0.6초, 돌진 방문은 0.5초다. 일반 문 방문 관찰은 5~8초, 창문·옷장·컴퓨터 등장은 2.5초이며 천장 등장은 아래 전용 설정을 사용한다.

| 이벤트 | 보통 초기 가중치 | 어려움 초기 가중치 |
| --- | ---: | ---: |
| 문 방문 | 28 | 25 |
| 문 돌진 방문 | 7 | 15 |
| 창문 등장 | 10 | 15 |
| 옷장 등장 | 10 | 12 |
| 컴퓨터 등장 | 10 | 13 |
| 천장 등장 | 10 | 10 |
| 발소리만 | 8 | 4 |
| 빈 옷장 | 7 | 2 |
| 빈 창문 | 5 | 2 |
| 빈 컴퓨터 | 5 | 2 |

두 목록의 합은 각각 100이다. 최초 추첨 기준 실제 엄마 등장은 보통 75%, 어려움 90%다. 이후에는 현재 두 난이도에 저장된 발생 시 5%p 감소와 최소 1% 규칙을 적용하므로 합계 비중은 변할 수 있다(새 컴포넌트의 코드 기본 감소량은 4%p). 안전한 네 이벤트는 어려움에서도 엄마 등장이나 발각을 추가하지 않는다.

Director의 `Awake`는 첫 예약 전에 어려움 프로필을 실행 인스턴스에만 복사한다. 원본 씬·프로필 에셋을 런타임에 저장하지 않는다. 새 이벤트는 기존처럼 Director 목록에 등록하고, 어려움 프로필의 가중치 목록에 클래스명과 가중치를 추가한다. 시간 조정이 필요하면 프로필에 해당 설정 그룹을 추가하고 이벤트의 `ApplyDifficulty`를 구현한다. 미등록 종류는 씬 가중치와 시간을 보존하므로 기존 확장 경로가 끊기지 않는다.

## 다음 이벤트 대기 시간

MainGame 씬의 `MainGameEvents` 오브젝트에서 `Main Game Event Director → Next Event Delay (Seconds) → Interval Seconds`로 기본 범위를 설정한다. X는 최소, Y는 최대 시간(초)이며 저장된 기본값은 30~120초다.

같은 컴포넌트의 `미니게임 2개 클리어당 감소량 (초)`에서 `Minimum Delay Reduction`(최소 시간 감소량)과 `Maximum Delay Reduction`(최대 시간 감소량)을 각각 설정한다. 기본값은 0.5초·1초이며, 0을 입력한 쪽은 클리어에 따른 단축을 적용하지 않는다. 음수는 0으로 보정한다.

`MiniGameManager.CurrentClearedCount`의 누적 성공 수를 기준으로 2개마다 설정한 감소량을 적용한다. 기본 설정의 경우 2~3개 클리어 시 29.5~119초, 4~5개 클리어 시 29~118초다. 이벤트가 완전히 끝난 뒤 다음 대기를 예약할 때 적용하고 이미 진행 중인 대기는 유지한다. 기본 설정을 직접 변경하지 않으므로 전체 재시작으로 성공 수가 초기화되면 원래 범위로 돌아간다. 최소 시간은 0초 이상, 최대 시간은 최소 시간 이상으로 보정한다.

## 문 방문 순서

```text
누적 클리어 수로 보정한 대기 (최초 30~120초)
→ Step_Walk 실제 재생 종료
→ 1초 대기
→ Door_7 열기 시작
→ 완전히 열린 뒤 문 밖에서 플레이어 침대 옆까지 이동
→ 플레이어를 바라보며 4~7초 관찰
→ 경로를 따라 문 밖으로 완전히 퇴장
→ 문 완전히 닫기
→ 이벤트 완료, 누적 클리어 수로 보정한 다음 대기 시작
```

발각 구간은 **문 열기 시작 + 1초부터 문이 완전히 닫힐 때까지**다. 문 애니메이션 완료 후 1초를 세지 않는다. 엄마 모델이 이미 밖으로 나갔어도 문이 닫히는 중에 게임기를 표시하면 발각된다. 현재 판정은 기획상 시간 구간으로 처리하며 시야 Raycast를 사용하지 않는다.

Director의 `LateUpdate`는 매니저가 `Update`에서 반영한 `IsMiniGameHidden`을 확인한다. Tab으로 정지한 화면도 보이면 발각된다. Shift를 누른 채 다음 미니게임으로 넘어가도 숨김 상태를 유지한다.

## 이벤트 선택 확률

MainGame의 `MainGameEvents`를 선택하고 `MainGameEventDirector → 이벤트별 선택 가중치`에서 이벤트 참조와 가중치를 함께 설정한다.

| 이벤트 | 기본 가중치 | 시작 확률 |
| --- | ---: | ---: |
| MotherDoorVisit | 28 | 28% |
| MotherDoorRush | 7 | 7% |
| MotherWindowPeek | 10 | 10% |
| MotherClosetVisit | 10 | 10% |
| MotherComputerVisit | 10 | 10% |
| MotherCeilingVisit | 10 | 10% |
| MotherFootstepsOnly | 8 | 8% |
| MotherClosetScare | 7 | 7% |
| MotherComputerScare | 5 | 5% |
| MotherWindowScare | 5 | 5% |

기본 가중치 기준으로 엄마가 등장하는 앞의 여섯 이벤트 합계는 75%다. 이 표는 초회 고정 방문과 발생 이력을 반영하기 전의 무작위 추첨 기준이다. 안전한 연출의 나머지 25%는 발소리 8%, 빈 옷장 7%, 빈 창문 5%, 컴퓨터·의자 5%로 배분한다. 진행 중에는 아래의 발생 확률 감소에 따라 두 합계도 변한다.

- 가중치 합이 100이 아니어도 유효 항목의 비율로 계산한다. 변경은 다음 추첨부터 적용한다.
- 가중치 0, 비활성, 필수 참조가 없는 이벤트는 선택에서 제외한다. 확률은 남은 유효 항목의 합을 기준으로 계산한다.
- 기존 단순 `Events` 목록을 가진 씬은 참조를 기본 가중치 1로 한 번만 이전한다. 이미 설정된 새 목록의 가중치는 보존한다.
- 매 도전(1일차·Retry 후 n일차)의 첫 자동 이벤트와 `다음 이벤트 즉시 실행`은 일반 문 방문으로 고정한다. 첫 대기 시간은 기존 설정을 유지하며, 보통·어려움 모두 같은 규칙이다. 이 첫 방문만 일반 문 방문의 가중치 0도 무시한다.
- 문 방문이 실제로 시작됐을 때 초회를 완료하고 발생 횟수·확률 감소를 평소처럼 기록한다. 실행할 수 없으면 다른 종류로 바꾸지 않고 재예약하며 초회를 소모하지 않는다. 두 번째부터는 기존 현재 확률로 추첨한다.
- 개발자 도구의 지정 실행은 선택한 종류를 그대로 실행한다. 일반 문 방문을 지정해 성공하면 초회 완료로 인정하며, 다른 종류를 지정한 경우에는 첫 자동 문 방문 보장을 유지한다. 같은 일차의 컴포넌트 재활성화·타이머 재예약은 초회 상태를 초기화하지 않는다.

### 이미 발생한 이벤트의 확률 감소

`MainGameEvents → Main Game Event Director → Event Repeat Probability`에서 다음 값을 설정한다.

- `Probability Reduction Percent`: 실제 실행 성공마다 줄이는 퍼센트포인트. 기본 4이며 38%인 이벤트가 발생하면 다음 확률은 34%가 된다. 0이면 감소하지 않는다.
- `Minimum Event Probability Percent`: 실행 가능한 각 이벤트의 최소 실제 확률. 기본 1%다. 가중치 0과 비활성·미설정 이벤트는 계속 추첨에서 제외한다.

줄어든 확률은 다른 후보의 현재 비율에 따라 나눠 합계 100%를 유지한다. 따라서 다른 이벤트의 발생으로 한동안 선택되지 않은 이벤트의 확률은 다시 올라갈 수 있다. 후보가 하나뿐이면 100%이며, 최소 확률을 너무 높게 지정한 경우에는 `100 / 후보 수`까지 보정한다.

`이벤트별 선택 가중치`의 각 항목에서 `Current Probability Percent`와 `Occurrence Count`로 다음 확률과 누적 발생 횟수를 확인한다. 이 두 값은 실행 중 자동 갱신되는 조회용이다. 기본 가중치를 직접 깎지 않으므로 전체 MainGame 재시작 시 원래 확률과 횟수 0으로 돌아간다. Inspector 설정이나 실행 가능한 후보가 바뀌면 다음 추첨에서 현재 설정과 누적 이력으로 다시 계산한다.

자동 실행과 개발자 지정 실행 모두 `TryBegin()`이 성공한 경우에만 기록한다. 실패한 요청·확률 조회·취소만으로는 차감하지 않으며, 이미 시작한 이벤트를 중단해도 발생 이력은 유지한다.

## 문 앞에서 뜸을 들인 뒤 돌진하는 방문

`MainGameEvents/MotherDoorRush`의 `MotherDoorRushEvent`는 별도 추첨 항목이며, 일반 방문의 문·엄마 모델·발소리 AudioSource·진입/퇴장 경로를 공유한다. UI나 엄마 모델을 추가로 생성하지 않는다.

```text
Step_Walk 실제 재생 종료 → 1초 대기 → 기존 속도로 Door_7 열기
→ 문이 완전히 열린 뒤 1초 뜸 들이기
→ 빠르게 침대 옆까지 접근 → 플레이어를 바라보며 1초 관찰
→ 같은 속도로 문 밖까지 퇴장 → 문 완전히 닫기 → 다음 이벤트 대기
```

Inspector의 `돌진 전 대기 시간 (초)`와 `관찰 시간 (초)`는 각각 기본 1초다. `돌진 이동 속도`는 기본 8.25이며 진입·퇴장 모두에 적용한다. `Run 재생 속도`는 MainGame에서 3배다(스크립트 기본값 1). 8.25 m/s로 달릴 때 발이 덜 미끄러지도록 고른 값이며, 조절 기준은 [엄마 애니메이션](#엄마-애니메이션)을 따른다. 이동 속도와 애니메이션 속도는 `FollowPath`의 이번 호출에만 전달하므로, 일반 방문의 기본 1.2 및 0.45배를 변경하지 않는다.

발각은 일반 문 방문과 동일하게 **문이 열리기 시작한 뒤 1초부터 완전히 닫힐 때까지**다. 문 앞에서 뜸을 들이는 동안도 위험하며 공통 `CaughtByMother`와 기존 `Retry?` 화면을 사용한다. 개발자 즉시 실행·게임오버·목표 달성·씬 종료는 현재 코루틴을 취소하고 소리·배우·문·애니메이션 속도를 정리한다.

## 천장 등장

`MainGameEvents/MotherCeilingVisit`는 문 쪽의 전용 3D AudioSource로 `Step_Walk`를 끝까지 재생하고 `After Footsteps Delay` 뒤 등장한다. 들어올 때 방문은 닫힌 채 유지한다. `CeilingVisitWaypoints/AboveBookshelf`에서 원래 크기의 0.001배로 보이기 시작하는 순간부터 발각되며 `Grow Seconds` 동안 정상 크기로 커진다. `ComputerCrawlPose`를 공유하고, 음수 스케일 대신 루트의 로컬 앞쪽을 천장으로 향하게 회전해 팔·다리로 천장을 짚는다.

`CeilingTurn → AboveBedside`는 천장 이동 지점이다. `Crawl Seconds`는 전체 경로 시간이며 지점 사이 거리에 비례해 나눈다. 각 지점의 Transform으로 위치와 거꾸로 된 자세를 조절한다. 현재 루트 높이는 3m이고 천장 아래 표면은 3.9m이며, 1.5배 모델의 움직이는 손끝까지 천장 아래에 들도록 배치했다. 내려올 때는 먼저 몸을 낮추고 후반에 GetUp 자세와 정상 회전으로 전환한다. 착지·관찰 위치는 다른 문 방문과 같은 `DoorVisitWaypoints/Bedside`다.

| 설정 | 보통 (초) | 어려움 (초) |
| --- | ---: | ---: |
| 발소리 종료 후 등장 대기 | 1 | 0.6 |
| 성장 | 1 | 0.7 |
| 천장 전체 이동 | 4.5 | 3 |
| 하강 | 1.2 | 0.8 |
| 침대 앞 관찰 | 2 | 1.5 |

보통은 위 이벤트 컴포넌트의 Inspector, 어려움은 `HardDifficulty.asset → 천장 등장`에서 설정한다. 기는 동작 재생 배율은 보통 1·어려움 1.25, 퇴장 이동 속도는 1.8·2.4다. 문 개폐는 기존 `DoorController`를 공유한다. 관찰 뒤 `ExitDoorWait`에서 문이 완전히 열릴 때까지 기다린 후 `InsideDoor → Doorway → OutsideDoor`로 나가며 문이 완전히 닫혀야 안전해진다.

새 이벤트의 초기 비중 10%는 보통·어려움 모두 일반 문 방문에서 10%p씩 가져왔다. 개발자 도구 `방문 이벤트 · 지정 실행 → 천장 등장 즉시 실행`으로 재현한다. 새 UI Image는 만들지 않았다. 게임오버·강제 교체·씬 종료 시 소리, 관절, 원래 크기·위치·회전을 복원해 공용 엄마가 작거나 뒤집힌 상태로 다음 이벤트에 남지 않도록 한다.

## 옷장 등장

`MainGameEvents/MotherClosetVisit`에 옷장 위치의 3D AudioSource와 `Closet_Sound`를 연결했다. 앞의 두 소리는 AudioSource 음량의 75%로 재생하며, 첫 소리가 끝난 뒤 `Quiet Sound Interval`(기본 0.5초)을 기다린다. 두 번째 소리가 끝나면 `Reveal Delay`(1초) 뒤 세 번째 소리를 원래 음량으로 재생하면서 옷장을 열고 엄마를 표시한다.

문틈으로 엄마가 보이면 `Before Rush Delay`(0.5초)를 세기 시작한다. 이 시간이 지나고 문짝이 열린 뒤 엄마가 침대 앞으로 달려가 `Watch Seconds` 동안 멈춘다(MainGame 2초, 스크립트 기본 1초). 달리기는 돌진 방문과 같이 `Rush Move Speed` 8.25, `Rush Playback Speed` 3배다. 엄마가 침대 앞을 떠날 때 옷장 문짝이 닫히기 시작한다. 엄마는 방문 앞에서 방문을 열고 나간다. 발각은 옷장 문틈으로 엄마가 보일 때부터 방문을 완전히 닫을 때까지다.

`Map/Wardrobe`의 `ClosetDoors`에서 문짝의 열림 각도와 개폐 시간을 조절한다. `MainGameEvents/ClosetVisitWaypoints`의 `InsideCloset`은 등장 지점이고 `ClosetThreshold`는 옷장에서 방으로 나오는 지점이다. 개발자 도구의 `옷장 등장 즉시 실행`으로 재현할 수 있다.

옷장·컴퓨터 등장은 `DoorVisitWaypoints/ExitDoorWait`에서 방문이 완전히 열릴 때까지 기다린 뒤, `InsideDoor → Doorway → OutsideDoor`로 퇴장한다. `ExitDoorWait`는 기존 `InsideDoor`보다 방 안쪽으로 0.8m 떨어져 있어 1.5배 엄마 모델이 문 회전 범위에 걸리지 않는다. 대기 위치를 조정하려면 이 빈 오브젝트의 Transform을 옮긴다. 일반 문 방문·돌진의 기존 `InsideDoor`와 침대 앞 정지 위치는 변경하지 않는다.

## 빈 옷장 공포 연출

`MainGameEvents/MotherClosetScare`는 기존 `ClosetDoors` 문짝을 공유하고, 같은 옷장 위치에 별도의 3D AudioSource를 사용한다. 엄마 모델이나 UI Image는 추가하지 않는다. 게임기가 표시되어 있어도 `IsDetectionActive`는 항상 false다.

```text
Closet_Sound 75% 음량으로 끝까지 재생
→ Quiet Sound Interval 대기 → 같은 소리를 75% 음량으로 끝까지 재생
→ Before Open Delay 대기 → 원래 음량의 소리와 함께 빈 옷장 열기
→ 완전히 열린 뒤 Open Hold Seconds 대기 → 자연스럽게 닫기
→ 완전히 닫힌 뒤 After Close Delay 대기 → 원래 음량으로 마지막 소리 재생
→ 소리 재생 완료 후 이벤트 종료와 다음 이벤트 대기 예약
```

위 컴포넌트의 네 시간 값은 모두 Inspector로 조절한다. 처음 연결할 때 `Quiet Sound Interval`과 `Before Open Delay`는 기존 옷장 이벤트의 현재 값(0.5초·1초)을 복사하고 이후에는 독립적으로 조절한다. `Open Hold Seconds` 기본값은 1초, `After Close Delay`는 0.5초다. 문 개폐 속도는 기존 `ClosetDoors` 설정을 공유한다. 개발자 도구의 `빈 옷장 즉시 실행` 버튼으로 재현하며, 취소하면 소리를 멈추고 음량을 복원하며 공용 옷장을 즉시 닫는다.

## 컴퓨터 등장

`MainGameEvents/MotherComputerVisit`에서 `Noise Seconds`(1.5초) 동안 모니터 위치의 3D AudioSource로 `Computer_Noise`를 재생하고, 모니터의 화면 재질 슬롯만 회색으로 바꾼다. `M_ComputerWarningGray`는 MainGame의 RetroScreen 색조를 통과한 최종 화면 기준으로 보정한다. 경고가 끝나면 소리와 화면을 복원하고 엄마가 작은 크기(`Start Scale`)에서 공용 모델의 원래 크기까지 자라면서 책상 끝으로 기어 나온다. `Crawl Seconds`와 `Stand Seconds`로 기어 나오는 시간과 책상 앞 바닥에서 일어서는 시간을 조절한다. 일어서는 동안(`Standing`) 기는 자세의 가중치가 줄면서 생성 클립 `GetUp`(무릎 꿇고 숙인 자세 → 서기)이 같은 진행도로 재생된다. 침대 앞에서는 `Watch Seconds`(1초) 동안 관찰한 뒤 `Door_7`을 열어 나간다.

`MainGameEvents/ComputerVisitWaypoints`의 `MonitorOpening`, `DeskEdge`, `StandInFrontOfDesk`가 각각 등장, 기어 나오는 도착점, 바닥에 서는 위치와 회전을 결정한다. 침대 앞 위치는 다른 방문과 같은 `DoorVisitWaypoints/Bedside`를 사용한다. 발각 구간은 모델이 모니터에서 보이기 시작하는 순간부터 방문이 완전히 닫힐 때까지다. 취소 시 소리·모니터 화면·공용 배우의 크기와 관절·방문을 정리한다. 개발자 도구의 `컴퓨터 등장 즉시 실행`으로 재현할 수 있다.

## 컴퓨터 경고와 의자 이동 연출

`MainGameEvents/MotherComputerScare`는 기존 컴퓨터 등장 이벤트와 같은 모니터 Renderer·화면 슬롯·경고 재질·`Computer_Noise` 클립을 사용한다. 같은 모니터 위치에 별도 AudioSource를 두며 엄마와 방문은 제어하지 않는다. 게임기가 표시되어 있어도 발각 판정은 항상 false다.

`Noise Seconds`(기본 1.5초) 동안 모니터를 경고 화면으로 바꾸고 소리를 재생한다. 긴 시간으로 설정하면 소리를 반복해 지정 시간까지 유지한다. 화면과 소리가 원래 상태로 돌아오는 순간 `Map/Office Chair` 전체가 이동하기 시작한다. `Move Out Seconds`(0.35초)에 걸쳐 목표 지점에 도착하고, `Chair Hold Seconds`(0.5초)를 기다린 뒤 `Return Seconds`(0.35초)에 걸쳐 원위치로 돌아온다. 네 시간은 모두 Inspector에서 조절한다.

이동 목표는 `MainGameEvents/ComputerScareWaypoints/ChairMovedPosition`이다. Scene 뷰에서 이 빈 오브젝트를 옮기거나 Transform의 Position을 변경하면 의자가 이동할 위치와 거리를 조절할 수 있다. 초기 목표는 모니터에서 방 안쪽으로 0.4m 떨어진 위치다. 의자의 회전·크기는 바꾸지 않으며, 복귀 위치는 매 실행 직전의 의자 위치다.

개발자 도구의 `컴퓨터 연출 즉시 실행`으로 재현한다. 취소·게임 종료·씬 종료는 모니터 재질, 오디오 설정과 의자 위치를 즉시 복원하며, 정상 종료 시 의자 복귀가 끝나야 다음 이벤트 대기를 예약한다.

## 발소리만 들리는 연출

`MainGameEvents/MotherFootstepsOnly`에는 문 방문과 같은 `Step_Walk` 클립과 AudioSource 설정을 연결했다. 접근과 돌아가는 소리를 각각 원본 속도로 한 번 재생하며, 사이에 `Turnaround Delay` 1초를 기다린다. 실제 재생 종료를 기준으로 순서를 진행한다. 돌아가는 소리까지 끝난 뒤에야 다음 이벤트 대기를 예약한다.

돌아가는 소리는 Unity의 `AudioSource.volume`과 `Retreat Volume Curve`로 점차 작아진다. 커브의 X는 재생 진행률(0~1), Y는 원래 음량에 곱하는 배율이다. 기본값은 1→0이며 Inspector에서 감쇠 모양을 조절할 수 있다. 오디오 DSP 시계를 사용하고 클립 속도와 재생 길이는 유지한다. 접근 소리는 원래 크기로 재생하고, 정상 종료·취소 뒤에는 Inspector에서 설정한 음량을 복원한다.

이 이벤트는 게임기가 보이더라도 발각을 발생시키지 않는다. 엄마 모델과 Door_7의 활성 상태·위치·회전은 변경하지 않는다. 개발자 도구로 취소하거나 전체 게임이 종료되면 대기와 소리를 함께 정리한다.

## 창문 등장 순서와 조절 항목

대상은 침대 옆 `Map/wallWindowSlide`이며 책상 쪽 `wallWindowSlide (1)`은 제어하지 않는다. 아래 창짝 `windowBottom`을 위로 밀어 연다.

```text
Knock_Window 재생 종료
→ After First Knock Delay (기본 1초)
→ Knock_Window 재생 종료
→ After Second Knock Delay (기본 1초)
→ 효과음 없이 창문 열기 (기본 0.8초)
→ 완전히 열린 뒤 엄마 등장, 방 안으로 상체를 수평으로 들이미는 자세로 이동
→ Watch Seconds (기본 1초)
→ 창밖 자세로 물러나 숨김
→ 효과음 없이 창문 닫기 (기본 0.8초)
→ 완전히 닫힌 뒤 이벤트 완료, 다음 이벤트 대기
```

`MainGameEvents/MotherWindowPeek`의 `MotherWindowPeekEvent`에서 두 노크 뒤 대기 시간과 `Watch Seconds`를 각각 조절한다. `Window Open Seconds`와 `Window Close Seconds`는 소리와 독립된 개폐 시간이며 각각 기본 0.8초다. `Peek Transition Seconds`는 들이밀기·물러나기의 보간 시간이며 기본 0.35초다.

`WindowPeekWaypoints`의 `OutsideWindow`와 `PeekInside`가 위치·기울기를 결정한다. 상체 축을 수평으로 눕혀 얼굴이 화면에서 상체 왼쪽의 방 안 공간으로 나오게 배치했다. 현재 PeekInside 위치는 `(-0.65, 1.52, -3.2)`, 회전은 `(18, -57, -90)`도이며 시선은 침대의 플레이어 쪽이다. 하체는 창밖에 두고 기존 카메라 위치·시야각을 사용한다. 문 방문과 같은 `MotherActorController`를 사용한다. 창밖에 나타나는 순간 생성 클립 `Peek`(두 팔을 머리 위, 즉 방 안으로 뻗고 고개를 들어 침대를 보는 자세, 2초마다 손을 더듬는 반복)으로 들어가고 `BlendPose()`로 위치·기울기만 보간한다. 다음 문 방문의 ShowAt은 문 밖 지점의 정상 서 있는 자세로 복원한다.

발각은 **엄마가 표시되기 시작하는 Entering부터 창문이 완전히 닫힐 때까지**다. 경고·노크·여는 동안은 안전하고, 엄마가 사라진 뒤 닫히는 동안은 위험하다. 카메라 방향과 관계없이 기존 Shift 숨김으로 판정하며 공통 `CaughtByMother` 및 `Retry?`를 사용한다.

이 이벤트는 0.864초의 `Knock_Window`만 두 번 재생한다. `Open_Window`는 열기·닫기 어느 구간에서도 재생하거나 길이를 참조하지 않는다. 원본 오디오 파일은 프로젝트에 보존했다. 모든 시간은 MainGame 시간에 따르며 Tab 정지는 영향을 주지 않는다. 취소·게임오버·목표 달성 시 소리와 엄마를 숨기고 창문을 즉시 닫는다.

## 빈 창문 공포 연출

`MainGameEvents/MotherWindowScare`는 기존 창문 이벤트의 `Knock_Window`와 동일한 위치·음량·피치의 별도 AudioSource를 사용한다. 노크가 끝난 뒤 `After First Knock Delay`를 기다려 두 번째 노크를 재생하고, 종료 후 `After Second Knock Delay` 뒤 창문을 연다. 두 간격과 `Window Open Seconds`, `Window Close Seconds`는 처음 연결할 때 기존 창문 이벤트의 현재 설정을 복사하며 이후 별도로 조절할 수 있다.

공용 `WindowController`로 창문을 완전히 연 뒤 `Open Hold Seconds`(기본 1초)를 유지하고 무음으로 닫는다. 개폐 효과음과 엄마 모델을 사용하지 않으며 `IsDetectionActive`는 항상 false다. 완전히 닫힌 뒤 다음 이벤트 대기를 예약한다. 개발자 도구의 `빈 창문 즉시 실행`으로 재현하고, 취소하면 남은 노크·대기를 중단하고 음향 설정과 창문을 복원한다.

## 엄마의 공통 어두운 외형

`Assets/_Art/Settings/MotherDarkAppearance.asset`의 `Tint`(기본 RGB 0.15)와 `Maximum Smoothness`(기본 0.08)를 조절한다. `MotherRealistic`과 `Mother` 프리팹의 `MotherAppearance`가 같은 프로필을 참조하므로 모든 등장에 적용된다. MainGame의 공유 배우 인스턴스도 이 설정을 따른다.

색은 원래 피부·옷·머리 색에 곱하고, 눈·피부 등의 광택을 제한하며 발광 색을 검정으로 만든다. `MaterialPropertyBlock`을 사용하므로 원본 공유 머티리얼이나 텍스처를 변형하지 않는다. 알파 값과 눈썹·속눈썹의 클리핑은 유지한다. 편집 화면에서도 적용되며 비활성화·컴포넌트 제거 시 기존 PropertyBlock을 복원한다.

## 엄마 애니메이션

원본 Mixamo 클립은 `Mother_Idle`(6초 반복)과 제자리 `Mother_Run`(0.8초) 두 개뿐이라, 걷기·창문 들이밀기·일어서기를 Humanoid 근육 값으로 직접 만들어 쓴다. `Tools > Art > Build Mother Generated Animations`(`Assets/_Art/Editor/MotherAnimationBuilder.cs`)가 다음을 만든다. 다시 실행해도 같은 에셋을 덮어써 GUID와 컨트롤러 참조가 유지된다.

| 클립(`Assets/_Art/Animations/Mother/Generated/`) | 내용 | 사용 위치 |
| --- | --- | --- |
| `Mother_Walk` | Run 곡선을 1.1초 주기로 늘이고 진폭을 줄여 Idle 자세와 섞은 걷기 | 일반 문 방문·컴퓨터 등장의 이동 |
| `Mother_Peek` | 두 팔을 머리 위로 뻗고 목·고개를 든 자세, 2초 주기 손 움직임 | 창문 들이밀기(`Entering`~`Leaving`) |
| `Mother_GetUp` | 몸을 35도 숙이고 무릎 꿇은 자세 → Idle로 서기(1.2초). 각 키의 발이 바닥에 붙도록 몸 중심을 자동 보정 | 컴퓨터 등장의 `Standing` |

`Mother.controller` Base Layer:

- `Locomotion`(기본): `Speed` 1D 블렌드 트리. 0 = Idle, 1.2 = Walk, 4 이상 = Run. `MotherActorController`가 이동 중 실제 이동 속도를 넣는다.
- Walk의 블렌드 트리 배율은 도구가 클립의 실제 보폭 속도(배우 크기 1.5배 기준 약 1.24 m/s)를 재서, 일반 방문(`Animator.speed` 0.45, 1.2 m/s)에서 발 속도가 이동 속도와 같아지게 정한다. 일반 이동 속도나 0.45를 바꾸면 도구를 다시 실행한다.
- `Peek`·`GetUp`: 이벤트가 `PlayPose`로 들어간다. `GetUp`은 상태 속도 0이며 `SetPoseProgress`로 진행도를 지정한다. 다음 `FollowPath`나 `ShowAt`에서 `Locomotion`으로 돌아온다.

Run의 보폭 속도는 재생 1배에서 약 2.4 m/s다. 돌진·옷장 등장의 `Rush Playback Speed`는 8.25 m/s ÷ 2.4 ≈ 3.4배일 때 발 미끄러짐이 없고, Inspector 범위(최대 3)에 맞춰 3배로 두었다. 값을 낮추면 다리가 느려지는 대신 발이 더 미끄러진다.

`ComputerCrawlPose`는 `Crawling`·`Standing` 동안 팔·다리·머리 관절을 덮어쓴다. Animator가 그 프레임에 새로 쓴 자세를 기준으로 섞으므로 가중치가 줄면 `GetUp`이 드러나고, Animator가 화면 밖 컬링으로 갱신되지 않은 프레임에는 직전 기준을 써서 회전이 누적되지 않는다.

근육 부호는 이 모델에서 렌더링으로 확인한 값이다. Spine/Chest Front-Back +는 앞으로 숙임, Nod Down-Up +는 고개 듦, Arm Down-Up +는 팔 올림, Arm Front-Back −는 팔을 앞으로, Upper Leg Front-Back −는 허벅지를 앞으로, Lower Leg/Forearm Stretch −는 굽힘이다. Humanoid는 척추를 굽혀도 몸통 기준 회전을 유지하려고 골반을 반대로 기울이므로, 상체 전체를 숙일 때는 도구의 `BodyPitch`(RootQ)를 쓴다.

## 씬에서 조절할 항목

- `MainGameEvents`: 매니저 참조, 이벤트 목록, 대기 범위.
- `MotherDoorVisit`: 문·배우·Step_Walk AudioSource/Clip, 진입·퇴장 경로, 관찰 대상, 소리 뒤 대기와 발각 유예, 관찰 범위.
- `MotherDoorRush`: 공유 문·배우·경로 참조, 돌진 전 대기·관찰 시간, 왕복 이동 속도와 Run 재생 속도.
- `MotherActor`: 모델/Animator 참조, 이동 속도, 이동 중 회전 속도, 제자리 회전 속도(`Look Turn Speed`, 기본 360도/초), 일반 이동의 Animator 재생 속도(0.45).
- `DoorVisitWaypoints`: 문 밖, 문턱, 문 안, 방 통로, 침대 옆, 플레이어 시선 목표. 방 배치를 바꾸면 경로가 가구와 겹치지 않도록 함께 조정한다. 지점의 높이는 발이 닿을 바닥 높이로 맞춘다.
- 침대 앞 정지 위치는 `MainGameEvents/DoorVisitWaypoints/Bedside`의 `Transform → Position`이다. 일반 방문·돌진 방문·옷장 등장·컴퓨터 등장이 이 지점을 공유한다. 특정 이벤트만 옮기려면 별도 지점을 만들어 해당 이벤트의 `Entry Path` 또는 `Approach Bed Path` 마지막 항목에 연결한다.

엄마 프리팹 인스턴스는 편집 시 비활성으로 저장하고 이벤트가 시작할 때 표시한다. 두 엄마 프리팹에는 공통 외형 컴포넌트를 연결했으며 이동·방문 자세는 씬의 지점으로 구성한다. `Mother.controller`의 Base Layer는 아래 생성 도구가 다시 만든다.

Inspector의 `Interval Seconds`와 **문 방문 이벤트의** `Watch Seconds`는 **X=최소, Y=최대(초)**다. 두 값을 같게 설정하면 고정 시간이다. 창문 이벤트의 `Watch Seconds`는 단일 시간이다. 이벤트 간격 변경은 다음 대기 예약부터, 관찰 시간 변경은 다음 관찰 구간부터 반영된다. 음수와 역전된 범위는 Inspector에서 보정한다.

## 개발자 도구

MainGame의 `DeveloperToolsCanvas`에 미리 배치한 텍스트 버튼 UI다. 사용자가 추가한 배경 스타일을 유지하며, 실행·Retry 직후에는 상단 버튼과 패널을 모두 숨긴다. MainGame에서 `P`를 누르면 UI 전체가 열리고, 다시 `P` 또는 `[개발자 도구]` 버튼을 누르면 숨겨진다. 루트는 활성 상태여서 숨긴 뒤에도 P 입력을 받는다. 패널이 열린 동안 커서를 풀어 클릭할 수 있으며, UI를 열어도 게임과 엄마 이벤트는 계속 진행된다. 새 버튼도 기존 텍스트 버튼을 복제하며 별도 Image는 사용하지 않는다.

MainGame의 기존 `EventSystem`은 **씬 최상위**에 둔다. 숨길 수 있는 테스트 Canvas `UIsRoot` 아래에 두면 Canvas 비활성화와 함께 입력 모듈도 꺼져, 다른 Canvas의 개발자 도구·Retry 버튼까지 클릭되지 않는다. Canvas의 표시 상태와 입력 시스템 수명을 분리하고, Additive 미니게임의 EventSystem은 기존 매니저 정책대로 비활성화해 활성 시스템을 하나로 유지한다.

| 버튼 | 동작 |
| --- | --- |
| 다음 이벤트 즉시 실행 | 진행 중인 이벤트의 소리·이동·문 연출을 취소하고, 등록된 이벤트 중 하나를 즉시 무작위 실행한다. 현재 이벤트와 같은 종류가 다시 선택될 수도 있다. |
| 문 방문 즉시 실행 | 현재 연출을 취소한 뒤 일반 문 방문을 확정 실행한다. |
| 돌진 방문 즉시 실행 | 현재 연출을 취소한 뒤 문 앞에서 뜸을 들이고 달려오는 방문을 확정 실행한다. |
| 창문 등장 즉시 실행 | 현재 연출을 취소한 뒤 침대 옆 창문 등장 연출을 확정 실행한다. |
| 옷장 등장 즉시 실행 | 현재 연출을 취소한 뒤 옷장 등장과 방문 퇴장을 확정 실행한다. |
| 컴퓨터 등장 즉시 실행 | 현재 연출을 취소한 뒤 컴퓨터 모니터 등장과 방문 퇴장을 확정 실행한다. |
| 발소리만 즉시 실행 | 현재 연출을 취소한 뒤 발소리만 들리는 안전한 연출을 확정 실행한다. |
| 플래피버드 미니게임 시작 | 현재 Additive 미니게임을 정리하고 MiniGame02를 새로 로드한다. R 입력 전에는 Ready 상태다. |
| 스네이크 미니게임 시작 | 현재 Additive 미니게임을 정리하고 MiniGame01을 새로 로드한다. 같은 스네이크를 선택해도 새 인스턴스로 교체한다. |
| 공룡 미니게임 시작 | 현재 Additive 미니게임을 정리하고 MiniGame04를 새로 로드한다. R 입력 전에는 Ready 상태다. |
| 좌우 분류 미니게임 시작 | 현재 Additive 미니게임을 정리하고 MiniGame03을 새로 로드한다. R 입력 전에는 Ready 상태다. |

- 미니게임 교체는 목숨·누적 클리어 수·엄마 이벤트를 유지한다. Tab 정지는 이전 컨트롤러와 함께 정리하고 새 게임은 시작 대기로 들어간다.
- Shift를 누른 상태라면 새 미니게임도 기존 숨김 정책을 따른다.
- 전환 중 중복 미니게임 요청을 받지 않는다. 게임오버·목표 달성 후에는 도구를 사용할 수 없다.
- `UNITY_EDITOR || DEVELOPMENT_BUILD` 조건에서만 표시·실행한다. 일반 빌드에서는 UI 루트를 숨기고 개발용 미니게임 전환 API도 요청을 거부한다.
- 이벤트 즉시 실행 API는 `MainGameEventDirector.TryRunNextEventImmediately()`, 개발용 지정 미니게임 전환 API는 `MiniGameManager.TryLoadMiniGameForDevelopment(string)`이다. UI에서 직접 씬을 로드하거나 목숨을 초기화하지 않는다.
- 이벤트별 지정 실행은 `MainGameDeveloperTools.RunEventImmediately(MainGameEventBase)` → `MainGameEventDirector.TryRunEventForDevelopment(MainGameEventBase)`로 연결한다. 확률이 0이어도 실행하며 기본 가중치·미니게임·목숨·클리어 수는 변경하지 않는다. 같은 이벤트를 다시 누르면 취소 후 처음부터 시작한다. 실제 시작에 성공하면 일반 실행과 똑같이 발생 이력과 다음 확률 감소를 반영한다.
- 지정 대상은 Director 목록에 등록되어 있고 활성 상태이며 필수 참조가 유효해야 한다. 잘못된 대상은 현재 이벤트를 취소하지 않는다. `CanRunEventForDevelopment`로 버튼 활성 상태도 같은 조건에 맞추며 일반 배포 빌드·게임오버·목표 달성 이후에는 지정 실행을 거부한다.
- 새 지정 버튼을 추가할 때는 `ToolsPanel`에 텍스트 버튼을 배치하고 `Event Shortcuts`에 버튼·이벤트를 등록한다. Button OnClick은 `RunEventImmediately`에 해당 이벤트를 Object 인자로 저장한다. 이벤트 타입별 메서드나 분기문을 추가하지 않는다.
- 클릭 검증은 Button.onClick이나 ExecuteEvents 직접 호출만으로 끝내지 않는다. `MainGameDeveloperToolsTests`의 Mouse 테스트는 실제 입력 액션·InputSystemUIInputModule·EventSystem을 거쳐 메뉴, 기존 테스트 UI, Retry와 재시작 후 클릭까지 확인한다.

## 이벤트 추가

1. `MainGameEventBase`를 상속한 새 컴포넌트를 만든다. 한국어 개발자 주석을 포함한다.
2. `CanRun`에서 Inspector 필수 참조를 검사하고, `ExecuteEvent`에서 해당 연출이 완전히 끝날 때까지 기다린다.
3. `IsDetectionActive`에 그 이벤트만의 발각 구간을 반환한다. 문이나 엄마가 없는 이벤트도 가능하며 항상 `false`인 연출도 등록할 수 있다.
4. `OnCancelled`에서 소리·이동·문 등 해당 이벤트가 사용한 자원을 정리한다. 취소 시 성공·실패 결과를 새로 보내지 않는다.
5. 씬에 배치하고 Director의 `이벤트별 선택 가중치` 목록에 연결하고 비중을 설정한다. Director에 이벤트 타입별 분기문을 추가하지 않는다.

엄마가 등장하는 이벤트는 `MotherActorController`를 공유한다. 다른 등장 방법도 개별 이동 지점과 발각 구간을 가진 이벤트로 추가하면 된다. Director가 한 번에 한 이벤트를 실행한다.

## 입력

| 입력 | 미니게임 화면 | 미니게임 진행 | 엄마 이벤트 |
| --- | --- | --- | --- |
| 없음 | 표시 | 진행 | 진행 |
| Tab | 표시 | 정지 | 진행 |
| Shift만 유지 | 숨김 | 진행 | 진행 |
| Tab으로 정지 후 Shift 유지 | 숨김 | 정지 | 진행 |

Shift를 놓으면 화면이 돌아오고 기존 Tab 상태를 유지한다. 숨긴 동안에는 Tab 전환을 받지 않는다. 전역 `Time.timeScale = 0`은 기존 MainGame 게임오버에서만 사용한다.

미니게임은 R로 시작하거나 재도전한다. 전체 게임오버 화면에서 R과 `Retry?` 클릭은 모두 MainGame을 다시 로드한다. 화면 전환 전에 누른 R은 놓고 다시 눌러야 한다. 플레이 중 점프·발사·분류 등 Space를 쓰는 조작은 각 미니게임의 입력에 따른다.

`MainGameEvents/PlayerHeartbeat`의 Audio Source Volume에서 기준 음량을 조절한다. Shift로 게임기를 숨기면 `Heartbeat_Fast`를 반복하며, 안전 구간에는 기준 음량의 56.25%, 발각 구간에는 기준 음량으로 재생한다. 구간이 바뀌어도 재생 위치를 유지하고 Shift 해제, 게임오버, 목표 달성, 씬 종료 시 멈춘다.

## 공용 음원과 AudioMixer

`Assets/Resources/Audio/GameAudio.asset`의 `SoundLibrary`에서 음원 목록과 그룹 연결을 관리하고, `Assets/Audio/GameAudio.mixer`에서 출력 경로를 확인한다. 효과음 파일은 `Assets/Audio/SoundEffect`, BGM은 `Assets/Audio/MiniGameBgm`에 둔다. 폴더 이동은 Unity의 AssetDatabase.MoveAsset로 기존 GUID를 보존하므로 씬·공용 목록의 음원 참조를 새로 만들지 않는다. `SoundManager`는 플레이 시작 전에 자동 생성되어 Lobby → MainGame → Retry 동안 하나만 유지된다. 씬에 따로 추가할 필요가 없다.

| 출력 그룹 | 현재 음원·소스 | 기존 재생 책임 |
| --- | --- | --- |
| MainEvent | Step_Walk, Knock_Window, Closet_Sound, Computer_Noise, Door_Open, Door_Close, 방 환경음 4종, 주인공 동작음 3종 / AudioSource 16개, 로비 배경음 Lobby_DarkDrone·Lobby_MusicBox / Lobby의 LobbyMusic 2개 | 각 이벤트가 경고음·페이드를 소유하고 DoorMovementAudio가 방문 개폐음, MainGameAmbience가 환경음 루프, PlayerFoley가 이불·숨소리를 소유, LobbyMusic이 로비 배경음을 소유 |
| Heartbeat | Heartbeat_Fast / PlayerHeartbeat 1개 | MainGameHeartbeat가 Shift와 안전·위험 배율을 소유 |
| GameOver | 비명(합성), GameOver_Static·GameOver_ConsoleSlam·GameOver_DoorBang, 목숨 소진 장면의 Step_Walk·이명(합성), Transition_GameOverStinger / 4개 | 기존 점프스케어·목숨 소진 연출이 실제 시간으로 재생하고, ScreenTransitionAudio가 연출 종료 뒤 스팅어를 재생 |
| MiniGame | Clear_8bit와 BGM 여섯 곡 / MiniGameClearAudio·MiniGameBgmAudio 2개, 미니게임 동작 효과음(코드 합성) / 각 MiniGame01~18 씬의 MiniGameSfx 1개씩 | 성공음 전체 재생 동안 PASS 유지, BGM은 실제 Playing에서만 반복하고 Tab 정지·재개를 따름. 동작 효과음은 각 게임 컨트롤러가 `PlaySfx`로 재생 |
| UI | Click_8bit / Lobby의 ButtonClickAudio 1개, Transition_DayClock / MainGame의 DayClock 1개 | TitleScreen이 버튼 클릭·패널 닫기·시작/종료 전 재생 구간을 제어하고, ScreenTransitionAudio가 일차 화면의 시계 소리를 제어 |

- 음원 변경: `GameAudio.asset > Sounds`의 해당 `Clip`을 교체한다. 원래 기본 클립을 참조하던 이벤트는 공용 교체를 따른다. 이벤트 Inspector에 별도로 지정한 클립은 우선하므로 기존 개별 설정과 테스트 클립은 보존된다. 합성 음원은 Clip이 비어 있으면 기존 합성·캐시를 사용한다. `Heartbeat_Basic`, `Open_Window`는 미사용 보관 항목이며 자동 재생되지 않는다.
- 기본 그룹 음량: `GameAudio.asset > Groups > 해당 Category > Default Volume`(선형 0~1, 초기값 1). 그룹별 저장 음량이 있을 때는 저장값이 우선한다. 플레이 중에는 DontDestroyOnLoad의 `SoundManager` Inspector에서 현재 음량을 임시로 조절할 수 있다.
- 저장하는 음량 API: `SoundManager.Singleton.SetCategoryVolume(SoundBus.Heartbeat, 0.5f)` 등. 세 번째 인자를 `false`로 주면 저장하지 않는다. 그룹 저장 키는 `Settings.Audio.<그룹 이름>`이다.
- 전체 음량은 기존 Lobby 슬라이더와 `Settings.MasterVolume` 저장 키를 그대로 사용한다. `SoundManager.SetMasterVolume`이 `AudioListener.volume`에 한 번만 적용하므로 기존 선형 음량과 완전한 0을 유지한다. 믹서 Master는 0dB로 둔다.
- 모든 그룹은 초기 0dB이며 필터·압축·잔향을 추가하지 않았다. AudioSource의 기존 Volume·Pitch·Loop·3D 감쇠 값과 이벤트 시간은 그대로다. 그룹을 무음으로 해도 `AudioSource.isPlaying`은 계속 진행하여 소리 종료 대기나 문틈 불빛의 판단이 바뀌지 않는다.
- 새 소스는 기존 AudioSource와 같은 오브젝트에 `SoundSource`를 추가하고 Category를 지정한다. 활성화 때 등록하고 비활성화·씬 언로드 때 해제한다. `SoundSource`는 출력 연결만 담당하고, 재생·정지·위치는 원래 소유자가 계속 제어한다. 여러 AudioSource를 같은 오브젝트에 쌓지 말고 각각 자식 오브젝트로 분리한다.
- Tab은 `MiniGameManager`의 실제 미니게임 상태를 통해 MiniGame 그룹 소스만 Pause/UnPause한다. MainEvent·Heartbeat·GameOver 소스와 `AudioListener.pause`는 건드리지 않는다. Shift로 숨겨도 기존 Tab 상태를 유지한다.
- 씬 빌더로 게임오버 연출을 다시 만들 때도 `GameAudioSetup.ConfigureSource`로 같은 그룹을 연결한다. `Tools > Audio > Configure Game Audio`는 열린 씬의 기존 소스 분류를 다시 연결하며, 저장은 별도로 한다. 믹서 구조나 사용자가 바꾼 음원 목록을 다시 만들지 않는다. Volume 파라미터 이름을 Mixer 창에서 변경했다면 `GameAudio.asset > Groups > Volume Parameter`도 맞춰야 한다.

### 방 환경음

`MainGameEvents/RoomAmbience`의 `MainGameAmbience`가 자식 AudioSource 네 개를 루프로 재생한다. 모두 `SoundSource`(MainEvent)이며 매니저 상태를 조회만 한다.

| 자식 | 공용 목록 ID | 음원 | 위치·설정 |
| --- | --- | --- | --- |
| RoomTone | AmbienceRoomTone | Ambience_RoomTone.wav (30초 모노 루프) | 2D, Volume 0.25 |
| Crickets | AmbienceCrickets | Ambience_Crickets.mp3 | 침대 옆 창문 밖, Spatial 0.85, Volume 0.9 |
| Fridge | AmbienceFridge | Ambience_FridgeHum.mp3 | 문 밖 복도, 3D, Volume 0.35 |
| Clock | AmbienceClock | Ambience_ClockTick.wav (틱 15개 주기 루프) | 책상 쪽, 3D, Volume 0.6 |

- 씬 시작 뒤 `Fade In Seconds`(2초) 동안 커지고, 게임오버·목표 달성 때 `Fade Out Seconds`(0.4초, 실제 시간)에 걸쳐 사라진다. 게임오버 연출 소리가 묻히지 않게 하기 위한 것이다. Tab 정지·Shift 숨김에는 반응하지 않는다.
- 층별 크기·3D 거리는 각 자식 AudioSource에서, 음원 교체는 `GameAudio.asset > Sounds > 환경음: …`의 Clip에서 한다. 전체 환경음 크기는 MainEvent 그룹 음량을 따른다. 시작 위치는 매번 무작위다.
- 받은 Room Tone은 앞뒤가 페이드되어 있고 시계는 끝에 약 2초 무음이 있어 그대로 반복하면 끊긴다. 그래서 각각 크로스페이드한 30초 루프, 틱 간격에 맞춘 6.97초 루프로 변환했다. 원본은 Pixabay(무료, 출처 표기 불필요)다.
- 배치 도구 `Tools > Art > Place Room Ambience`(`Assets/_Art/Editor/RoomAmbienceBuilder.cs`)는 RoomAmbience만 다시 만들고 공용 목록에 없는 항목만 추가한다. 씬은 저장하지 않는다.
- PlayMode `GameAudioIntegrationTests.RoomAmbience_…`가 네 층의 루프·MainEvent 출력·공용 음원, 게임오버(timeScale 0)에서의 페이드 아웃을 검증한다.

### 주인공 동작음

`MainGameEvents/PlayerFoley`의 `PlayerFoley`가 매니저의 숨김 상태와 Director의 발각 구간을 조회만 해 두 2D 소스를 재생한다. 모두 `SoundSource`(MainEvent)다.

| 자식 | 공용 목록 ID | 음원 | 동작 |
| --- | --- | --- | --- |
| BlanketRustle | PlayerBlanketLower / PlayerBlanketRaise | Player_BlanketLower.wav(0.6초) / Player_BlanketRaise.wav(0.35초) | 숨김 상태가 실제로 바뀐 프레임에 한 번. 빠르게 반복하면 이전 소리를 끊고 새로 낸다. Volume 0.8 |
| Breathing | PlayerBreathing | Player_BreathingLoop.wav(6.55초 루프) | 게임기를 숨긴 상태에서 엄마가 와 있을 때(Director 발각 구간)만 0.8초에 걸쳐 커진다. 엄마가 나가거나 게임기를 들거나 게임이 끝나면 0.3초에 사라진다. Volume 0.35 |

- 게임오버·목표 달성으로 숨김이 풀리는 경우에는 바스락을 내지 않는다. 시간 값은 `PlayerFoley` Inspector에서 조절한다(실제 시간 기준).
- 숨김·발각 판정, 게임기 내림 연출(`HandheldConsoleView`)과 심장 소리(`MainGameHeartbeat`)는 바꾸지 않는다.
- 받은 이불 파일(Pixabay "Movement in bed, blanket")은 약 -50dB로 작아서, 바스락이 뚜렷한 두 구간(21.2~21.8초, 0.95~1.3초)을 잘라 피크 0.5로 키웠다. 숨소리(Pixabay "Scared Breathing 2")는 숨 사이 조용한 2.2~8.75초를 크로스페이드 루프로 만들었다.
- 배치 도구는 `Tools > Art > Place Player Foley`(`Assets/_Art/Editor/PlayerFoleyBuilder.cs`)다. 저장하지 않는다.
- PlayMode `GameAudioIntegrationTests.PlayerFoley_…`가 숨김·해제 바스락과, 숨긴 상태에서 엄마가 와 있을 때만 나는 숨소리를 검증한다.

### 화면 전환 소리

`MainGameEvents/ScreenTransitionAudio`의 `ScreenTransitionAudio`가 일차 전환·게임오버 연출 상태를 조회만 해 두 2D 소스를 재생한다. 전환 시간·게임오버 판정·오버레이 표시는 바꾸지 않는다.

| 자식 | 그룹 | 공용 목록 ID | 음원 | 동작 |
| --- | --- | --- | --- | --- |
| DayClock | UI | TransitionDayClock | Transition_DayClock.mp3 | `MainGameDayTransition`이 Holding에 들어가면 처음부터 재생하고, Fading 동안 `Day Clock Fade Seconds`(기본 1.5초, 일차 전환 Fade Seconds와 맞춤)에 걸쳐 줄여 Completed에서 멈춘다. 첫 진입·Retry 모두 같다. Volume 0.6 |
| GameOverStinger | GameOver | GameOverStinger | Transition_GameOverStinger.mp3 | `GameOverTriggered`를 받으면 점프스케어·목숨 소진 장면이 끝나는 프레임까지 미뤘다가 Retry 화면이 드러날 때 한 번 재생한다. 잠드는 장면도 같이 기다린다. 세 연출 모두 끝나면 원인 화면이 드러나므로 그때 낸다. R·`Retry?`로 연출을 건너뛰면 재로드로 함께 정리된다. Volume 0.7 |

- 실측(Play): 발각은 연출 종료 1.76초에 스팅어가 시작됐다. Retry 뒤 일차 화면은 약 0.37초에 시계 소리가 시작돼 2.88초에 멈췄다. (예전 측정) 목숨 소진은 연출 끝에 바로 다음 일차로 넘어갔으나, 지금은 원인 화면이 드러날 때 스팅어가 난다.
- 배치 도구는 `Tools > Art > Place Screen Transition Audio`(`Assets/_Art/Editor/ScreenTransitionAudioBuilder.cs`)다. 저장하지 않는다.
- PlayMode `GameAudioIntegrationTests.ScreenTransition_…`이 연출 뒤 스팅어와 Retry 뒤 일차 시계 재생·정지를 검증한다.

### 로비 배경음

Lobby의 `TitleCanvas/LobbyMusic`의 `LobbyMusic`이 두 2D 소스(MainEvent)를 재생한다. 로비 전용 그룹이 없어 배경·환경음과 같은 MainEvent에 두었다.

| 자식 | 공용 목록 ID | 음원 | 동작 |
| --- | --- | --- | --- |
| DarkDrone | LobbyDrone | Lobby_DarkDrone.wav(23초 루프) | 로비가 열리면 3초에 걸쳐 커지며 계속 반복한다. Volume 0.5 |
| MusicBox | LobbyMusicBox | Lobby_MusicBox.mp3(30초) | 로비가 열린 뒤 2초에 시작하고, 한 곡이 끝나면 8초 쉬었다가 다시 재생한다. Volume 0.35 |

- 난이도를 확정해 시작 페이드(`TitleScreen`의 `fadeOverlay`)가 진행되면 화면이 덮이는 만큼 두 소리를 줄여, 검은 화면이 되면 무음이다. MainGame으로 넘어가면 Lobby 씬과 함께 사라진다. TitleScreen의 입력·클릭음·전환은 바꾸지 않는다.
- 시간 값(페이드 인, 오르골 첫 지연·간격)은 `LobbyMusic` Inspector에서 조절한다.
- 받은 드론 파일은 앞 1.5초가 페이드 인이고 끝이 갑자기 끊겨, 2초부터 23초를 쓰고 그 뒤 2초를 앞부분에 크로스페이드해 이음새 없는 루프로 만들었다. 오르골은 끝이 무음으로 끝나 그대로 쓴다.
- 배치 도구는 `Tools > Art > Place Lobby Music`(`Assets/_Art/Editor/LobbyMusicBuilder.cs`)이다. `Build Title Screen (Lobby)`로 TitleCanvas를 다시 만들 때도 함께 배치된다.
- PlayMode `LobbyClickAudioTests.LobbyMusic_…`이 그룹·반복 설정과 시작 페이드에 따른 무음, MainGame에 남지 않음을 검증한다. 실제 출력으로 클릭음을 재는 `UiMute_…` 테스트는 배경음을 끄고 잰다.

### 미니게임 BGM

`MainGame → Manager → MiniGameManager → MiniGameBgmAudio`의 `MiniGameBgmController`에서 조절한다. UI나 개별 미니게임 씬에는 소스를 추가하지 않는다. 실제 음원은 기존 `SoundManager`의 공용 목록과 MiniGame 믹서 그룹을 사용한다.

- **BGM 기본 음량**: 초기 `0.096`. BGM만 조절하며 플레이 중에도 바로 반영한다. AudioSource의 Volume은 컨트롤러가 계산하므로 이 값을 수정한다. 클리어음은 별도 AudioSource의 음량 `0.12`로 조절하며 엄마 효과음은 변경하지 않는다.
- **엄마 이벤트 중 음량 배율**: 초기 `0.25`. 발소리만 나는 안전 연출을 포함해 이벤트가 진행 중이면 BGM이 기본 음량의 25%로 줄어든다(기본 설정에서 `0.024`). **감쇠 전환 시간**은 `0.15초`다.
- **Assignments → 해당 sceneName → 사용할 BGM**: Playful·Tension·02·Dance Drive·Bubble Circuit·Neon Switch 중 곡을 바꾸거나 `재생 안 함`을 선택한다. **개별 음량 배율**로 특정 미니게임만 더 낮출 수 있다. 곡 배정 변경은 다음 시작·재도전부터 반영한다.
- 준비 화면과 1일차 연출·MiniGame00에는 BGM이 없다. R로 시작하거나 실패 후 R로 재도전하면 곡을 처음부터 재생한다. Tab은 기존 위치에서 정지·재개하고 Shift만 누르면 게임 진행과 함께 BGM도 계속된다.
- 성공·실패·게임오버·개발자 도구의 씬 교체·전체 Retry에서는 이전 곡을 즉시 정리한다. 성공 시에는 BGM을 멈춘 뒤 Clear_8bit를 끝까지 재생해 PASS를 유지한다.
- 공용 음원 교체는 `GameAudio.asset → Sounds → 해당 MiniGameBgm 항목 → Clip`에서 한다. 참조가 없는 Focus와 원곡 01은 제거했다. 새 세 곡은 승인된 최종 WAV를 그대로 사용한다.
- `Tools → Audio → Configure MiniGame BGM`은 누락된 기본 배정과 참조만 보충한다. 이미 설정한 곡·음량은 보존하고 씬 저장은 별도로 한다.

초기 배정은 Playful=01·05·14, Tension=07·12, 02=02·09·10·11·18, Dance Drive=08·13, Bubble Circuit=03·15·17, Neon Switch=04·06·16이다. PlayMode `GameAudioIntegrationTests.Bgm_…`가 18개 씬의 곡·출력, Tab·Shift·재도전·결과, 이벤트 감쇠, 강제 교체·게임오버·Retry를 검증한다.

BGM02의 기존 MP3에는 음악 뒤 약 35.27초의 무음이 있어 Loop가 켜져도 멈춘 것처럼 들렸다. 같은 GUID를 유지한 `Minigame_Bgm02.wav`로 바꾸고 무음을 제거해 길이를 73.752초에서 약 38.487초로 줄였다. 음악 구간의 게인은 유지한다. `Bgm_ActiveClipsHaveNoLongTrailingSilence`와 `Bgm_AllSixTracksContinueBeyondTwoCompleteLoops`가 실제 PCM의 후행 무음과 여섯 곡의 두 차례 반복을 검증한다.

### 미니게임 클리어 효과음

모든 미니게임의 공통 성공 결과를 `MiniGameManager.ShowPassThenContinue`에서 받아 `Clear_8bit`을 한 번 재생한다. 성공음이 끝날 때까지 PASS를 표시한 뒤 한 번만 집계한다. 1~17번째 성공 후에는 검은 화면 중앙에 윗줄은 CLEAR, 아랫줄은 N/18로 표시한다. 실제 시간으로 2초 뒤 다음 미니게임을 연다. 마지막 18번째는 진행도 화면을 건너뛰고 ALL CLEAR로 이어진다. 제공 파일은 약 1.31초이며 공용 클립 교체나 AudioSource의 Pitch 변경도 재생 완료 대기에 반영한다.

- 음량은 `MainGame → MiniGameManager → MiniGameClearAudio → AudioSource → Volume`에서 조절한다(기본 0.7). 공통 미니게임 음량은 기존 `GameAudio.asset → Groups → MiniGame → Default Volume`을 사용한다.
- 음원 교체는 `GameAudio.asset → Sounds → MiniGameClear → Clip`에서 한다. 별도 클리어 UI나 Image를 추가하지 않는다.
- 성공 대기 중 R로 다시 시작하거나 중복 결과로 화면을 건너뛰지 않는다. Shift 숨김과 엄마 이벤트·발각은 계속 동작한다. 엄마에게 발각되거나 개발자 도구로 게임을 교체하거나 씬을 닫으면 이전 성공음과 지연 전환을 함께 취소한다.
- 음량 0도 결과 화면의 재생 시간은 유지한다. 음원·소스가 누락되면 경고 후 기존 2.4초 유지로 진행 정지를 피한다. `Tools → Audio → Configure MiniGame Clear Audio`로 전용 소스와 참조를 보충할 수 있다.
- PlayMode `GameAudioIntegrationTests.ClearAudio_…`가 전체 18개 씬의 실제 출력과 PASS 유지, 마지막 성공, Pitch·무음·timeScale 0, 강제 교체와 게임오버 취소를 검증한다.

### 미니게임 동작 효과음(8bit)

먹기·점프·충돌 같은 게임 안 동작 소리는 파일 없이 `GE.MiniGames`의 `RetroSfx`(`Assets/Scripts/MiniGames/Common/RetroSfx.cs`)가 코드로 합성한다. 사각파·삼각파·잡음의 음높이 스윕·떨림과 짧은 음 나열만 쓰고 진폭을 16단계로 깎은 71종(`RetroSound`)이며, (소리, 반음) 조합마다 처음 요청할 때 한 번 만들어 캐시한다.

- 재생: 각 게임 컨트롤러가 공통 `MiniGameController.PlaySfx(RetroSound, 음량 배율)`를 부른다. 모델에 이벤트가 없으므로 모델 호출 전후의 공개 값(점수·개수·위치·상태) 변화를 비교해 소리를 고른다. 미니게임 어셈블리는 `SoundManager`를 참조하지 않는다.
- 소스: 각 MiniGame01~18 씬의 대표 컨트롤러 아래 `MiniGameSfx`(2D AudioSource, Volume 0.26, `SoundSource` MiniGame)를 컨트롤러의 `Sfx Source`에 연결했다. MiniGame 그룹이라 Tab 정지·그룹 음량을 그대로 따른다.
- 소스가 없는 씬: `Sfx Source`가 비어 있고 `Auto Create Sfx Source`(기본 켬)이면 처음 소리를 낼 때 컨트롤러가 같은 설정의 자식 `MiniGameSfx`를 실행 중에 만든다. 미니게임 어셈블리는 메인 타입을 모르므로 `MiniGameController.SfxSourceCreated` 연결 지점으로 알리고, 메인 쪽 `Assets/Scripts/Audio/MiniGameSfxRouting.cs`가 `SoundSource`(MiniGame)를 붙인다. 편집 모드에서는 만들지 않는다. 단독 실행의 Tab 정지·재시작에서도 컨트롤러가 남은 효과음을 멈추거나 끊는다.
- 게임별 연결이 없는 미니게임(새로 추가한 게임 등)은 공통 기본 소리를 낸다: 결과가 나지 않은 새 조작 입력(Tab 제외)에 짧은 삑(Blip), 진행도(`Progress`)가 오른 프레임에 득점음(Score), 실패 순간 오답음(Wrong). 게임별 소리를 붙이면 그 컨트롤러에서 `protected override bool UseDefaultSfx => false;`로 끈다(현재 18개 게임과 시작 안내 화면 MiniGame00은 끔).
- 공통 시작·클리어·실패 알림음은 내지 않는다. 마지막 득점(성공)은 매니저의 `Clear_8bit`이 맡으므로 중간 득점에만 소리를 낸다. 실패는 충돌·오답 소리를 한 번 낸 뒤 기존 `Finish`를 호출한다.
- 게임마다 소재·상황에 맞춘 **전용 소리**를 쓰고 다른 게임과 공유하지 않는다(`RetroSound`에 게임별로 묶여 있음, 공통 기본 소리 Blip·Score·Wrong 제외 68종). 일부는 `PlaySfx`의 반음 인자로 진행에 따라 음이 오른다.

| 게임 | 상황 → 소리 |
| --- | --- |
| 01 스네이크 | 방향 전환 부드러운 틱 · 사과 아삭 두 번 깨물기(먹을수록 한 음씩 높게) · 벽 쿵 · 제 몸 물기 쉭 |
| 02 물고기 | 헤엄 물방울 두 개 · 해초 통과 방울 터짐 · 부딪히면 물속 둔탁음 |
| 03 분류 | 곰 인형 뿌웅 · 로봇 삐빅삐 · 새 짹짹 · 정답 딩 · 오답 부저 |
| 04 장애물 달리기 | 점프 · 모래 착지 · 숙이기 스윽 · 충돌 |
| 05 길 건너기 | 앞으로 뾰잉 · 옆·뒤 톡 · 달팽이에 철퍽 |
| 06 날치 잡기 | 갈매기 발사 · 날치 발사 · 날치 잡기 · 갈매기 피격 · 실패 · 방어선 경보 |
| 07 폭탄 | 전선 딸깍 · 가위 싹둑 · 남은 3초 째깍(급할수록 높게) · 큰 폭발 |
| 08 구애의 춤 | 방향별 음(A 도·S 미·W 솔·D 라) · 라운드 팡파르 · 틀리면 판 긁힘 |
| 09 128 만들기 | 밀기 · 합치기(큰 타일일수록 높게) · 막힘 · 패배 하강음 |
| 10 중심잡기 | 떨어지는 휘파람 · 판 위 쿵 · 미끄러짐 긁힘 · 떨어져 부서짐 · 판 넘어감 |
| 11 낚시 | 릴 딸깍 · 영역 진입 찰방 · 25%마다 상승음 · 시간 초과 줄 끊김 |
| 12 안전지대 | 경고 삐삐 · 광선 지직 · 회피 안도음 · 감전 |
| 13 야구 | 투구 휙 · 스윙 · 딱! · 실패 두 음 하강 |
| 14 박스 쌓기 | 박스 안착(높을수록 높게) · 빗나가면 떨어지는 휘파람 후 쿵 |
| 15 토마토 | 바구니 퐁(받을수록 높게) · 돌 덜컹 · 놓친 토마토 철퍽 |
| 16 돌풍 | 바람 예고 휘파람 · 역풍 쏴아 · 벽에 철썩 |
| 17 파리 | 철썩 · 헛스윙 · 파리가 날아오를 때 윙 |
| 18 밝은 칸 찾기 | 커서 톡 · 찾음 반짝 · 남은 3초 째깍 · 오답 지직 |

- 새 게임은 기존 게임의 소리를 빌려 쓰지 말고 `RetroSound` 끝에 전용 항목을 추가하고 `RetroSfx.Layers`에 음을 정의한다.
- 음색 조절은 `RetroSfx.Layers`의 구간 값(주파수·길이·음량·듀티·떨림), 게임별 크기는 각 `PlaySfx`의 배율, 전체 크기는 `MiniGameSfx` AudioSource Volume 또는 MiniGame 그룹 음량에서 한다.
- EditMode `MiniGameSfxTests`가 기본 소리 선택(삑·득점·실패, Tab 무음), 게임별 연결 게임의 기본 소리 미사용, 모든 소리의 합성·캐시·반음 변형을 검증한다. 테스트는 컨트롤러의 internal `LastSfx`(마지막 요청)만 읽는다.
- 배치 도구 `Tools > Art > Place MiniGame Sfx Sources`(`Assets/_Art/Editor/MiniGameSfxBuilder.cs`)는 Build Settings의 MiniGame01~ 씬을 차례로 열어 소스를 만들거나 연결만 보충하고 저장한다(MiniGame00 제외). 새 미니게임 씬을 추가하면 다시 실행한다.

### 방문 열림·닫힘 효과음

`MainGameEvents/DoorMovementAudio`의 전용 3D AudioSource가 `Door_7`의 실제 이동 시작·완료 신호를 받는다. 적용 대상은 MotherDoorVisit·MotherDoorRush·MotherClosetVisit·MotherComputerVisit·MotherCeilingVisit의 5종이다. `MotherComputerScare`는 기존 모니터·의자 안전 연출을 유지하며 방문 소리를 추가하지 않는다. 옷장 자체의 `Closet_Sound`도 그대로다.

- **전체 개폐음 음량**: 기본 0.8. 방문 열림·닫힘에만 공통으로 곱한다.
- **이벤트별 설정 → 해당 적용 이벤트 → 문 열림 소리 / 문 닫힘 소리 → 개별 음량 배율**: 기본 1. 전체 음량 × 이 배율 × SoundManager의 MainEvent·전체 음량으로 최종 크기가 결정된다. AudioSource의 Volume은 실행 중 컴포넌트가 제어하므로 이 설정을 사용한다.
- **재생 기준**: `이동 시작`이면 Open/Close 명령이 실제 새 동작을 시작한 순간, `이동 완료`이면 문이 완전히 열리거나 닫힌 순간이다. 기본값은 양쪽 모두 이동 시작이다.
- **기준 이후 지연 (초)**: 기본 0. `이동 시작 + 0.2`는 움직이기 시작하고 0.2초 뒤, `이동 완료 + 0`은 완전히 닫힌 순간 등에 맞춘다. 값은 다음 문 동작부터 반영하며 문 속도·발각 시간은 바꾸지 않는다. 음원 파일 자체에 포함된 앞부분의 무음은 별개다.
- 음원 파일은 `GameAudio.asset > Sounds > DoorOpen / DoorClose > Clip`에서 교체한다. 그룹은 기존 MainEvent를 공유한다.
- 다른 방향 이동·즉시 초기화·이벤트 취소·게임오버·목표 달성·씬 언로드에서는 재생 및 DSP 지연 예약을 취소한다. `SetOpenImmediate`는 개폐음을 새로 내지 않는다. 정상 닫힘 뒤의 잔향은 유지하며 다음 이벤트 초기화나 전체 게임 종료 시 정리한다.
- 확장은 **이벤트별 설정**에 새 MainGameEventBase를 등록하면 된다. `Tools > Audio > Configure Door Movement Audio`는 누락된 기본 5종 연결만 보충하고 사용자가 조정한 기존 설정·소스 위치를 보존한다. 씬 저장은 별도로 한다.

### Lobby 클릭 효과음

`TitleCanvas/ButtonClickAudio`의 2D AudioSource와 SoundSource(UI)를 `TitleScreen`에 연결한다. 게임 시작·보통/어려움 확정·난이도 화살표·설정·닫기·크레딧·게임 종료의 유효한 클릭에서만 `UIClick`을 재생한다. 패널 내부가 아닌 Canvas의 별도 자식이므로 설정·크레딧을 닫아도 소리가 유지된다. 크레딧의 닫기 버튼도 같은 경로를 사용한다.

- 음량은 `ButtonClickAudio > AudioSource > Volume`(기본 0.7), 공통 UI 그룹은 GameAudio의 UI 기본 음량, 전체 음량은 기존 로비 슬라이더로 조절한다. 음원 교체는 `GameAudio.asset > Sounds > UIClick`이다.
- `TitleCanvas > TitleScreen > 클릭음 재생 시간`의 기본값은 0.25초다. 제공된 Click_8bit는 파일 길이가 약 5.1초이고 실제 소리는 앞 약 0.2초이므로 뒤의 무음은 재생하지 않는다. 더 긴 클릭음으로 바꾸면 이 시간도 함께 조절한다. 연속 클릭은 소스를 중첩하지 않고 처음부터 다시 재생한다.
- 초기화·Esc·ShowPanel 내부의 정리는 `CloseAllPanels`로 무음 처리한다. 닫기 버튼은 `ClosePanelsFromButton`을 호출하여 한 번만 소리를 낸다. 슬라이더 값 변경에는 클릭음을 추가하지 않는다.
- 시작 페이드를 0초로 줄여도 클릭 구간이 끝나기 전에는 씬을 바꾸지 않는다. 종료도 같은 구간 뒤에 실행하며 연속 요청을 막는다. 기본 시작 페이드에는 추가 대기가 없다.
- `Tools > Audio > Configure Lobby Click Audio`는 기존 UI 배치를 유지하면서 연결만 보충한다. 타이틀 전체 재생성 도구도 같은 연결을 호출한다. 씬 저장은 별도로 한다.

## 발각 점프스케어

엄마에게 발각되어 `TriggerGameOver(EGameOverReason.CaughtByMother)`가 호출되면 `MainGameEvents/MotherJumpscare`가 약 1.7초짜리 점프스케어를 재생한다. 목숨 소진 게임오버에는 재생하지 않는다.

0. **정적**(`Freeze Seconds`, 기본 0.12초): 발각 순간의 방 화면을 소리 없이 멈춰 보여 준다. 이 사이 게임기가 기존 내리는 동작으로 떨어진다.
1. **달려듦**(`Lunge Seconds`, 기본 0.16초): 연출 전용 엄마 모델(`JumpscareMother`)이 `Start Distance`(1.8m)에서 `End Distance`(0.55m)까지 카메라로 달려들고, 화면각이 `Fov Punch`(20도)만큼 좁아지며 확대된다. 상체를 숙이고 입을 벌리며 두 팔을 화면 양옆으로 뻗는다. 비명이 시작된다.
2. **충돌·떨림**(`Hold Seconds`, 1초): 시작 `Flash Seconds`(0.05초) 동안 같은 `JumpscareView`를 흰 텍스처 × `Flash Color`(옅은 분홍)로 번쩍인다. 첫 `Impact Seconds`(0.3초)는 `Impact Shake Degrees`(6도)만큼 크게 흔들리고 충격 Volume(색수차·렌즈 왜곡)이 1에서 `Impact Volume Hold`(0.35)로 줄어든다. 이후 얼굴이 화면을 채운 채 화면과 머리가 떨린다.
3. **노이즈**(`Static Seconds`, 0.45초): 잡음 화면과 소리로 끊는다. 노이즈의 `Afterimage At`(45%) 지점에서 `Afterimage Seconds`(0.06초) 동안 마지막 얼굴 프레임을 붉게 끼워 넣은 뒤 기존 `GAME OVER`·`Retry?` 화면이 드러난다.

- 충격 Volume은 `MotherJumpscare/JumpscareImpactVolume`(전역, 우선순위 50, 평소 가중치 0)이며 프로필은 `Assets/_Art/Settings/JumpscareImpactProfile.asset`이다. 가중치는 코드가 연출 동안만 올리고 끝나면 0으로 되돌린다.

- 게임오버 판정, `Time.timeScale = 0`, 오버레이 표시는 기존 매니저가 그대로 한다. 점프스케어는 그 위를 덮는 `GameOverOverlay/JumpscareView`(RawImage, 클릭을 받지 않음)만 잠시 켜므로, 연출 중에도 R과 `Retry?` 클릭이 그대로 동작해 연출을 건너뛰고 재시작한다.
- 전역 시간이 0이므로 모든 진행과 Animator(UnscaledTime)는 실제 시간으로 돈다. 한 프레임이 길어도 달려드는 장면이 건너뛰어지지 않게 프레임당 진행을 1/30초로 제한한다.
- 화면은 전용 카메라 `JumpscareCamera`가 `Base/Main Camera`의 현재 위치·회전·FOV를 복사해 RenderTexture에 그린다. 평소에는 꺼져 있으며 `MainCamera` 태그가 없다. 얼굴은 카메라 자식인 `JumpscareFaceLight`(차가운 Point Light, 세기 3)가 아래에서 비춘다. 연출 카메라의 레트로 효과는 `Screen Effect Intensity`(0.35)로 낮춰 적용한다. MainGame 카메라와 같은 1로 두면 어두운 자홍색 틴트에 얼굴이 뭉개진다. MainGame 카메라의 효과 값은 바꾸지 않는다.
- 공용 배우(`MotherActor`)는 Director가 이벤트 취소와 함께 숨기므로 쓰지 않는다. 연출 모델은 `MotherRealistic` 프리팹 인스턴스다. 공통 어두운 외형(원본 색 × 0.15)이면 화면을 채운 얼굴이 보이지 않으므로, 연출 동안 이 모델의 PropertyBlock 색만 원본 × `Skin Brightness`(0.35), 눈 렌더러(`Mother_Eyes`)는 × `Eye Brightness`(1.6)로 덮어쓴다. 광택 제한·발광 끔은 공통 외형 그대로이며 프리팹·공유 머티리얼·공용 배우는 바꾸지 않는다.
- 연출 동안 `HandheldConsoleView.SetForceLowered(true, false)`로 게임기를 기존 내리는 동작(약 0.3초)으로 내려 쉬는 팔로 고정하고, 끝나거나 취소되면 해제한다.
- `End Distance`를 0.45m보다 줄이면 카메라가 머리카락·얼굴 안쪽 면에 들어가 모델 내부가 보인다. 얼굴을 더 크게 하려면 거리 대신 `Fov Punch`를 키운다.
- 소리는 `Scream Clip`·`Static Clip`을 비워 두면 코드로 합성한 비명·잡음을 쓴다. 실제 효과음으로 바꾸려면 Inspector에 클립을 연결하고 `Scream Volume`·`Static Volume`을 조절한다.
- 턱은 `Jaw Axis`(-X)로 `Jaw Open Degrees`만큼 벌린다. 머리는 Idle 자세를 기준으로 카메라를 향한 뒤 `Head Pitch Degrees`만큼 숙인다. 손 높이는 `Arm Height`, 벌림은 `Arm Spread`다.
- 씬 배치는 `Tools > Art > Place Mother Jumpscare`(`Assets/_Art/Editor/MotherJumpscareBuilder.cs`)가 만든다. 다시 실행하면 도구가 만든 `MotherJumpscare`와 `JumpscareView`만 지우고 새로 만들며, 저장은 하지 않는다. Inspector에서 조절한 값도 초기화되므로 다시 맞춘다.

## 목숨 소진 장면

목숨을 모두 잃어 `TriggerGameOver(EGameOverReason.LivesDepleted)`가 호출되면 `MainGameEvents/LivesDepletedScene`(`MotherLivesDepletedScene`)이 약 7초짜리 장면을 재생하고 원인 화면을 거쳐 다음 일차로 넘어간다. 화가 난 주인공이 게임기를 내리친 소리에 엄마가 깨어 오는 흐름이며, 엄마 발각 게임오버에는 재생하지 않는다(발각은 점프스케어).

1. **분노**(`Rage Seconds`, 0.75초): 게임기를 쥔 손이 점점 세게 떨린다(`Rage Shake Degrees`). 떨리는 동안 게임기 화면에는 실패한 미니게임이 그대로 보인다.
2. **숨 고르기**(`Breath Seconds`, 0.14초) → **내리치기**(`Slam Seconds`, 0.09초): 게임기를 평소보다 빠르게 이불로 내리치고, 닿는 순간 쿵 소리·화면 튐(`Slam Jolt Degrees`)·충격 Volume이 들어간다.
3. **정적**(`Silence Seconds`, 0.6초).
4. **다가오는 발소리**(`Footsteps Seconds`, 3초): 일반 방문의 `Step_Walk`를 `Footsteps Pitch`(1.4배)로 반복 재생하며 크기를 `Footsteps Start Volume`(0.12)에서 `Footsteps Volume`(1)까지 키운다. 다가오는 동안 문 쪽 불빛은 켜지 않으며, 고개는 발소리 초반(`Turn Portion` 0.35) 동안 문간의 엄마 눈높이(`Look Height`) 쪽으로 돌린다. 정적과 합쳐 내리친 뒤 엄마가 문을 열기까지 약 3.6초다.
5. **문 벌컥**: 문을 한 번에 열고(쾅), 복도 배경판(`HallwayGlow`)을 켜서 문간의 엄마를 역광 실루엣으로 보인다. 문 아래 틈 불빛(`HallwayDoorLight`)은 엄마 등장 때 문 밑에 빛 줄이 생겨 어색하다는 의견으로 기본으로 켜지 않는다(`Light Door Gap` 끔). 켜면 `Hallway Backlight` 배로 함께 켠다.
6. **줌인·이명**(`Stare Seconds`, 2.6초): 화면각을 `Stare Zoom Degrees`(24도)까지 처음엔 천천히, 갈수록 빠르게 좁힌다. 같은 곡선으로 이명(삐이잉)이 `Ringing Start Volume`(0.03)에서 `Ringing Volume`(0.85)까지 커진다.
7. **원인 화면**: 이명이 가장 클 때 끊고 장면을 닫는다. GAME OVER 화면에 `'스네이크'에서 마지막 목숨을 잃었다`처럼 원인이 드러나고, [게임오버 원인 화면](#게임오버-원인-화면)이 잠시 보여 준 뒤 다음 일차를 시작한다. `Advance To Next Day`를 켜면 원인 화면 없이 바로 `MiniGameManager.RestartMainGame()`을 부른다.

- 게임오버 판정, `Time.timeScale = 0`, 오버레이 표시는 기존 매니저가 그대로 한다. 장면은 `GameOverOverlay/JumpscareView`만 덮으므로 R·`Retry?`로 건너뛸 수 있다. 진행은 실제 시간이며 프레임당 1/30초로 제한한다.
- 화면·엄마 모델·충격 Volume은 점프스케어와 같은 `JumpscareCamera`·`JumpscareView`·`JumpscareMother`·`JumpscareImpactVolume`을 쓴다. 엄마 모델은 공통 어두운 외형 그대로 실루엣으로 쓰고 눈만 `Eye Brightness`(1.2배)로 밝힌다. 공용 배우는 건드리지 않는다.
- 문은 `DoorController.SetOpenImmediate`로 열고 끝나거나 취소되면 닫는다. 문틈 불빛을 켜는 설정일 때만 `HallwayDoorLight.SetOverrideLevel`/`ClearOverride`로 제어한다.
- 게임기는 `HandheldConsoleView.SetExternalShake`(떨림)와 `ForceLowerOver`(빠른 내림)만 요청하며, 끝나면 `SetForceLowered(false, false)`로 해제한다. 숨김·발각 판정에는 영향이 없다.
- 발소리 외의 쿵·쾅·이명은 공용 목록(`LivesDepletedSlam`·`DoorBang`·`LivesDepletedRinging`)과 `Slam Clip`·`Door Bang Clip`·`Ringing Clip`이 비어 있으면 코드로 합성한다. 현재 쿵·쾅은 공용 목록의 받은 음원, 이명은 3.5kHz 사인파 합성이다.
- 게임오버 스팅어(`ScreenTransitionAudio`)는 장면 동안 미뤘다가 원인 화면이 드러날 때 낸다. 연출 중 R·`Retry?`를 누르면 원인 화면 없이 다음 일차로 바로 넘어간다.
- 씬 배치는 `Tools > Art > Place Lives Depleted Scene`(`Assets/_Art/Editor/LivesDepletedSceneBuilder.cs`)이 만든다. 점프스케어·피드백 도구를 먼저 실행해야 한다. 엄마 자리(`DoorwaySpot`)는 일반 방문 경로의 `Doorway`→`OutsideDoor` 75% 지점을 문틀 가운데로 맞춘 곳이고, `HallwayGlow`는 그 0.35m 뒤(더 멀면 복도 벽에 가림)다. 예전 마무리(천장 불·흰 화면)에 쓰던 `RoomLight`는 없앴다. 다시 실행하면 `LivesDepletedScene`만 새로 만들며 저장하지 않는다.

## 졸음 게이지와 잠드는 장면

엄마가 오기 전부터 게임기를 미리 내려놓고 버티는 플레이를 막는 장치다. 게이지는 UI 없이 화면 가장자리의 검은 비네트로만 보인다.

- **게이지**(`MainGameEvents/Drowsiness`, `PlayerDrowsiness`, 0~1): Shift로 게임기를 내린 동안 `Seconds To Fill While Hidden`(20초)에 걸쳐 가득 찬다. Director가 이벤트(안전 연출 포함)를 실행 중이면 `Event Fill Multiplier`(0.25배)로만 차서, 엄마가 올 때 숨는 것은 부담이 적다. 게임기를 들고 있으면 `Seconds To Drain While Playing`(60초)에 걸쳐 천천히 빠진다. Tab 정지는 미니게임만 멈추므로 게이지 규칙은 같다(든 상태면 빠짐).
- 게이지는 전역 시간으로 움직여 게임오버(`timeScale` 0)·일차 전환 중에는 멈춘다. 새 MainGame(Retry·다음 일차)마다 0에서 시작한다. 매니저·Director는 조회만 하고 숨김·발각 판정은 바꾸지 않는다.
- **비네트**: 같은 오브젝트의 전역 Volume(우선순위 30, 프로필 `Assets/_Art/Settings/DrowsinessProfile.asset`: 검은 Vignette 0.85·부드러움 0.75, 채도 -35, 노출 -0.4)의 가중치를 게이지로 정한다. 0에서 `Vignette Knee`(50%)까지는 `Vignette Knee Weight`(0.2)까지만 옅게 늘고, 그 뒤로는 `Vignette Rise`(0.6, 1보다 작을수록 Knee 직후 더 빠름)로 급격히 진해진다. 미니게임 카메라는 후처리가 없으므로 같은 가중치 × `Max Screen Vignette`(0.6)를 미니게임 레트로 패스의 비네트와 하트에 따로 더한다. 발각 경고(우선순위 40)의 붉은 비네트가 켜지면 그쪽이 위에 섞인다. 잠듦 외의 게임오버·목표 달성에서는 `Clear Speed`로 걷힌다.
- **블러·울렁거림**: 졸릴수록 화면을 흐리고 출렁이게 해 플레이에 불이익을 준다. 블러는 비네트 가중치를 따르고, 울렁거림은 비네트와 별개로 `Wobble Start`(60%)부터 가득 찰 때까지 늘어난다.
  - **블러는 가장자리부터**: 레트로 셰이더가 화면 중앙(반지름 30% 이내)은 또렷하게 두고 모서리로 갈수록 강하게 흐린다(13탭 원형, 세기 1이면 화면 높이의 약 2% 반경). 최대 세기는 `Max Blur`(0.6).
  - **미니게임 화면**: `RetroScreenMiniGameApplier.SetDrowsyEffect(블러, 출렁임, 비네트)`로 미니게임 카메라의 레트로 패스에 넣는다. 출렁임 최대는 `Max Screen Wobble`(0.3). 카메라 출력·viewport·색은 그대로라 화면 색이 바뀌지 않고 목숨 하트 위치도 흔들리지 않는다.
  - **목숨 하트**: 미니게임 패스 밖 오버레이라 후처리를 받지 않으므로, 졸음 동안만 하트 `RawImage`에 `Assets/_Art/Materials/UI/M_DrowsyBlurUI.mat`(셰이더 `UI/GE/DrowsyBlur`)의 사본을 씌워 같은 블러·출렁임·비네트를 넣는다. 0이 되면 기본 UI 머티리얼로 돌아간다. 하트 코드(`MainGameArtworkHUD`)는 바꾸지 않는다.
  - **방**(`Drowsiness/Blur`, 프로필 `Assets/_Art/Settings/DrowsinessBlurProfile.asset`, 우선순위 31): 방 카메라의 `Retro Screen` Volume `blur`로 같은 가장자리 블러를 넣는다. Lens Distortion은 `Wobble Speed`(초당 0.35주기)로 ±`Max Warp`(0.12) 출렁이되 게임기를 내린 정도(`LoweredAmount`)만큼만 넣는다. 든 상태에서 방만 휘면 게임기 테두리와 미니게임 화면이 어긋나 보이기 때문이다. 값은 `PlayerDrowsiness`가 실행 중 사본 프로필에 쓰므로 에셋을 고치지 말고 Inspector 값을 조절한다.
  - 배치는 `Tools > Art > Place Drowsiness Blur`(이 자식만 다시 만듦, 저장 안 함). `Place Drowsiness`도 끝에 이 도구를 부른다.
- **잠듦**: 가득 차면 `TriggerGameOver(EGameOverReason.FellAsleep)`를 한 번 요청한다. 게임오버 화면의 사망 원인은 `사망 원인 · 잠들어 버림`이다.
- **잠드는 장면**(`MainGameEvents/FallAsleepScene`, `FallAsleepScene`): `FellAsleep` 게임오버에만 재생한다. 목숨 소진 장면처럼 `JumpscareCamera`·`JumpscareView`를 빌려 잠든 순간의 시선을 그대로 보여 주고, 눈꺼풀은 새 Image 없이 `JumpscareView` 색을 검정으로 바꿔 표현한다. `Blink Count`(3)번 깜빡이며 뒤로 갈수록 오래 감고(`First Closed Seconds` 0.1 → `Last Closed Seconds` 0.55초) 덜 뜬다(`Last Open Amount` 0.45). 그 뒤 `Final Close Seconds`(1.6초)에 걸쳐 감고 `Black Hold Seconds`(1초) 검은 화면 뒤 원인 화면(`잠들어 버림`)으로 넘어간다. `Advance To Next Day`를 켜면 원인 화면 없이 바로 `RestartMainGame()`을 부른다. 그동안 고개가 `Head Drop Degrees`(9도) 아래·`Head Tilt Degrees`(5도) 옆으로 처진다. 전체 약 6초.
- 장면 동안 게임기는 `HandheldConsoleView.SetForceLowered`로 내린 채 고정한다. 판정·`timeScale`·오버레이는 매니저 그대로라 R·`Retry?`로 건너뛸 수 있다. 게임오버 스팅어는 장면 동안 미뤘다가(`ScreenTransitionAudio`의 `Fall Asleep Scene` 대기) 원인 화면이 드러날 때 낸다. 별도 소리는 없고 방 환경음이 게임오버에서 줄어드는 것을 그대로 쓴다.
- 씬 배치는 `Tools > Art > Place Drowsiness`(`Assets/_Art/Editor/DrowsinessBuilder.cs`)가 만든다. 점프스케어 도구를 먼저 실행해야 한다. 다시 실행하면 `Drowsiness`·`FallAsleepScene`만 새로 만들며 저장하지 않는다. 새 UI·Image·AudioSource는 만들지 않는다.
- 개발·테스트에서는 `PlayerDrowsiness.SetValueForDevelopment(값)`으로 게이지를 정할 수 있다(1이면 다음 프레임에 잠듦).

## 게임오버 원인 화면

`MainGameEvents/GameOverCause`(`GameOverCauseScreen`)가 게임오버 화면의 `GameOverOverlay/Game over cause`(사망 원인과 요약 사이)에 이 판이 끝난 이유를 한 줄로 쓰고, 잠시 보여 준 뒤 다음 일차를 시작한다. 예전에는 연출이 끝나자마자 재시작해 Retry 화면이 잠깐 비치고 넘어갔다.

- **엄마 발각**: 어떤 등장에 들켰는지 `Event Causes` 목록(이벤트 ↔ 문구)에서 찾는다. 기본은 문 방문·돌진·창문·옷장·모니터·천장 여섯 가지이며, 목록에 없으면 `Caught Fallback`(`엄마에게 들켰다`)을 쓴다. Director가 게임오버 순간 이벤트를 먼저 정리해도 되도록 직전 프레임의 `ActiveEvent`를 기억한다.
- **목숨 소진**: 로드된 `MiniGame##` 씬(MiniGame00 제외)의 `MiniGameScreenUI.startTitle`로 `Lives Depleted Format`(`'{0}'에서 마지막 목숨을 잃었다`)을 채운다. 찾지 못하면 `Lives Depleted Fallback`.
- **잠듦**: `Fell Asleep Text`(`게임기를 내려놓고 버티다 잠들어 버렸다`).
- **진행**: 세 게임오버 연출(점프스케어·목숨 소진·잠듦)이 끝나고 재시작 중이 아닐 때부터 `Hold Seconds`(4초, 실제 시간)를 센 뒤 `RestartMainGame()`을 부른다. `Auto Advance`를 끄면 R·`Retry?`를 누를 때까지 머문다. 그 전에 R·`Retry?`로 언제든 넘어갈 수 있다.
- 재시작이 확정돼 검은 일차 화면이 준비되면(`Phase == Prepared`) 게임오버 오버레이를 끈다. 두 Canvas의 정렬 순서가 같아(32767) 일차 화면 위에 Retry 화면이 잠깐 남던 문제를 막는다.
- 판정·`timeScale`·매니저 코드는 바꾸지 않는다. 배치는 `Tools > Art > Place Game Over Cause`(`Assets/_Art/Editor/GameOverCauseBuilder.cs`, Feedback FX·점프스케어·목숨 소진·졸음 도구 다음, 저장 안 함)이며, 원인 Text를 만들고 사망 원인·요약 위치를 옮긴 뒤 목숨 소진·잠드는 장면의 `Advance To Next Day`를 끈다.

## 게임오버·경고 연출

`Tools > Art > Place MainGame Feedback FX`(`Assets/_Art/Editor/MainGameFeedbackBuilder.cs`)가 아래 구성을 MainGame에 배치한다. 다시 실행하면 도구가 만든 오브젝트만 지우고 새로 만들며, 저장은 하지 않는다. 추가 UI는 Text뿐이며 새 Image는 만들지 않는다.

- **사망 원인**: 게임오버 화면의 `Game over reason`(한석민 `MainGameArtworkHUD`가 씀)에 `사망 원인 · 엄마에게 발각`, `사망 원인 · 목숨 소진`, `사망 원인 · 잠들어 버림` 중 하나를 표시한다. 어떤 엄마 이벤트였는지는 아래 원인 문구가 맡는다. 글꼴은 안내 문구용 `DungGeunMo SDF`(크기 34)다.
- **결과 요약**(`GameOverOverlay/Game over summary`, `GameOverSummary`): 사망 원인 아래 `N일차 · 클리어 n/18`을 흐리게 표시한다. `Format`으로 문구를 바꾼다. 목표 수는 `MiniGameManager.TotalMiniGamesToClear`를 읽는다. `JumpscareView`는 계속 오버레이의 마지막 자식이다.
- **일차 시계**(`DayTransitionCanvas/ClockText`, `DayTransitionClock`): 일차 문구 아래에 `PM 11:41`처럼 표시하고 콜론이 깜빡이며, `Tick After Seconds`(0.8초) 뒤 1분이 넘어간다. 일차마다 `Minutes Per Day`(17분)씩 늦어진다. 같은 CanvasGroup 아래라 일차 문구와 함께 페이드된다.
- **발각 경고 비네트**(`MainGameEvents/DetectionWarningVignette`): 게임기를 숨긴 동안 Director의 발각 구간이면 붉은 Vignette 전역 Volume(우선순위 40, 프로필 `Assets/_Art/Settings/DetectionWarningProfile.asset`)의 가중치를 `Minimum Pulse`~1 사이로 맥동시킨다. 게임기를 든 상태의 발각은 즉시 게임오버이므로 대상이 아니다. 게임오버·목표 달성 시 꺼진다.
- **문틈 불빛**(`MainGameEvents/HallwayDoorLight`): 엄마가 올 때 자동으로 켜는 동작은 기본으로 꺼져 있다(`Glow On Approach` 끔). 목숨 소진 장면도 기본으로는 켜지 않는다(`Light Door Gap`). `Glow On Approach`를 켜면 연결된 발소리 AudioSource(문 방문·돌진·발소리만·천장 등장의 `footstepsSource`, 같은 소스는 한 번만)가 재생 중이거나 방문이 닫혀 있지 않을 때 문 아래 `DoorGapStrip`(Unlit 띠, 머티리얼 `M_DoorGapGlow`)과 `DoorSpillLight`(그림자 없는 Point Light)를 `Fade Seconds`에 걸쳐 켠다. 색은 PropertyBlock으로만 바꾼다. 문 위치를 옮기면 도구를 다시 실행한다.

## 1인칭 게임기와 손

`Base/Main Camera/HandheldConsoleRig`는 게임기(`HandheldConsole` 프리팹)와 그것을 쥔 손이다. `HandheldConsoleView`가 게임기 화면(`Screen` 렌더러)을 매니저의 미니게임 viewport(기본 70%)에 맞춰 매 프레임 위치·크기를 정하므로, 미니게임 화면이 게임기 화면 안에 그려진 것처럼 보인다. 70% viewport에서는 게임기 폭이 화면보다 넓어 그립과 손은 화면 좌우 바깥에 걸친다. 16:9가 아닌 해상도에서는 화면 쪽이 viewport를 덮도록 맞추고 남는 부분은 꺼진 화면색으로 보인다.

- Shift로 숨기면 게임기를 가슴 쪽 이불 속으로 눕히며 내리고(`Lower Seconds`, 기본 0.3초), 다 내려가면 게임기·손 렌더러를 끄고 침대 위 몸의 쉬는 팔(`Map/PlayerInBed/Arms`)을 켠다. Shift를 놓으면 쉬는 팔을 바로 감추고 게임기를 다시 든다(`Raise Seconds`, 기본 0.12초). 목표 달성 뒤에도 게임기를 내린다.
- 이 동작은 화면 연출일 뿐이다. 숨김·발각 판정(`IsMiniGameHidden`)과 미니게임 화면 숨김은 매니저가 Shift 입력 즉시 처리한다.
- 게임기가 제자리에 있지 않은 동안(주로 다시 드는 0.12초) 미니게임 카메라가 켜져 있으면, 그 카메라의 `targetTexture`를 잠시 RenderTexture로 바꿔 게임기 화면(`M_Console_ScreenLive`, Unlit)에 그린다. 그래서 미니게임 화면이 게임기 모델을 따라 기울고 움직인다. 제자리에 오면 `targetTexture`를 비워 원래처럼 매니저 viewport에 직접 그린다. 매니저가 정한 카메라 rect·depth·enabled는 바꾸지 않는다.
- 옮겨 그리는 동안에는 방 카메라의 색 보정이 미니게임 화면에도 한 번 더 걸려 조금 연하고 붉게 보이며 한 프레임 늦다. 짧은 순간이라 눈에 띄지 않게 `Raise Seconds`를 짧게 둔다. 이 기능을 끄려면 `Live Screen Material`을 비운다.
- 내리는 모양은 `Lower Drop`(화면 높이 배수, 0.85), `Lower Forward`(앞으로 밀리는 거리, 0.15), `Lower Tilt Degrees`(윗부분이 앞으로 눕는 각도, 55°)로 조절한다. `Lower Drop`이 너무 크면 중간에 일찍 화면 밖으로 빠져 눕는 동작이 보이지 않는다. 연출은 실제 시간으로 진행해 게임오버의 timeScale 0에도 멈추지 않는다.
- 매니저 상태(`IsMiniGameHidden`, `IsGameFinished`, `MiniGameViewportRect`)는 조회만 하며 viewport·숨김 정책은 바꾸지 않는다.
- `SetForceLowered(bool, immediate)`는 연출용 강제 내림이다. 켜 두는 동안 Shift 상태와 상관없이 게임기를 내린 상태로 두며, `immediate`면 내리는 애니메이션 없이 바로 쉬는 팔로 바꾼다. 발각 점프스케어와 목숨 소진 장면이 사용하며 숨김·발각 판정에는 영향이 없다.
- `ForceLowerOver(seconds)`는 같은 강제 내림을 지정한 시간에 걸쳐 한다(목숨 소진 장면의 내리치기). 해제는 `SetForceLowered(false, ...)`이며 내리는 시간도 기본값으로 돌아간다.
- `SetExternalShake(degrees)`는 연출용 손 떨림이다. 0보다 큰 동안 게임기가 움직이는 것으로 보고 미니게임 화면을 게임기 화면 텍스처로 옮겨 그린다(연출 카메라에도 화면이 보이게). 0이면 끈다.
- Inspector의 `Screen Distance`는 카메라에서 게임기 화면까지의 거리다. Near Clip(0.3)보다 커야 버튼·엄지가 잘리지 않는다. 거리를 바꿔도 화면 정렬은 유지되고 게임기의 실제 크기만 달라진다.
- 편집 모드에서는 매 프레임 갱신되지 않으므로 컴포넌트 우클릭 → `Fit To Viewport Now`로 배치를 다시 맞춘다. 쉬는 팔 전환은 플레이 중에만 한다.
- 손 모양·쉬는 팔은 `Tools > Art > Build Player In Bed`(`Assets/_Art/Editor/PlayerInBedBuilder.cs`)로 다시 생성한다. 씬 배치·참조 연결은 `Tools > Art > Place Handheld Console Rig (Active Scene)`이다.
- PlayMode `MainGameHandheldConsoleTests`가 화면 정렬과 숨김 전환을 검증한다.

## 상하좌우 시선 조작

`Base/Main Camera`에 `MainGameCameraLookController`를 미리 배치하고 같은 씬의 MiniGameManager를 연결한다. **Shift로 게임기를 내려놓은 동안** 커서를 숨기고 화면 중앙에 고정한다. 클릭 없이 마우스를 오른쪽으로 움직이면 시선이 오른쪽(창문), 왼쪽으로 움직이면 왼쪽(책상)으로 돈다. 위쪽 마우스 이동·↑는 올려다보기, 아래쪽 마우스 이동·↓는 내려보기다. 마우스의 각 축에서 데드존을 넘은 이동량에 감도를 곱하며 같은 축에서 입력이 겹치면 방향키를 우선한다. 좌우 방향키와 상하 마우스 조합은 함께 쓸 수 있다. Shift를 놓으면 커서가 다시 보이고 자유롭게 움직이며, 카메라는 마지막 상하좌우 시선을 유지한다. 전체 MainGame을 Retry할 때 최초 시선으로 돌아온다.

창 포커스 상실, 게임오버, 목표 달성, 카메라 비활성화, 씬 종료 시 커서를 풀어준다. 커서를 다시 고정하는 첫 프레임의 마우스 델타는 건너뛰어 중앙 이동으로 인한 화면 튐을 방지한다. 개발자 도구는 게임기를 든 상태에서 먼저 열 수 있으며, 패널을 펼친 동안에는 Shift를 누르고 있어도 커서를 풀어 버튼을 조작하게 한다. 패널을 닫으면 마우스 시점 조작이 재개된다.

Inspector에서 다음 항목을 조절한다.

- `Left Yaw Offset`: 최초 카메라 회전으로부터 왼쪽 끝까지의 수평 각도(도). 현재 약 `-50.17`이며 책상·모니터 방향이다.
- `Right Yaw Offset`: 오른쪽 끝까지의 수평 각도(도). 현재 약 `30.52`이며 창문 방향이다.
- `Look Up Limit Degrees`: 최초 시선에서 위로 볼 수 있는 최대 각도. 기본 20도다.
- `Look Down Limit Degrees`: 최초 시선에서 아래로 볼 수 있는 최대 각도. 기본 0도이므로 아래쪽 입력은 처음 각도까지만 복귀한다. 더 내려다보려면 이 값을 늘린다.
- `Rotation Speed Degrees Per Second`는 방향키의 상하좌우 각속도(도/초)이며 기본값은 약 66.89다.
- `Mouse Sensitivity`는 각 축의 1픽셀당 회전 각도이며 기본값은 0.1이다. 낮추면 같은 마우스 움직임에 더 천천히 회전한다.
- `Mouse Dead Zone Pixels`는 한 프레임에 각 축에서 무시할 픽셀 수이며 기본값은 2다. 높이면 작은 손떨림을 더 무시한다. 데드존을 넘은 거리만 반영하므로 경계를 넘는 순간에도 부드럽게 움직인다.

카메라 위치·기울기·시야각과 Additive 미니게임 카메라는 유지한다. 상하 각도는 명시적인 입력으로만 바꾸며, 좌우 각도에 따른 자동 상향 회전이나 FOV 보정은 하지 않는다. Tab 정지, 엄마 이벤트, 목숨과 누적 클리어 수도 이 컴포넌트의 책임이 아니다. 매니저의 Update와 Director의 발각 판정 뒤 LateUpdate에서 회전하며, 게임오버·목표 달성·일차 전환 중에는 시선 입력을 받지 않는다. 미니게임 교체 중에도 숨김 상태라면 조작할 수 있다. Inspector 각도를 실행 중 좁히면 조작 가능한 다음 프레임에 새 범위로 보정한다.

PlayMode `MainGameCameraLookTests`는 방향키와 중앙 고정 마우스의 방향·회전 한계, Inspector 감도·데드존의 즉시 반영, 커서 수명, 수평 회전과 FOV, Tab 정지와 메인 시간, 미니게임 교체 및 전체 재시작을 검증한다. `MainGameDeveloperToolsTests`는 패널을 펼쳤을 때 커서가 풀리고 마우스 입력이 UI에 전달되는지도 검증한다.

PlayMode의 `MainGameEventIntegration` 카테고리는 28:7:10:10:10:10:8:7:5:5 가중치 경계(엄마 등장 75%, 안전 연출 25%), 문 방문과 돌진, 창문 개폐, 옷장·컴퓨터·천장 등장과 방문 퇴장, 안전한 빈 옷장·빈 창문·의자 연출, 발각과 취소, 공통 외형, 개발자 버튼을 검증한다. `MainGameCeilingVisitEventTests`는 실제 스킨 메시의 천장 통과 여부와 기는 관절 동작, 보통·어려움 전체 흐름, 성장 시작 발각과 중간 취소 복원을 검사한다. `MiniGamePauseIntegrationTests`는 입력·숨김 조합을 검증한다. 목표 18회 달성 시 이벤트는 중단되고 `MainGameAllClear`가 아래 올 클리어 연출을 진행한다.

## 올 클리어 연출과 홈 복귀

`AllClearCanvas → Main Game All Clear`가 `MiniGameManager.GameFinished`를 구독한다. 마지막 미니게임의 기존 PASS·클리어음 대기를 끝낸 뒤, 게임기를 든 채 화면 내부에서 검은 화면 0.5초 → 배경만 0.5초 → ALL CLEAR 문구·색종이·폭죽·축하음 순서로 공개한다. 100×75 원화 바깥의 게임기 여백은 검은색으로 유지한다. Shift로 숨긴 채 성공하면 화면을 복원하고 게임기를 다시 든다. 문구 공개 후 기본 1초 뒤 흰색 둥근모 글꼴의 `홈으로` 버튼을 켠다. 해당 컴포넌트의 `Black Screen Seconds`, `Background Only Seconds`, `Home Delay Seconds`에서 각 시간을 조절한다. 연출은 실제 시간 기준으로 진행하며, 엄마 이벤트는 검은 화면 단계부터 계속 중단된 상태다.

- 원본 그림: `Assets/_Art/Sprites/clear`의 배경과 A·L·C·E·R PNG. Point 필터·무압축·밉맵 없음으로 100×75 구성과 4:3 비율을 유지한다.
- `AllClearCanvas/Celebration/PixelArtwork`: 원본 좌표의 글자 8개, 색종이·폭죽용 `AllClearCelebrationGraphic`, `HomeButton`. 모든 UI는 하이어라키에 미리 저장하며 실행 중 Image 오브젝트를 만들지 않는다.
- 검은 화면은 기존 `Celebration` Image를 검게 바꾸고 `PixelArtwork/Background`를 잠시 감추는 방식이다. 배경 공개 시 씬에 저장된 원래 색을 복원하며, 문구 공개 전에는 글자·색종이·폭죽·축하음·홈 버튼을 시작하지 않는다.
- 마지막 미니게임 씬의 카메라를 `MiniGameManager.MiniGameCamera`로 받아 Screen Space - Camera Canvas에 연결한다. 동일한 viewport·CRT·게임기 이동 중 RenderTexture 경로를 사용한다. 게임 로직·결과 구독·BGM·기존 미니게임 Canvas와 Raycaster는 종료하고, 하트 HUD는 숨긴다. 카메라와 씬은 홈 복귀까지 남긴다. 화면 조명도 유지한다.
- 글자 등장·물결, 초기 양쪽 색종이, 반복 폭죽은 참고 HTML의 수식을 사용한다. 연출용 난수는 별도 `System.Random`으로 게임 추첨을 소비하지 않는다.
- `AllClearCanvas/EndingAudio → Audio Source → Volume`: 엔딩 전체 음량. UI 믹서 그룹으로 재생하며 `GameAudio`의 `AllClearCelebration`과 `AllClearFirework`를 사용한다. 축하음은 참고 HTML의 523·659·784·1047Hz 사각파, 두 번의 폭죽과 지수 감쇠를 PCM으로 옮긴 것이다. 반복 폭죽만의 배율은 `Firework Volume`이다.
- `홈으로`는 `MenuManager.ReturnToLobby()`를 호출한다. `MiniGameManager.PrepareToLeaveMainGame()`가 이전 싱글턴을 MainGame에 돌려놓아 함께 정리하고, Lobby는 Single 모드로 로드한다. 이후 새 게임은 기존 `NextScene()` 경로에서 1일차·목숨 3개·클리어 0회로 시작한다.
- 평소에는 Canvas와 GraphicRaycaster를 모두 꺼 투명한 엔딩 배경이 클릭을 가로채지 않게 한다. 엔딩 중 게임·엄마 이벤트를 다시 시작하지 않는다.

배치 도구는 `Tools → Art → Configure All Clear Ending`이다. 기존 오브젝트를 재사용하며 등록된 공용 음원 교체는 보존한다. PlayMode의 `MainGameDeveloperToolsTests.AllClear_…`는 18번째 실제 성공부터 게임기 유지·화면 내부 배치·홈 클릭·Lobby 복귀·새 세션과 Shift 숨김 중 성공·엄마 이벤트 중단을 검증한다.

## 어려움 문 방문·돌진의 문틈 재등장

일반 `MotherDoorVisitEvent`와 돌진 `MotherDoorRushEvent`는 퇴장 후 `MainGameEvents/DoorGapPeek`의 `MotherDoorGapPeek.CloseAfterExit()`를 공유한다. 보통에서는 기존처럼 바로 닫는다. 어려움에서는 해당 방문이 끝날 때 조건부 50%로 문을 일부 닫아 멈추고, 그때부터 0.5초 기다린 뒤 같은 엄마 모델이 문틈에서 0.8초 지켜본다. 엄마를 숨긴 후 문을 완전히 닫고 방문을 끝낸다. Director에 별도 이벤트나 가중치를 추가하지 않으며, 첫 문 방문 고정 규칙에도 영향을 주지 않는다.

- 확률·문틈·시간: `Assets/Settings/MainGame/HardDifficulty.asset → 문 방문·돌진의 문틈 재등장`. 기본 `재등장 확률` 50%, `남겨둘 문 열림 정도` 0.3, `문틈 정지 후 등장 대기` 0.5초, `문틈 관찰 시간` 0.8초다. 열림 정도는 각도 자체가 아니며 DoorController의 Open Angle·Easing을 적용한 진행값이다.
- 엄마 위치·숙인 각도: `MainGameEvents/DoorGapPeek/PeekPoint`의 Transform. 기본은 기존 출입 경로 뒤에서 몸을 앞으로 숙여 문틈을 바라보도록 배치한다. 문틈 크기를 크게 바꾸면 이 위치도 함께 맞춘다. 새 엄마나 Image 오브젝트를 만들지 않는다.
- `PeekPoint/FaceLight`는 관찰 중에만 얼굴을 비추는 좁은 보조 조명이다. 해당 Light의 Intensity·Range·Spot Angle로 조절하며, 정상 퇴장·취소·게임오버에서는 꺼진다.
- 문이 일부 열린 대기·관찰·최종 닫힘 모두 원래 방문의 `IsRunning`과 발각 시계를 유지한다. 완전히 닫힐 때까지 게임기가 보이면 기존 `CaughtByMother` 게임오버·Retry를 사용한다. 심장 소리도 같은 위험 구간을 따른다.
- `DoorController.MoveToOpenness()`는 기존 속도·이징을 유지한다. 부분 정지는 완전 개폐 완료 신호를 보내지 않으며, `DoorMovementAudio`는 최종 Close에서 기존 설정의 닫힘 소리를 한 번 재생한다.
- 게임오버·지정 이벤트 교체·씬 종료의 Cancel은 코루틴과 문틈 상태를 함께 정리한다. 취소된 대기 뒤에 엄마가 늦게 나타나지 않도록 세대 토큰도 확인한다.

배치는 `Tools → Art → Configure Hard Door Gap Peek`로 연결한다. 이미 있는 PeekPoint의 사용자 위치는 유지한다. `MainGameDoorGapPeekTests`는 실제 보통/어려움 씬에서 두 방문의 50% 경계, 0.5/0.8초, 완전 닫힘 전 발각, 취소 복원을 검증한다.
