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
    LegacyHeartbeatBasic, UnusedWindowOpen
}
