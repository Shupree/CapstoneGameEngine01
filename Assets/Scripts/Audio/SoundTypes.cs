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
    MiniGameBgmPlayful, MiniGameBgmTension, MiniGameBgm02
}
