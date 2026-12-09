using System.Collections;
using UnityEngine;

// 기존 창문의 노크와 개폐만 재사용하는 안전한 연출입니다. 엄마 참조나 게임오버 호출은 갖지 않습니다.
public sealed class MotherWindowScareEvent : MainGameEventBase
{
    public enum ScarePhase { Idle, FirstKnock, AfterFirstKnock, SecondKnock, AfterSecondKnock, Opening, Open, Closing }

    [SerializeField] private WindowController window;
    [SerializeField] private AudioSource windowSource;
    [SerializeField] private AudioClip knockClip;

    [Header("Window Scare Timing (Seconds)")]
    [Tooltip("첫 번째 노크가 완전히 끝난 뒤 두 번째 노크까지의 대기 시간입니다.")]
    [SerializeField, Min(0f)] private float afterFirstKnockDelay = 1f;
    [Tooltip("두 번째 노크가 완전히 끝난 뒤 창문이 열리기 시작할 때까지의 대기 시간입니다.")]
    [SerializeField, Min(0f)] private float afterSecondKnockDelay = 1f;
    [Tooltip("창문이 완전히 열린 뒤 닫기 시작할 때까지 유지하는 시간입니다.")]
    [SerializeField, Min(0f)] private float openHoldSeconds = 1f;
    [Tooltip("기존 창문과 같은 방식으로 열리는 데 걸리는 시간입니다. 개폐음은 재생하지 않습니다.")]
    [SerializeField, Min(0.01f)] private float windowOpenSeconds = 0.8f;
    [Tooltip("닫힘이 끝나야 이벤트가 완료되고 다음 이벤트 대기를 시작합니다.")]
    [SerializeField, Min(0.01f)] private float windowCloseSeconds = 0.8f;

    private AudioClip originalClip;
    private bool originalLoop;
    private bool hasSavedAudio;
    public ScarePhase Phase { get; private set; }
    public override bool CanRun => window != null && window.isActiveAndEnabled && window.IsConfigured &&
        windowSource != null && windowSource.isActiveAndEnabled && knockClip != null;
    // Director와 심장 소리가 공유하는 위험 구간은 창문이 열린 동안을 포함해 항상 꺼 둡니다.
    public override bool IsDetectionActive => false;

    // 어려움의 시간만 복사합니다. 배우·소리·경로와 발각 조건은 기존 이벤트 구현을 공유합니다.
    public override void ApplyDifficulty(MainGameDifficultyProfile profile)
    {
        var timing = profile.windowScare;
        afterFirstKnockDelay = Mathf.Max(0f, timing.afterFirstKnockDelay);
        afterSecondKnockDelay = Mathf.Max(0f, timing.afterSecondKnockDelay);
        openHoldSeconds = Mathf.Max(0f, timing.openHoldSeconds);
        windowOpenSeconds = Mathf.Max(0.01f, timing.windowOpenSeconds);
        windowCloseSeconds = Mathf.Max(0.01f, timing.windowCloseSeconds);
    }

    protected override IEnumerator ExecuteEvent()
    {
        originalClip = windowSource.clip;
        originalLoop = windowSource.loop;
        hasSavedAudio = true;
        window.SetOpenImmediate(false);

        // 기존 등장 이벤트처럼 노크의 실제 재생 종료를 기다리고 그 뒤부터 각 간격을 셉니다.
        Phase = ScarePhase.FirstKnock;
        yield return PlayKnock();
        Phase = ScarePhase.AfterFirstKnock;
        yield return new WaitForSeconds(afterFirstKnockDelay);
        Phase = ScarePhase.SecondKnock;
        yield return PlayKnock();
        Phase = ScarePhase.AfterSecondKnock;
        yield return new WaitForSeconds(afterSecondKnockDelay);

        Phase = ScarePhase.Opening;
        window.Open(windowOpenSeconds);
        while (!window.IsOpen) yield return null;
        Phase = ScarePhase.Open;
        yield return new WaitForSeconds(openHoldSeconds);
        Phase = ScarePhase.Closing;
        window.Close(windowCloseSeconds);
        while (!window.IsClosed) yield return null;
        RestoreAudio();
        Phase = ScarePhase.Idle;
    }

    private IEnumerator PlayKnock()
    {
        // 실제 재생 종료를 기다리는 기존 흐름을 보존하고 공용 노크를 조회합니다.
        windowSource.clip = SoundManager.ResolveClip(SoundId.WindowKnock, knockClip);
        windowSource.loop = false;
        windowSource.Play();
        while (windowSource.isPlaying) yield return null;
    }

    private void RestoreAudio()
    {
        if (hasSavedAudio && windowSource != null)
        {
            windowSource.Stop();
            windowSource.clip = originalClip;
            windowSource.loop = originalLoop;
        }
        hasSavedAudio = false;
    }

    protected override void OnCancelled()
    {
        // 즉시 실행 전환·씬 종료·게임 종료는 공용 창문과 음향을 복원하고 남은 노크·개폐를 취소합니다.
        RestoreAudio();
        if (window != null) window.SetOpenImmediate(false);
        Phase = ScarePhase.Idle;
    }

    private void OnValidate()
    {
        afterFirstKnockDelay = Mathf.Max(0f, afterFirstKnockDelay);
        afterSecondKnockDelay = Mathf.Max(0f, afterSecondKnockDelay);
        openHoldSeconds = Mathf.Max(0f, openHoldSeconds);
        windowOpenSeconds = Mathf.Max(0.01f, windowOpenSeconds);
        windowCloseSeconds = Mathf.Max(0.01f, windowCloseSeconds);
    }
}
