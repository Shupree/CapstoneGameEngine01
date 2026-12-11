using UnityEngine;

// 로비에서 고르는 순서(왼쪽 → 오른쪽)와 같습니다. Hardcore는 어려움의 엄마 이벤트 설정에 목숨만 1개로 줄인 단계입니다.
public enum MainGameDifficulty { Normal, Hard, Hardcore }

// 씬 재생성에 영향받지 않는 이번 실행의 선택값입니다. Retry는 유지하고 로비의 확정 버튼만 변경합니다.
public static class MainGameDifficultySession
{
    public static MainGameDifficulty Selected { get; private set; } = MainGameDifficulty.Normal;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetForApplicationStart() => Select(MainGameDifficulty.Normal);

    public static void Select(MainGameDifficulty difficulty) => Selected = difficulty;

    /// <summary>엄마 이벤트에 어려움 설정(HardDifficulty.asset)을 쓰는 난이도인지 여부입니다(어려움·하드코어).</summary>
    public static bool UsesHardProfile(MainGameDifficulty difficulty) => difficulty != MainGameDifficulty.Normal;

    /// <summary>로비 버튼·안내에 쓰는 표시 이름입니다.</summary>
    public static string DisplayName(MainGameDifficulty difficulty) => difficulty switch
    {
        MainGameDifficulty.Hard => "어려움",
        MainGameDifficulty.Hardcore => "하드코어",
        _ => "보통",
    };
}
