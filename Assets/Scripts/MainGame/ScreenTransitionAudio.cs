using UnityEngine;

// 화면 전환 소리: 일차 전환 화면의 시계 소리와, 게임오버 연출이 끝나 Retry 화면이 드러날 때의 스팅어를 재생합니다.
// 세 게임오버 연출(발각·목숨 소진·잠듦)이 끝나 원인 화면(GameOverCauseScreen)이 드러날 때 한 번 냅니다. 연출 중 R·Retry?로 넘어가면(재시작 중) 내지 않습니다.
// 매니저·일차 전환·두 게임오버 연출의 상태를 조회만 하며 전환 시간·게임오버 판정·오버레이 표시는 바꾸지 않습니다.
// 두 AudioSource는 자식 오브젝트의 SoundSource(시계 UI, 스팅어 GameOver)이며 크기는 각 AudioSource Volume에서 조절합니다.
// 배치는 Tools > Art > Place Screen Transition Audio가 만듭니다(저장 안 함).
[DisallowMultipleComponent]
public sealed class ScreenTransitionAudio : MonoBehaviour
{
    [Tooltip("조회 전용입니다. 비어 있으면 스팅어를 내지 않습니다(싱글턴을 만들지 않음).")]
    [SerializeField] private MiniGameManager miniGameManager;
    [SerializeField] private MainGameDayTransition dayTransition;
    [Tooltip("이 연출들이 재생 중이면 스팅어를 끝날 때까지 미룹니다.")]
    [SerializeField] private MotherJumpscare jumpscare;
    [SerializeField] private MotherLivesDepletedScene livesDepletedScene;
    [SerializeField] private FallAsleepScene fallAsleepScene;
    [SerializeField] private AudioSource dayClockSource;
    [SerializeField] private AudioSource stingerSource;
    [Tooltip("일차 문구가 사라지는 페이드 동안 시계 소리가 줄어드는 시간(초)입니다. 일차 전환의 Fade Seconds와 맞춥니다.")]
    [SerializeField, Min(0.01f)] private float dayClockFadeSeconds = 1.5f;

    private MainGameDayTransition.TransitionPhase lastPhase = MainGameDayTransition.TransitionPhase.Completed;
    private float dayClockBaseVolume, fadeElapsed;
    private bool stingerPending, stingerPlayed;

    // 검증용 조회입니다.
    public bool StingerPlayed => stingerPlayed;

    private void Awake()
    {
        if (dayClockSource != null) dayClockBaseVolume = dayClockSource.volume;
    }

    private void Start()
    {
        // 음원 교체는 GameAudio.asset의 공용 목록을 따르고, AudioSource에 직접 지정한 클립이 있으면 그것을 우선합니다.
        if (dayClockSource != null) dayClockSource.clip = SoundManager.ResolveClip(SoundId.TransitionDayClock, dayClockSource.clip);
        if (stingerSource != null) stingerSource.clip = SoundManager.ResolveClip(SoundId.GameOverStinger, stingerSource.clip);
    }

    private void OnEnable()
    {
        if (miniGameManager != null) miniGameManager.GameOverTriggered += HandleGameOver;
    }

    private void OnDisable()
    {
        if (miniGameManager != null) miniGameManager.GameOverTriggered -= HandleGameOver;
        if (dayClockSource != null) dayClockSource.Stop();
        if (stingerSource != null) stingerSource.Stop();
    }

    private void HandleGameOver(EGameOverReason reason)
    {
        // 연출은 같은 이벤트에서 시작되므로 여기서 바로 재생하지 않고, 연출이 끝나는 프레임까지 미룹니다.
        if (!stingerPlayed) stingerPending = true;
    }

    // 일차 전환·게임오버 모두 timeScale과 무관하게 실제 시간으로 진행합니다.
    private void Update()
    {
        UpdateDayClock();
        // 연출 중 R·Retry?나 즉시 진행 설정으로 바로 다음 일차로 넘어가면(재시작 중) 스팅어를 내지 않습니다.
        if (stingerPending && miniGameManager != null && miniGameManager.IsTransitioning) stingerPending = false;
        if (stingerPending && !CutscenePlaying())
        {
            stingerPending = false;
            stingerPlayed = true;
            if (dayClockSource != null) dayClockSource.Stop();
            if (stingerSource != null && stingerSource.clip != null) stingerSource.Play();
        }
    }

    private bool CutscenePlaying() =>
        (jumpscare != null && jumpscare.IsPlaying) || (livesDepletedScene != null && livesDepletedScene.IsPlaying) ||
        (fallAsleepScene != null && fallAsleepScene.IsPlaying);

    private void UpdateDayClock()
    {
        if (dayTransition == null || dayClockSource == null || dayClockSource.clip == null) return;
        var phase = dayTransition.Phase;
        if (phase != lastPhase)
        {
            // 문구가 보이기 시작할 때 처음부터 재생하고, 게임오버 등으로 바로 끝나면 즉시 멈춥니다.
            if (phase == MainGameDayTransition.TransitionPhase.Holding)
            {
                dayClockSource.volume = dayClockBaseVolume;
                dayClockSource.Play();
            }
            else if (phase == MainGameDayTransition.TransitionPhase.Fading) fadeElapsed = 0f;
            else if (phase == MainGameDayTransition.TransitionPhase.Completed) dayClockSource.Stop();
            lastPhase = phase;
        }
        if (phase == MainGameDayTransition.TransitionPhase.Fading)
        {
            fadeElapsed += Time.unscaledDeltaTime;
            dayClockSource.volume = dayClockBaseVolume * (1f - Mathf.Clamp01(fadeElapsed / dayClockFadeSeconds));
        }
    }
}
