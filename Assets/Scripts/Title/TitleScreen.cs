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
    // 설정 화면의 전체 음량 저장 키입니다. 타이틀이 첫 씬이므로 실행할 때마다 여기서 AudioListener.volume에 적용합니다.
    public const string MasterVolumeKey = "Settings.MasterVolume";

    [Header("메뉴")]
    [SerializeField] private CanvasGroup mainMenu;
    [SerializeField] private GameObject difficultySelector;
    [SerializeField] private TMP_Text difficultyLabel;
    private MainGameDifficulty selectedDifficulty;
    public MainGameDifficulty SelectedDifficulty => selectedDifficulty;

    [Header("패널")]
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private GameObject creditsPanel;
    [SerializeField] private Slider masterVolumeSlider;
    [SerializeField] private TMP_Text masterVolumeValue;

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
        // 저장된 음량을 먼저 적용합니다. AudioListener.volume은 씬이 바뀌어도 유지되어 MainGame·미니게임에도 그대로 쓰입니다.
        float volume = Mathf.Clamp01(PlayerPrefs.GetFloat(MasterVolumeKey, 1f));
        AudioListener.volume = volume;
        if (masterVolumeSlider != null) masterVolumeSlider.SetValueWithoutNotify(volume);
        UpdateVolumeLabel(volume);
        if (consoleGlow != null) glowBaseIntensity = consoleGlow.intensity;
        if (fadeOverlay != null)
        {
            fadeOverlay.alpha = 0f;
            fadeOverlay.blocksRaycasts = false;
        }
        CloseAllPanels();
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
        if (consoleGlow != null && glowFlicker > 0f)
        {
            float noise = Mathf.PerlinNoise(Time.unscaledTime * glowFlickerSpeed, 0.37f);
            consoleGlow.intensity = glowBaseIntensity * (1f - glowFlicker + glowFlicker * 2f * noise);
        }

        // 난이도 선택도 Esc로 접습니다. 게임을 끄는 동작은 '게임 종료' 버튼으로만 합니다.
        if (!starting && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            CloseAllPanels();
    }

    // 첫 버튼은 선택 UI만 펼칩니다. 기존 페이드·씬 전환은 난이도 버튼을 눌러 확정한 뒤 실행합니다.
    public void StartGame()
    {
        if (starting) return;
        if (difficultySelector != null) difficultySelector.SetActive(true);
    }

    public void ToggleDifficulty()
    {
        if (starting) return;
        selectedDifficulty = selectedDifficulty == MainGameDifficulty.Normal ? MainGameDifficulty.Hard : MainGameDifficulty.Normal;
        UpdateDifficultyLabel();
    }

    // 이 시점에만 세션 난이도를 확정합니다. Retry는 이 경로를 거치지 않아 선택값을 그대로 유지합니다.
    public void StartSelectedDifficulty()
    {
        if (starting || difficultySelector == null || !difficultySelector.activeSelf) return;
        starting = true;
        MainGameDifficultySession.Select(selectedDifficulty);
        SetMenuInteractable(false);
        StartCoroutine(StartRoutine());
    }

    private void UpdateDifficultyLabel()
    {
        if (difficultyLabel != null) difficultyLabel.text = selectedDifficulty == MainGameDifficulty.Normal ? "보통" : "어려움";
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
        MenuManager.Singleton.currentScene = ESceneType.Lobby;
        MenuManager.Singleton.NextScene();
    }

    public void OpenSettings() => ShowPanel(settingsPanel);

    public void OpenCredits() => ShowPanel(creditsPanel);

    // 패널의 '닫기' 버튼과 Esc가 함께 사용합니다.
    public void CloseAllPanels()
    {
        if (difficultySelector != null) difficultySelector.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (creditsPanel != null) creditsPanel.SetActive(false);
        if (!starting) SetMenuInteractable(true);
    }

    // 설정 패널의 전체 음량 슬라이더(0~1).
    public void SetMasterVolume(float value)
    {
        value = Mathf.Clamp01(value);
        AudioListener.volume = value;
        PlayerPrefs.SetFloat(MasterVolumeKey, value);
        PlayerPrefs.Save();
        UpdateVolumeLabel(value);
    }

    // '게임 종료' 버튼. Editor에서는 Play 모드를 끝냅니다.
    public void QuitGame()
    {
        if (starting) return;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void ShowPanel(GameObject panel)
    {
        if (starting || panel == null) return;
        CloseAllPanels();
        panel.SetActive(true);
        // 패널이 열려 있는 동안 뒤의 메뉴가 클릭되지 않게 합니다.
        SetMenuInteractable(false);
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
