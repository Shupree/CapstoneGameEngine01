using System;
using System.Collections.Generic;

// 로비에서 새로 시작할 때만 교체합니다. 매니저가 넘기는 실제 시각을 사용해 일차 사이의 연출과 로딩도 총시간에 포함합니다.
public sealed class MainGameRunRecord
{
    public readonly struct DayResult
    {
        public int Day { get; }
        public int Stage { get; }
        public long Seconds { get; }
        public bool Cleared { get; }
        // 씬이 사라져도 당시 게임 제목과 원인 화면의 실제 문구를 복원할 수 있게 문자열만 보관합니다.
        public string MiniGameTitle { get; }
        public string FailureReason { get; }

        public DayResult(int day, int stage, long seconds, bool cleared, string miniGameTitle, string failureReason)
        {
            Day = day;
            Stage = stage;
            Seconds = seconds;
            Cleared = cleared;
            MiniGameTitle = miniGameTitle;
            FailureReason = failureReason;
        }
    }

    private readonly List<DayResult> days = new List<DayResult>();
    private double startedAt, dayStartedAt;
    private int currentDay;
    public IReadOnlyList<DayResult> Days => days;
    public MainGameDifficulty Difficulty { get; private set; }
    public long TotalSeconds { get; private set; }

    // 로비 대기 시간은 제외하고 첫 MainGame 진입 시 난이도와 시작 시각을 함께 확정합니다.
    public void BeginDay(int day, double now)
    {
        if (currentDay == 0)
        {
            startedAt = now;
            Difficulty = MainGameDifficultySession.Selected;
        }
        currentDay = day;
        dayStartedAt = now;
    }

    // 개별 목숨 차감은 기록하지 않습니다. 같은 날 여러 종료 신호가 와도 첫 결과만 남깁니다.
    public void EndDay(int stage, bool cleared, double now, string miniGameTitle, string failureReason)
    {
        if (currentDay == 0 || (days.Count > 0 && days[days.Count - 1].Day == currentDay)) return;
        days.Add(new DayResult(currentDay, stage, (long)Math.Max(0, now - dayStartedAt), cleared, miniGameTitle, failureReason));
        if (cleared) TotalSeconds = (long)Math.Max(0, now - startedAt);
    }
}
