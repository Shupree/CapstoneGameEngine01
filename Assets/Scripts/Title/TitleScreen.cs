using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Lobby 씬의 타이틀 화면입니다. 화면 구성은 Tools > Art > Build Title Screen (Lobby)가 만들고,
// 버튼의 OnClick은 그 도구가 아래 공개 메서드에 저장해 둡니다.
// 게임 시작은 기존 경로(MenuManager.NextScene → MainGameDayTransition.BeginNewSession → MainGame 로드)를 그대로 씁니다.
public sealed class TitleScreen : MonoBehaviour
{
    // 기존 설정 키는 유지합니다. 저장값 복원은 SoundManager가 로비·직접 실행에서 공통으로 처리합니다.
    public const string MasterVolumeKey = SoundManager.MasterVolumeKey;

    [Header("메뉴")]
    [SerializeField] private CanvasGroup mainMenu;
    [SerializeField] private GameObject difficultySelector;
    [SerializeField] private TMP_Text difficultyLabel;
    [Tooltip("난이도를 낮추는 왼쪽 화살표(<). 더 낮출 수 없으면 숨깁니다.")]
    [SerializeField] private Button previousDifficultyButton;
    [Tooltip("난이도를 높이는 오른쪽 화살표(>). 더 높일 수 없으면 숨깁니다.")]
    [SerializeField] private Button nextDifficultyButton;
    [Tooltip("보통 이름 글자색입니다. 쉬움은 씬에 저장된 원래 글자색을 씁니다.")]
    [SerializeField] private Color hardLabelColor = new Color(1f, 0.55f, 0.78f);
    [Tooltip("어려움 이름 글자색입니다.")]
    [SerializeField] private Color hardcoreLabelColor = new Color(1f, 0.22f, 0.22f);
    private Color normalLabelColor = Color.white;
    private MainGameDifficulty selectedDifficulty;
    public MainGameDifficulty SelectedDifficulty => selectedDifficulty;

    [Header("패널")]
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private GameObject creditsPanel;
    [SerializeField] private Slider masterVolumeSlider;
    [SerializeField] private TMP_Text masterVolumeValue;
    [SerializeField] private Slider brightnessSlider;
    [SerializeField] private TMP_Text brightnessValue;
    [SerializeField] private RoomBrightness roomBrightness;
    private bool brightnessChanged;

    [Header("버튼 클릭음")]
    [SerializeField, InspectorName("클릭음 전용 소스")] private AudioSource buttonClickSource;
    [Tooltip("Click_8bit의 실제 클릭 구간은 약 0.2초입니다. 뒤쪽 무음 때문에 종료가 지연되지 않도록 이 구간까지만 재생합니다.")]
    [SerializeField, Min(0.01f), InspectorName("클릭음 재생 시간 (초)")] private float clickPlaybackSeconds = 0.25f;
    private float clickSoundEndsAt;
    private bool quitting;
    private bool InputLocked => starting || quitting;

    [Header("시작 전환")]
    [Tooltip("게임 시작을 누른 뒤 검은 화면으로 덮는 시간입니다. MainGame은 검은 일차 화면으로 시작하므로 끊기지 않게 이어집니다.")]
    [SerializeField, Min(0f)] private float startFadeSeconds = 0.8f;
    [SerializeField] private CanvasGroup fadeOverlay;

    [Header("연출")]
    [Tooltip("이불 속 게임기 불빛입니다. 화면 깜박임처럼 세기를 조금씩 흔듭니다.")]
    [SerializeField] private Light consoleGlow;
    [SerializeField, Range(0f, 1f)] private float glowFlicker = 0.25f;
    [SerializeField, Min(0f)] private float glowFlickerSpeed = 3f;

    private float glowBaseIntensity;
    private bool starting;

    public bool IsStarting => starting;
    public bool IsPanelOpen => (settingsPanel != null && settingsPanel.activeSelf) || (creditsPanel != null && creditsPanel.activeSelf);

    private void Awake()
    {
        // 로비는 공통 매니저의 현재 음량을 표시합니다. 별도로 다시 곱하지 않아 기존 소리 크기를 보존합니다.
        float volume = SoundManager.Singleton.MasterVolume;
        if (masterVolumeSlider != null) masterVolumeSlider.SetValueWithoutNotify(volume);
        UpdateVolumeLabel(volume);
        // 조명은 각 씬에서 저장값을 복원하므로 여기서는 변경 이벤트 없이 표시만 맞춥니다.
        UpdateBrightnessUI(RoomBrightness.SavedValue);
        if (consoleGlow != null) glowBaseIntensity = consoleGlow.intensity;
        if (fadeOverlay != null)
        {
            fadeOverlay.alpha = 0f;
            fadeOverlay.blocksRaycasts = false;
        }
        CloseAllPanels();
        if (difficultyLabel != null) normalLabelColor = difficultyLabel.color;
        selectedDifficulty = MainGameDifficulty.Normal;
        UpdateDifficultyLabel();
    }

