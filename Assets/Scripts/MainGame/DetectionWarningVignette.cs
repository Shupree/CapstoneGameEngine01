using UnityEngine;
using UnityEngine.Rendering;

// 게임기를 숨긴(Shift) 상태에서 엄마 이벤트의 발각 구간이면 화면 가장자리를 붉게 맥동시켜 "지금 들면 걸린다"를 알립니다.
// 발각 판정·심장 소리는 기존 Director·MainGameHeartbeat가 그대로 담당하고, 이 컴포넌트는 전역 Volume(붉은 Vignette)의 가중치만 바꿉니다.
// 게임기가 보이는 상태의 발각 구간은 Director가 즉시 게임오버로 처리하므로 경고 대상이 아닙니다.
// 씬 배치는 Tools > Art > Place MainGame Feedback FX가 만듭니다.
public sealed class DetectionWarningVignette : MonoBehaviour
{
    [SerializeField] private MiniGameManager miniGameManager;
    [SerializeField] private MainGameEventDirector eventDirector;
    [SerializeField] private Volume volume;
    [SerializeField, Range(0f, 1f)] private float minimumPulse = 0.45f;
    [Tooltip("맥동 횟수(초당).")]
    [SerializeField, Min(0.1f)] private float pulsePerSecond = 1.6f;
    [Tooltip("경고가 켜지고 꺼지는 속도(가중치/초).")]
    [SerializeField, Min(0.1f)] private float fadeSpeed = 4f;

    private void OnDisable()
    {
        if (volume != null) volume.weight = 0f;
    }

    private void Update()
    {
        if (volume == null) return;
        bool danger = miniGameManager != null && eventDirector != null && miniGameManager.IsMiniGameHidden
            && !miniGameManager.IsGameOver && !miniGameManager.IsGameFinished && eventDirector.IsDetectionActive;
        float pulse = Mathf.Lerp(minimumPulse, 1f, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f * pulsePerSecond));
        float target = danger ? pulse : 0f;
        volume.weight = Mathf.MoveTowards(volume.weight, target, fadeSpeed * Time.unscaledDeltaTime);
    }
}
