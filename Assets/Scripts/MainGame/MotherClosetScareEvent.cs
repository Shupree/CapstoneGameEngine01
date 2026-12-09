using System.Collections;
using UnityEngine;

// 빈 옷장의 소리와 문짝만 제어하는 안전한 연출입니다. 엄마 참조나 게임오버 호출을 갖지 않습니다.
public sealed class MotherClosetScareEvent : MainGameEventBase
{
    public enum ScarePhase
    {
        Idle, FirstQuietSound, BetweenQuietSounds, SecondQuietSound, BeforeOpening,
        Opening, Open, Closing, AfterClosing, FinalSound
    }

    [SerializeField] private ClosetDoors closetDoors;
    [SerializeField] private AudioSource closetSource;
    [SerializeField] private AudioClip closetClip;

    [Header("Closet Scare Timing (Seconds)")]
    [Tooltip("첫 번째 작은 소리의 재생이 끝난 뒤 두 번째 작은 소리까지 기다리는 시간입니다.")]
    [SerializeField, Min(0f)] private float quietSoundInterval = 0.5f;
    [Tooltip("두 번째 작은 소리가 끝난 뒤 문 열림과 원래 음량의 세 번째 소리까지 기다리는 시간입니다.")]
    [SerializeField, Min(0f)] private float beforeOpenDelay = 1f;
    [Tooltip("문이 완전히 열린 뒤 닫기 시작할 때까지 유지하는 시간입니다.")]
    [SerializeField, Min(0f)] private float openHoldSeconds = 1f;
    [Tooltip("문이 완전히 닫힌 뒤 마지막 소리를 재생할 때까지 기다리는 시간입니다.")]
    [SerializeField, Min(0f)] private float afterCloseDelay = 0.5f;

    private const float QuietVolumeMultiplier = 0.75f;
    private float originalVolume;
    private bool hasSavedVolume;
    public ScarePhase Phase { get; private set; }
    public override bool CanRun =>
        closetDoors != null && closetDoors.isActiveAndEnabled && closetDoors.IsConfigured &&
        closetSource != null && closetSource.isActiveAndEnabled && closetClip != null;
    // Director와 심장 소리가 같은 공통 판정을 읽으므로 게임기를 열어 두어도 이 이벤트는 항상 안전합니다.
    public override bool IsDetectionActive => false;

    // 어려움의 시간만 복사합니다. 배우·소리·경로와 발각 조건은 기존 이벤트 구현을 공유합니다.
    public override void ApplyDifficulty(MainGameDifficultyProfile profile)
    {
        var timing = profile.closetScare;
        quietSoundInterval = Mathf.Max(0f, timing.quietSoundInterval);
        beforeOpenDelay = Mathf.Max(0f, timing.beforeOpenDelay);
        openHoldSeconds = Mathf.Max(0f, timing.openHoldSeconds);
        afterCloseDelay = Mathf.Max(0f, timing.afterCloseDelay);
    }

    protected override IEnumerator ExecuteEvent()
    {
        originalVolume = closetSource.volume;
        hasSavedVolume = true;
        closetSource.loop = false;
        closetDoors.CloseImmediately();

        // 기존 옷장 방문처럼 앞의 두 소리는 75% 음량으로 끝까지 재생하고 종료 시점부터 간격을 셉니다.
        Phase = ScarePhase.FirstQuietSound;
        PlaySound(QuietVolumeMultiplier);
        while (closetSource.isPlaying) yield return null;
        Phase = ScarePhase.BetweenQuietSounds;
        yield return new WaitForSeconds(quietSoundInterval);
        Phase = ScarePhase.SecondQuietSound;
        PlaySound(QuietVolumeMultiplier);
        while (closetSource.isPlaying) yield return null;
        Phase = ScarePhase.BeforeOpening;
        yield return new WaitForSeconds(beforeOpenDelay);

        Phase = ScarePhase.Opening;
        PlaySound(1f);
        closetDoors.Open();
        while (!closetDoors.IsOpen) yield return null;
        Phase = ScarePhase.Open;
        yield return new WaitForSeconds(openHoldSeconds);
        Phase = ScarePhase.Closing;
        closetDoors.Close();
        while (!closetDoors.IsClosed) yield return null;
        Phase = ScarePhase.AfterClosing;
        yield return new WaitForSeconds(afterCloseDelay);

        // 마지막 소리까지 끝나야 Director가 다음 이벤트 대기를 예약합니다.
        Phase = ScarePhase.FinalSound;
        PlaySound(1f);
        while (closetSource.isPlaying) yield return null;
        RestoreVolume();
        Phase = ScarePhase.Idle;
    }

    private void PlaySound(float multiplier)
    {
        closetSource.volume = originalVolume * multiplier;
        // 문 열림 소리가 길어도 마지막 소리 때문에 잘리지 않게 합니다. 두 소리 모두 원래 음량입니다.
        // 네 번의 소리와 마지막 재생 종료 대기는 바꾸지 않고 공용 클립만 조회합니다.
        closetSource.PlayOneShot(SoundManager.ResolveClip(SoundId.ClosetNoise, closetClip));
    }

    protected override void OnCancelled()
    {
        // 개발자 즉시 실행·씬 종료·게임 종료는 공통 Cancel을 통해 소리와 공용 문짝을 정리합니다.
        if (closetSource != null) closetSource.Stop();
        RestoreVolume();
        if (closetDoors != null) closetDoors.CloseImmediately();
        Phase = ScarePhase.Idle;
    }

    private void RestoreVolume()
    {
        if (hasSavedVolume && closetSource != null) closetSource.volume = originalVolume;
        hasSavedVolume = false;
    }

    // 네 대기 시간은 서로 독립적이며 음수로 입력되더라도 즉시 진행하는 0초로 보정합니다.
    private void OnValidate()
    {
        quietSoundInterval = Mathf.Max(0f, quietSoundInterval);
        beforeOpenDelay = Mathf.Max(0f, beforeOpenDelay);
        openHoldSeconds = Mathf.Max(0f, openHoldSeconds);
        afterCloseDelay = Mathf.Max(0f, afterCloseDelay);
    }
}
