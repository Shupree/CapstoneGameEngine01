using System.Collections.Generic;
using UnityEngine;

// 실행 전체의 음량·공용 음원·그룹 라우팅을 소유합니다. MainGame 직접 실행과 Additive 교체·Retry에도 같은 설정을 유지합니다.
[DefaultExecutionOrder(-1000), DisallowMultipleComponent]
public sealed class SoundManager : MonoBehaviour
{
    public const string MasterVolumeKey = "Settings.MasterVolume";
    private static SoundManager instance;
    private static bool isQuitting;
    [SerializeField] private SoundLibrary library;
    [Header("현재 실행 음량 (0~1)")]
    [SerializeField, Range(0f, 1f)] private float masterVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float mainEventVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float heartbeatVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float miniGameVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float uiVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float gameOverVolume = 1f;
    private readonly HashSet<SoundSource> sources = new HashSet<SoundSource>();
    private readonly HashSet<AudioSource> pausedMiniGameSources = new HashSet<AudioSource>();
    private bool mixerReady, volumeDirty;
    public float MasterVolume => masterVolume;
    public int RegisteredSourceCount => sources.Count;
    public bool IsMiniGamePaused { get; private set; }
    public SoundLibrary Library => library;

    public static SoundManager Singleton
    {
        get
        {
            if (instance == null && Application.isPlaying && !isQuitting)
                new GameObject(nameof(SoundManager)).AddComponent<SoundManager>();
            return instance;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntime() { instance = null; isQuitting = false; }

    // 로비를 거치지 않는 직접 실행에서도 씬의 AudioSource가 재생되기 전에 저장된 전체 음량을 복원합니다.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap() { _ = Singleton; }

    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        DontDestroyOnLoad(gameObject);
        if (library == null) library = Resources.Load<SoundLibrary>(SoundLibrary.ResourcePath);
        masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MasterVolumeKey, 1f));
        foreach (SoundBus bus in System.Enum.GetValues(typeof(SoundBus)))
        {
            // 새 게임의 기본 밸런스는 공용 에셋에서 조정하고, 사용자가 저장한 그룹 설정은 우선합니다.
            var binding = library != null ? library.FindGroup(bus) : null;
            AssignVolume(bus, Mathf.Clamp01(PlayerPrefs.GetFloat(CategoryVolumeKey(bus), binding != null ? binding.defaultVolume : 1f)));
        }
        // 기존 선형 음량과 완전한 0을 유지합니다. 믹서 Master는 0dB로 두어 전체 음량을 중복 적용하지 않습니다.
        AudioListener.volume = masterVolume;
        if (library == null) Debug.LogError("[SoundManager] Resources/Audio/GameAudio 설정이 필요합니다.", this);
    }

    private void Start()
    {
        // AudioMixer.SetFloat는 Awake에서 호출하지 않고 오디오 초기화 뒤 Start에서 적용합니다.
        mixerReady = true;
        ApplyVolumes();
    }

    private void OnValidate() => volumeDirty = true;
    private void Update() { if (volumeDirty && mixerReady) ApplyVolumes(); }

    public static string CategoryVolumeKey(SoundBus bus) => "Settings.Audio." + bus;

    // 타이틀의 기존 슬라이더도 이 메서드에 위임합니다. 기존 저장 키와 선형 0~1 범위를 유지합니다.
    public void SetMasterVolume(float value, bool save = true)
    {
        masterVolume = Mathf.Clamp01(value);
        AudioListener.volume = masterVolume;
        if (save) { PlayerPrefs.SetFloat(MasterVolumeKey, masterVolume); PlayerPrefs.Save(); }
    }

    public float GetCategoryVolume(SoundBus bus)
    {
        switch (bus)
        {
            case SoundBus.Heartbeat: return heartbeatVolume;
            case SoundBus.MiniGame: return miniGameVolume;
            case SoundBus.UI: return uiVolume;
            case SoundBus.GameOver: return gameOverVolume;
            default: return mainEventVolume;
        }
    }

    // 그룹별 선형 배율을 dB로 바꿔 적용합니다. 이벤트 소스의 Volume·페이드와 전체 음량에는 손대지 않습니다.
    public void SetCategoryVolume(SoundBus bus, float value, bool save = true)
    {
        AssignVolume(bus, Mathf.Clamp01(value));
        if (mixerReady) ApplyCategoryVolume(bus);
        else volumeDirty = true;
        if (save) { PlayerPrefs.SetFloat(CategoryVolumeKey(bus), GetCategoryVolume(bus)); PlayerPrefs.Save(); }
    }

    private void AssignVolume(SoundBus bus, float value)
    {
        switch (bus)
        {
            case SoundBus.Heartbeat: heartbeatVolume = value; break;
            case SoundBus.MiniGame: miniGameVolume = value; break;
            case SoundBus.UI: uiVolume = value; break;
            case SoundBus.GameOver: gameOverVolume = value; break;
            default: mainEventVolume = value; break;
        }
    }

    private void ApplyVolumes()
    {
        masterVolume = Mathf.Clamp01(masterVolume);
        AudioListener.volume = masterVolume;
        foreach (SoundBus bus in System.Enum.GetValues(typeof(SoundBus)))
        {
            AssignVolume(bus, Mathf.Clamp01(GetCategoryVolume(bus)));
            ApplyCategoryVolume(bus);
        }
        volumeDirty = false;
    }

    private void ApplyCategoryVolume(SoundBus bus)
    {
        if (library == null || library.mixer == null) return;
        var binding = library.FindGroup(bus);
        float gain = GetCategoryVolume(bus);
        float decibels = gain > 0.0001f ? 20f * Mathf.Log10(gain) : -80f;
        if (binding == null || !library.mixer.SetFloat(binding.volumeParameter, decibels))
            Debug.LogError($"[SoundManager] {bus} 믹서 그룹의 노출 Volume 파라미터를 확인해 주세요.", this);
    }

    // 기본 음원은 공용 목록에서 찾고 개별 이벤트의 별도 지정은 보존합니다. 실제 Play/Stop은 호출자 책임입니다.
    public static AudioClip ResolveClip(SoundId id, AudioClip localOverride = null)
    {
        var manager = Singleton;
        var settings = manager != null ? manager.library : Resources.Load<SoundLibrary>(SoundLibrary.ResourcePath);
        return settings != null ? settings.ResolveClip(id, localOverride) : localOverride;
    }

    // SoundSource의 활성화 콜백이 등록합니다. 기존 AudioSource를 그대로 연결해 위치와 재생 시계를 유지합니다.
    public void Register(SoundSource owner)
    {
        if (owner == null) return;
        sources.Add(owner);
        var binding = library != null ? library.FindGroup(owner.Category) : null;
        if (binding == null || binding.group == null)
        {
            Debug.LogError($"[SoundManager] {owner.name}: {owner.Category} 출력 그룹이 없습니다.", owner);
            return;
        }
        owner.Source.outputAudioMixerGroup = binding.group;
        if (IsMiniGamePaused && owner.Category == SoundBus.MiniGame) PauseMiniGameSource(owner.Source);
    }

    public void Unregister(SoundSource owner)
    {
        if (owner == null) return;
        sources.Remove(owner);
        if (pausedMiniGameSources.Remove(owner.Source) && owner.Source != null) owner.Source.UnPause();
    }

    // Tab은 미니게임 소리만 정지합니다. 메인 이벤트의 isPlaying 대기와 게임오버 음향에는 손대지 않습니다.
    public void SetMiniGamePaused(bool paused)
    {
        IsMiniGamePaused = paused;
        if (paused)
        {
            foreach (var owner in sources)
                if (owner != null && owner.Category == SoundBus.MiniGame) PauseMiniGameSource(owner.Source);
        }
        else
        {
            foreach (var source in pausedMiniGameSources) if (source != null) source.UnPause();
            pausedMiniGameSources.Clear();
        }
    }

    private void LateUpdate()
    {
        // 정지 중 새로 재생된 미니게임 소리도 같은 범위에서 멈춥니다. 다른 그룹은 계속 진행합니다.
        if (!IsMiniGamePaused) return;
        foreach (var owner in sources)
            if (owner != null && owner.Category == SoundBus.MiniGame) PauseMiniGameSource(owner.Source);
    }

    private void PauseMiniGameSource(AudioSource source)
    {
        if (source == null || !source.isPlaying) return;
        pausedMiniGameSources.Add(source);
        source.Pause();
    }

    // 종료 중 MiniGameManager의 구독 해제가 호출되어도 새 전역 오브젝트를 만들지 않습니다.
    private void OnApplicationQuit() => isQuitting = true;
    private void OnDestroy() { if (instance == this) instance = null; }
}
