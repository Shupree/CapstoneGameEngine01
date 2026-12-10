using UnityEngine;

// 주인공 동작음: Shift로 게임기를 내릴 때·들 때 이불 바스락, 숨어 있는 동안 숨소리를 재생합니다.
// 매니저의 숨김 상태와 Director의 발각 구간을 조회만 하며, 숨김·발각 판정과 게임기 연출(HandheldConsoleView)은 바꾸지 않습니다.
// 엄마가 발각 구간에 있으면 숨을 참듯 숨소리를 빠르게 줄이고, 구간이 끝나면 다시 들리게 합니다.
// 두 AudioSource는 자식 오브젝트의 SoundSource(MainEvent)이며 크기는 각 AudioSource Volume에서 조절합니다.
// 배치는 Tools > Art > Place Player Foley가 만듭니다(저장 안 함).
[DefaultExecutionOrder(150)] // 매니저의 Shift 처리와 Director 갱신 뒤에 상태를 읽습니다(MainGameHeartbeat와 같은 순서).
[DisallowMultipleComponent]
public sealed class PlayerFoley : MonoBehaviour
{
    [Tooltip("조회 전용입니다. 비어 있으면 아무 소리도 내지 않습니다(싱글턴을 만들지 않음).")]
    [SerializeField] private MiniGameManager miniGameManager;
    [Tooltip("조회 전용입니다. 비어 있으면 숨 참기 없이 숨김 동안 숨소리를 계속 냅니다.")]
    [SerializeField] private MainGameEventDirector eventDirector;
    [Tooltip("이불 바스락 한 번 재생용 2D 소스입니다.")]
    [SerializeField] private AudioSource rustleSource;
    [Tooltip("숨소리 루프용 2D 소스입니다. Volume이 최대 크기입니다.")]
    [SerializeField] private AudioSource breathingSource;
    [Tooltip("숨긴 뒤 숨소리가 커지는 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float breathingFadeInSeconds = 0.8f;
    [Tooltip("발각 구간이 시작될 때 숨을 참으며 소리가 사라지는 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float breathHoldSeconds = 0.25f;
    [Tooltip("게임기를 다시 들거나 게임이 끝날 때 숨소리가 사라지는 시간(초)입니다. 실제 시간 기준입니다.")]
    [SerializeField, Min(0f)] private float breathingFadeOutSeconds = 0.3f;

    private AudioClip lowerClip, raiseClip;
    private float breathingBaseVolume, breathingLevel;
    private bool wasHidden;

    // 검증용 조회: 현재 숨소리 배율(0~1)입니다.
    public float BreathingLevel => breathingLevel;

    private void Awake()
    {
        if (breathingSource != null)
        {
            breathingBaseVolume = breathingSource.volume;
            breathingSource.volume = 0f;
        }
    }

    private void Start()
    {
        // 음원 교체는 GameAudio.asset의 공용 목록을 따르고, AudioSource에 직접 지정한 클립이 있으면 그것을 우선합니다.
        lowerClip = SoundManager.ResolveClip(SoundId.PlayerBlanketLower);
        raiseClip = SoundManager.ResolveClip(SoundId.PlayerBlanketRaise);
        if (breathingSource != null)
        {
            breathingSource.clip = SoundManager.ResolveClip(SoundId.PlayerBreathing, breathingSource.clip);
            breathingSource.loop = true;
        }
    }

    private void LateUpdate()
    {
        bool active = miniGameManager != null && !miniGameManager.IsGameOver && !miniGameManager.IsGameFinished;
        bool hidden = active && miniGameManager.IsMiniGameHidden;
        // 숨김 상태가 실제로 바뀐 프레임에만 바스락을 냅니다. 게임오버·완료로 바뀐 경우에는 내지 않습니다.
        if (hidden != wasHidden)
        {
            if (active) PlayRustle(hidden ? lowerClip : raiseClip);
            wasHidden = hidden;
        }
        UpdateBreathing(hidden);
    }

    private void PlayRustle(AudioClip clip)
    {
        if (rustleSource == null || clip == null) return;
        // 빠르게 Shift를 반복해도 소리가 겹쳐 쌓이지 않도록 이전 바스락을 끊고 새로 재생합니다.
        rustleSource.Stop();
        rustleSource.clip = clip;
        rustleSource.Play();
    }

    private void UpdateBreathing(bool hidden)
    {
        if (breathingSource == null || breathingSource.clip == null) return;
        bool holding = eventDirector != null && eventDirector.IsDetectionActive;
        float target = hidden && !holding ? 1f : 0f;
        float seconds = target > breathingLevel ? breathingFadeInSeconds : (hidden && holding ? breathHoldSeconds : breathingFadeOutSeconds);
        // 게임오버는 timeScale 0이므로 실제 시간으로 페이드합니다.
        breathingLevel = Mathf.MoveTowards(breathingLevel, target, seconds > 0f ? Time.unscaledDeltaTime / seconds : 1f);
        breathingSource.volume = breathingBaseVolume * breathingLevel;
        if (breathingLevel > 0f && !breathingSource.isPlaying) breathingSource.Play();
        else if (breathingLevel <= 0f && breathingSource.isPlaying) breathingSource.Stop();
    }

    private void OnDisable()
    {
        if (rustleSource != null) rustleSource.Stop();
        if (breathingSource != null) breathingSource.Stop();
        breathingLevel = 0f;
    }
}
