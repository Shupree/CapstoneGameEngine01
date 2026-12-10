using UnityEngine;

// 출력 그룹은 음원의 파일명보다 사용 문맥으로 정합니다. 게임오버 장면의 발소리는 GameOver에 속합니다.
public enum SoundBus
{
    [InspectorName("메인 이벤트")] MainEvent,
    [InspectorName("심장 소리")] Heartbeat,
    [InspectorName("미니게임")] MiniGame,
    [InspectorName("UI")] UI,
    [InspectorName("게임오버 연출")] GameOver
}

public enum SoundId
{
    Footsteps, WindowKnock, ClosetNoise, ComputerNoise, HeartbeatFast,
    JumpscareScream, JumpscareStatic, LivesDepletedSlam, DoorBang, SwitchClick,
    // 현재 이벤트에서는 사용하지 않는 기존 파일도 목록에 표시하되 자동 재생에 연결하지 않습니다.
    LegacyHeartbeatBasic, UnusedWindowOpen,
    // 기존 에셋에 저장된 ID 번호를 바꾸지 않도록 새 음원은 끝에 추가합니다.
    DoorOpen, DoorClose,
    // 기존 문 효과음 ID도 유지하면서 로비 공용 클릭음을 추가합니다.
    UIClick,
    // 에셋에 직렬화한 기존 번호를 보존하며 모든 미니게임의 성공음을 공유합니다.
    MiniGameClear,
    // 저장된 기존 음원 ID를 유지하고 BGM 세 곡도 공용 음원 교체 경로를 사용합니다.
    MiniGameBgmPlayful, MiniGameBgmTension, MiniGameBgm02,
    // MainGame 방 환경음 루프입니다. MainGameAmbience가 MainEvent 그룹으로 재생하며 기존 번호를 바꾸지 않도록 끝에 둡니다.
    AmbienceRoomTone, AmbienceCrickets, AmbienceFridge, AmbienceClock,
    // 주인공 동작음입니다. PlayerFoley가 Shift 숨김 전환의 이불 바스락과 숨김 중 숨소리로 재생합니다.
    PlayerBlanketLower, PlayerBlanketRaise, PlayerBreathing,
    // 화면 전환 소리입니다. ScreenTransitionAudio가 일차 전환 화면과 게임오버 Retry 화면 공개 때 재생합니다.
    TransitionDayClock, GameOverStinger,
    // 로비(타이틀 화면) 배경음입니다. LobbyMusic이 어두운 드론 루프와 간격을 두고 반복하는 오르골을 재생합니다.
    LobbyDrone, LobbyMusicBox,
    // 목숨 소진 장면에서 문이 열린 뒤 커지는 이명입니다. 비어 있으면 MotherLivesDepletedScene의 합성을 사용합니다.
    LivesDepletedRinging,
    // 다른 팀원이 추가한 환경음·동작음·전환음 번호도 유지하면서 승인된 BGM을 뒤에 추가합니다.
    MiniGameBgmDanceDrive, MiniGameBgmBubbleCircuit, MiniGameBgmNeonSwitch,
    // HTML의 사각파 축하음과 반복 폭죽입니다. 엔딩 UI가 UI 그룹의 전용 소스로 재생합니다.
    AllClearCelebration, AllClearFirework
}
