using UnityEngine;

public enum MainGameDifficulty { Normal, Hard }

// 씬 재생성에 영향받지 않는 이번 실행의 선택값입니다. Retry는 유지하고 로비의 확정 버튼만 변경합니다.
public static class MainGameDifficultySession
{
    public static MainGameDifficulty Selected { get; private set; } = MainGameDifficulty.Normal;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetForApplicationStart() => Select(MainGameDifficulty.Normal);

    public static void Select(MainGameDifficulty difficulty) => Selected = difficulty;
}
