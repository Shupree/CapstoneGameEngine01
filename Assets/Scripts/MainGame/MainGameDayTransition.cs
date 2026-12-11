using System.Collections;
using TMPro;
using UnityEngine;

// 씬에 배치한 검은 화면과 일차 글씨만 제어합니다. 생성과 입력 대기는 MiniGameManager가 담당합니다.
[DefaultExecutionOrder(-200)]
public sealed class MainGameDayTransition : MonoBehaviour
{
    public enum TransitionPhase { Prepared, Holding, Fading, Completed }

    [SerializeField] private Canvas overlayCanvas;
    [SerializeField] private CanvasGroup fadeGroup;
    [SerializeField] private TMP_Text dayText;
    [Header("Day Transition Timing (Seconds)")]
    [Tooltip("불투명한 검은 화면과 일차 글씨를 유지하는 시간입니다. 씬과 시작 화면 로드가 끝난 뒤부터 셉니다.")]
    [SerializeField, Min(0f)] private float holdSeconds = 1f;
    [Tooltip("검은 배경과 흰 글씨가 함께 사라지는 시간입니다. 게임오버의 0배 시간과 독립적으로 진행합니다.")]
    [SerializeField, Min(0f)] private float fadeSeconds = 1.5f;
    [SerializeField] private TransitionPhase phase;

    private static int currentDay = 1;
    public static int CurrentDay => currentDay;
    // MainGame 씬이 일차마다 파괴되어도 같은 플레이의 기록은 누적합니다.
    public static MainGameRunRecord Run { get; private set; } = new MainGameRunRecord();
    public int DisplayedDay { get; private set; }
    public TransitionPhase Phase => phase;
    public bool IsPlaying => IsConfigured && phase != TransitionPhase.Completed;
    private bool IsConfigured => overlayCanvas != null && fadeGroup != null && dayText != null;

    // 도메인 재로드를 끈 에디터 플레이에서도 새 실행은 반드시 1일차부터 시작합니다.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetForApplicationStart() => BeginNewSession();

    // 로비에서 새 게임으로 들어갈 때만 호출합니다. Retry는 이 초기화 대신 AdvanceDay를 사용합니다.
    public static void BeginNewSession()
    {
        currentDay = 1;
        Run = new MainGameRunRecord();
    }

    // 중복 요청을 차단한 MiniGameManager.RestartMainGame만 한 번 호출해야 합니다.
    public static void AdvanceDay()
    {
        if (currentDay < int.MaxValue) currentDay++;
    }

    private void Awake()
    {
        if (enabled) Prepare();
        else HideImmediately();
    }

    // Retry를 누른 순간에도 재로드 전의 같은 UI를 불투명하게 보여 씬 전환 사이 화면 노출을 막습니다.
    public void Prepare()
    {
        if (!IsConfigured) return;
        DisplayedDay = currentDay;
        dayText.text = $"{DisplayedDay}일차";
        fadeGroup.alpha = 1f;
        fadeGroup.blocksRaycasts = true;
        fadeGroup.interactable = false;
        overlayCanvas.enabled = true;
        phase = TransitionPhase.Prepared;
    }

    // UI는 미리 준비하고 로드가 끝난 뒤 이 코루틴을 실행합니다. 전역 Time.timeScale은 변경하지 않습니다.
    public IEnumerator PlayIntro()
    {
        if (!isActiveAndEnabled || !IsConfigured)
        {
            HideImmediately();
            yield break;
        }
        if (phase == TransitionPhase.Completed) yield break;
        if (phase != TransitionPhase.Prepared)
        {
            while (IsPlaying) yield return null;
            yield break;
        }

        phase = TransitionPhase.Holding;
        float elapsed = 0f;
        while (phase == TransitionPhase.Holding && elapsed < holdSeconds)
        {
            yield return null;
            elapsed += Time.unscaledDeltaTime;
        }
        if (phase != TransitionPhase.Holding) yield break;
        phase = TransitionPhase.Fading;
        elapsed = 0f;
        while (phase == TransitionPhase.Fading && elapsed < fadeSeconds)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / fadeSeconds);
            fadeGroup.alpha = 1f - Mathf.SmoothStep(0f, 1f, progress);
            yield return null;
        }
        if (phase == TransitionPhase.Fading) HideImmediately();
    }

    // 정상 완료·외부 게임오버·씬 종료가 모두 같은 정리를 사용해 투명한 UI가 클릭을 가로채지 않게 합니다.
    public void HideImmediately()
    {
        phase = TransitionPhase.Completed;
        if (fadeGroup != null)
        {
            fadeGroup.alpha = 0f;
            fadeGroup.blocksRaycasts = false;
        }
        if (overlayCanvas != null) overlayCanvas.enabled = false;
    }

    private void OnDisable() => HideImmediately();

    private void OnValidate()
    {
        holdSeconds = Mathf.Max(0f, holdSeconds);
        fadeSeconds = Mathf.Max(0f, fadeSeconds);
    }
}
