using TMPro;
using UnityEngine;

// 일차 화면(DayTransitionCanvas) 아래쪽에 밤 시각을 디지털 시계처럼 보여 줍니다. 콜론이 깜빡이고 잠시 뒤 1분이 넘어갑니다.
// MainGameDayTransition의 흐름·입력 대기·일차 증가는 건드리지 않습니다. 같은 Canvas의 CanvasGroup 아래에 있어 일차 문구와 함께 페이드됩니다.
// 일차 화면은 전역 시간 정지 없이 진행되지만, 다른 연출과 맞춰 실제 시간(unscaled)으로 깜빡입니다.
// 씬 배치는 Tools > Art > Place MainGame Feedback FX가 만듭니다.
public sealed class DayTransitionClock : MonoBehaviour
{
    [SerializeField] private TMP_Text label;
    [Tooltip("1일차 화면의 시각(자정부터 분). 기본 23:41.")]
    [SerializeField, Min(0)] private int firstDayMinutes = 23 * 60 + 41;
    [Tooltip("일차가 하나 늘 때마다 늦어지는 분. 다시 걸릴수록 더 늦은 밤이 됩니다.")]
    [SerializeField, Min(0)] private int minutesPerDay = 17;
    [Tooltip("화면이 켜진 뒤 1분이 넘어가는 시점(초).")]
    [SerializeField, Min(0f)] private float tickAfterSeconds = 0.8f;
    [SerializeField, Min(0.05f)] private float blinkSeconds = 0.5f;

    private float shownAt;

    private void OnEnable()
    {
        shownAt = Time.unscaledTime;
        Refresh();
    }

    private void Update() => Refresh();

    private void Refresh()
    {
        if (label == null) return;
        float elapsed = Time.unscaledTime - shownAt;
        int minutes = firstDayMinutes + (MainGameDayTransition.CurrentDay - 1) * minutesPerDay + (elapsed >= tickAfterSeconds ? 1 : 0);
        minutes %= 24 * 60;
        int hour24 = minutes / 60, minute = minutes % 60;
        int hour12 = hour24 % 12 == 0 ? 12 : hour24 % 12;
        // 콜론 자리는 공백으로 바꿔 깜빡이게 합니다. 글자 폭이 바뀌지 않도록 고정폭 태그를 씁니다.
        bool colon = Mathf.FloorToInt(elapsed / blinkSeconds) % 2 == 0;
        label.text = $"{(hour24 < 12 ? "AM" : "PM")} <mspace=0.6em>{hour12:00}{(colon ? ":" : " ")}{minute:00}</mspace>";
    }
}