    private void Start()
    {
        // 기존 PageBase가 하던 현재 씬 지정을 이어받습니다. MenuManager.NextScene()은 이 값으로 다음 씬(MainGame)을 고릅니다.
        MenuManager.Singleton.currentScene = ESceneType.Lobby;
    }

    private void Update()
    {
        // 클릭을 연속해서 해도 전용 소스 하나를 다시 재생하며 파일 뒤쪽의 긴 무음은 남기지 않습니다.
        if (buttonClickSource != null && buttonClickSource.isPlaying && Time.realtimeSinceStartup >= clickSoundEndsAt)
            buttonClickSource.Stop();
        if (consoleGlow != null && glowFlicker > 0f)
        {
            float noise = Mathf.PerlinNoise(Time.unscaledTime * glowFlickerSpeed, 0.37f);
            consoleGlow.intensity = glowBaseIntensity * (1f - glowFlicker + glowFlicker * 2f * noise);
        }

        // 난이도 선택도 Esc로 접습니다. 게임을 끄는 동작은 '게임 종료' 버튼으로만 합니다.
        if (!InputLocked && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            CloseAllPanels();
    }

    // 첫 버튼은 선택 UI만 펼칩니다. 기존 페이드·씬 전환은 난이도 버튼을 눌러 확정한 뒤 실행합니다.
    public void StartGame()
    {
        if (InputLocked) return;
        PlayClickSound();
        if (difficultySelector != null) difficultySelector.SetActive(true);
    }

    // 왼쪽(<)은 한 단계 낮추고 오른쪽(>)은 한 단계 높입니다. 끝 단계에서는 해당 화살표가 숨겨져 눌리지 않습니다.
    public void PreviousDifficulty() => StepDifficulty(-1);
    public void NextDifficulty() => StepDifficulty(1);

    private void StepDifficulty(int direction)
    {
        if (InputLocked) return;
        int next = (int)selectedDifficulty + direction;
        if (next < (int)MainGameDifficulty.Normal || next > (int)MainGameDifficulty.Hardcore) return;
        PlayClickSound();
        selectedDifficulty = (MainGameDifficulty)next;
        UpdateDifficultyLabel();
    }

    // 이 시점에만 세션 난이도를 확정합니다. Retry는 이 경로를 거치지 않아 선택값을 그대로 유지합니다.
    public void StartSelectedDifficulty()
    {
        if (InputLocked || difficultySelector == null || !difficultySelector.activeSelf) return;
        PlayClickSound();
        starting = true;
        MainGameDifficultySession.Select(selectedDifficulty);
        SetMenuInteractable(false);
        StartCoroutine(StartRoutine());
    }

    private void UpdateDifficultyLabel()
    {
        if (difficultyLabel != null)
        {
            difficultyLabel.text = MainGameDifficultySession.DisplayName(selectedDifficulty);
            // 보통은 분홍, 어려움은 빨강으로 표시합니다. Button의 색 변화(마우스 올림 등)는 이 색에 곱해집니다.
            difficultyLabel.color = selectedDifficulty switch
            {
                MainGameDifficulty.Hard => hardLabelColor,
                MainGameDifficulty.Hardcore => hardcoreLabelColor,
                _ => normalLabelColor,
            };
        }
        // 그 방향으로 더 바꿀 수 있을 때만 화살표를 보입니다. 오브젝트는 켠 채 글자·클릭만 꺼서 가운데 이름이 옆으로 밀리지 않게 합니다.
        SetArrowVisible(previousDifficultyButton, selectedDifficulty > MainGameDifficulty.Normal);
        SetArrowVisible(nextDifficultyButton, selectedDifficulty < MainGameDifficulty.Hardcore);
    }

    private static void SetArrowVisible(Button arrow, bool visible)
    {
        if (arrow == null) return;
        arrow.interactable = visible;
        if (arrow.targetGraphic != null) arrow.targetGraphic.enabled = visible;
    }

    private IEnumerator StartRoutine()
    {
        if (fadeOverlay != null)
        {
            fadeOverlay.blocksRaycasts = true;
            float elapsed = 0f;
            while (elapsed < startFadeSeconds)
            {
                // 전역 시간 배율과 무관하게 페이드합니다.
                elapsed += Time.unscaledDeltaTime;
                fadeOverlay.alpha = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, startFadeSeconds));
                yield return null;
            }
            fadeOverlay.alpha = 1f;
        }
        // 페이드를 0초로 조정해도 클릭 구간은 재생한 뒤 씬을 넘깁니다. 기본 0.8초 페이드에는 추가 지연이 없습니다.
        while (Time.realtimeSinceStartup < clickSoundEndsAt) yield return null;
        MenuManager.Singleton.currentScene = ESceneType.Lobby;
        MenuManager.Singleton.NextScene();
    }

    public void OpenSettings()
    {
        if (InputLocked || settingsPanel == null) return;
        PlayClickSound();
        ShowPanel(settingsPanel);
    }

    public void OpenCredits()
    {
        if (InputLocked || creditsPanel == null) return;
        PlayClickSound();
        ShowPanel(creditsPanel);
    }

    // 닫기 버튼만 소리를 냅니다. Awake·Esc·패널 전환의 내부 정리는 기존 무음 메서드를 계속 사용합니다.
    public void ClosePanelsFromButton()
    {
        if (InputLocked) return;
        PlayClickSound();
        CloseAllPanels();
    }

    // 초기화·Esc·패널 전환의 공통 무음 정리입니다. 닫기 버튼은 ClosePanelsFromButton을 통해 호출합니다.
    public void CloseAllPanels()
    {
        if (difficultySelector != null) difficultySelector.SetActive(false);
        // 드래그 중 디스크 쓰기를 반복하지 않고 닫기 버튼과 Esc에서 한 번만 저장합니다.
        if (brightnessChanged)
        {
            PlayerPrefs.Save();
            brightnessChanged = false;
        }
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (creditsPanel != null) creditsPanel.SetActive(false);
        if (!InputLocked) SetMenuInteractable(true);
    }

    // 설정 패널의 전체 음량 슬라이더(0~1).
    public void SetMasterVolume(float value)
    {
        value = Mathf.Clamp01(value);
        SoundManager.Singleton.SetMasterVolume(value);
        UpdateVolumeLabel(value);
    }

    // 백분율 표시와 실제 배율을 일치시켜 40%를 다시 선택하면 씬 원본과 정확히 같아집니다.
    public void SetBrightness(float value)
    {
        float brightness = Mathf.RoundToInt(Mathf.Clamp01(value) * 100f) / 100f;
        UpdateBrightnessUI(brightness);
        if (roomBrightness != null) roomBrightness.Apply(brightness);
        PlayerPrefs.SetFloat(RoomBrightness.PreferenceKey, brightness);
        brightnessChanged = true;
    }

    private void UpdateBrightnessUI(float value)
    {
        if (brightnessSlider != null) brightnessSlider.SetValueWithoutNotify(value);
        if (brightnessValue != null) brightnessValue.text = $"{Mathf.RoundToInt(value * 100f)}%";
    }

    // 종료 클릭도 같은 UI 그룹을 사용합니다. 재생 중 중복 클릭은 막고 실제 클릭 구간 뒤에 종료합니다.
    public void QuitGame()
    {
        if (InputLocked) return;
        PlayClickSound();
        quitting = true;
        SetMenuInteractable(false);
        StartCoroutine(QuitRoutine());
    }

    private IEnumerator QuitRoutine()
    {
        while (Time.realtimeSinceStartup < clickSoundEndsAt) yield return null;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void ShowPanel(GameObject panel)
    {
        if (InputLocked || panel == null) return;
        CloseAllPanels();
        panel.SetActive(true);
        // 패널이 열려 있는 동안 뒤의 메뉴가 클릭되지 않게 합니다.
        SetMenuInteractable(false);
    }

    // 재생 위치와 음량은 로비의 전용 2D AudioSource, 음원 교체·UI 그룹 음량은 기존 SoundManager가 담당합니다.
    private void PlayClickSound()
    {
        if (buttonClickSource == null || !buttonClickSource.isActiveAndEnabled) return;
        var clip = SoundManager.ResolveClip(SoundId.UIClick);
        if (clip == null) return;
        buttonClickSource.Stop();
        buttonClickSource.clip = clip;
        buttonClickSource.loop = false;
        float duration = clip.length / Mathf.Max(0.01f, Mathf.Abs(buttonClickSource.pitch));
        // 긴 프레임의 뒤쪽에서 클릭해도 재생 구간이 짧아지지 않도록 프레임 고정 시각 대신 실제 시각으로 셉니다.
        clickSoundEndsAt = Time.realtimeSinceStartup + Mathf.Min(Mathf.Max(0.01f, clickPlaybackSeconds), duration);
        buttonClickSource.Play();
    }

    private void SetMenuInteractable(bool interactable)
    {
        if (mainMenu == null) return;
        mainMenu.interactable = interactable;
        mainMenu.blocksRaycasts = interactable;
    }

    private void UpdateVolumeLabel(float value)
    {
        if (masterVolumeValue != null) masterVolumeValue.text = $"{Mathf.RoundToInt(value * 100f)}%";
    }
}
