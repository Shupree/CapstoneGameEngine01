using UnityEngine;

// 기존 씬과 프로필의 연결을 유지하기 위해 열거형 순서는 그대로 두고 로비·엔딩의 이름만 DisplayName에서 바꿉니다.
public enum MainGameDifficulty { Normal, Hard, Hardcore }

// 씬 재생성에 영향받지 않는 이번 실행의 선택값입니다. Retry는 유지하고 로비의 확정 버튼만 변경합니다.
public static class MainGameDifficultySession
{
    public static MainGameDifficulty Selected { get; private set; } = MainGameDifficulty.Normal;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetForApplicationStart() => Select(MainGameDifficulty.Normal);

    public static void Select(MainGameDifficulty difficulty) => Selected = difficulty;

    /// <summary>보통과 어려움은 기존 HardDifficulty.asset의 엄마 이벤트 설정을 공유합니다.</summary>
    public static bool UsesHardProfile(MainGameDifficulty difficulty) => difficulty != MainGameDifficulty.Normal;

    /// <summary>로비 버튼·엔딩에 쓰는 표시 이름입니다.</summary>
    public static string DisplayName(MainGameDifficulty difficulty) => difficulty switch
    {
        MainGameDifficulty.Hard => "보통",
        MainGameDifficulty.Hardcore => "어려움",
        _ => "쉬움",
    };
}
