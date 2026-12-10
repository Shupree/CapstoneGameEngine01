using UnityEngine;

// 로비(타이틀 화면) 배경음: 어두운 드론을 계속 반복하고, 오르골은 한 곡이 끝나면 간격을 두고 다시 재생합니다.
// TitleScreen의 시작 페이드(fadeOverlay)의 불투명도를 조회만 해서 화면이 검게 덮이는 만큼 소리를 줄입니다.
// TitleScreen의 입력·클릭음·씬 전환은 바꾸지 않으며, MainGame으로 넘어가면 Lobby 씬과 함께 사라집니다.
// 두 AudioSource는 자식 오브젝트의 SoundSource(MainEvent)이며 크기는 각 AudioSource Volume에서 조절합니다.
// 배치는 Tools > Art > Place Lobby Music이고, Build Title Screen으로 타이틀을 다시 만들 때도 함께 배치됩니다.
[DisallowMultipleComponent]
public sealed class LobbyMusic : MonoBehaviour
{
    [Tooltip("TitleScreen의 시작 페이드입니다. 비어 있으면 페이드에 따라 줄이지 않습니다.")]
    [SerializeField] private CanvasGroup fadeOverlay;
    [SerializeField] private AudioSource droneSource;
    [SerializeField] private AudioSource musicBoxSource;
    [Tooltip("로비가 열린 뒤 두 소리가 커지는 시간(초)입니다.")]
    [SerializeField, Min(0.01f)] private float fadeInSeconds = 3f;
    [Tooltip("로비가 열린 뒤 오르골이 처음 시작하기까지의 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float musicBoxFirstDelaySeconds = 2f;
    [Tooltip("오르골 한 곡이 끝난 뒤 다시 시작하기까지의 무음 간격(초)입니다.")]
    [SerializeField, Min(0f)] private float musicBoxGapSeconds = 8f;

    private float droneBaseVolume, musicBoxBaseVolume, level, nextMusicBoxAt;

    // 검증용 조회입니다. 페이드 인과 시작 페이드를 합친 현재 배율(0~1)입니다.
    public float Level => level * (1f - FadeAlpha);
    private float FadeAlpha => fadeOverlay != null ? fadeOverlay.alpha : 0f;

    private void Awake()
    {
        if (droneSource != null) { droneBaseVolume = droneSource.volume; droneSource.volume = 0f; }
        if (musicBoxSource != null) { musicBoxBaseVolume = musicBoxSource.volume; musicBoxSource.volume = 0f; }
    }

    private void Start()
    {
        // 음원 교체는 GameAudio.asset의 공용 목록을 따르고, AudioSource에 직접 지정한 클립이 있으면 그것을 우선합니다.
        if (droneSource != null)
        {
            droneSource.clip = SoundManager.ResolveClip(SoundId.LobbyDrone, droneSource.clip);
            droneSource.loop = true;
            if (droneSource.clip != null) droneSource.Play();
        }
        if (musicBoxSource != null)
        {
            musicBoxSource.clip = SoundManager.ResolveClip(SoundId.LobbyMusicBox, musicBoxSource.clip);
            musicBoxSource.loop = false;
        }
        nextMusicBoxAt = Time.unscaledTime + musicBoxFirstDelaySeconds;
    }

    // 로비는 timeScale을 바꾸지 않지만, 시작 페이드와 같게 실제 시간 기준으로 진행합니다.
    private void Update()
    {
        level = Mathf.MoveTowards(level, 1f, Time.unscaledDeltaTime / fadeInSeconds);
        float volume = Level;
        if (droneSource != null) droneSource.volume = droneBaseVolume * volume;
        if (musicBoxSource == null || musicBoxSource.clip == null) return;
        musicBoxSource.volume = musicBoxBaseVolume * volume;
        // 시작 페이드가 진행되는 동안에는 새로 재생하지 않습니다.
        if (musicBoxSource.isPlaying) nextMusicBoxAt = Time.unscaledTime + musicBoxGapSeconds;
        else if (FadeAlpha <= 0f && Time.unscaledTime >= nextMusicBoxAt) musicBoxSource.Play();
    }

    private void OnDisable()
    {
        if (droneSource != null) droneSource.Stop();
        if (musicBoxSource != null) musicBoxSource.Stop();
    }
}
