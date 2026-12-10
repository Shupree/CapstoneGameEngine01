using UnityEngine;
using UnityEngine.InputSystem;

// 하이어라키에 미리 배치한 텍스트 버튼만 제어합니다. 씬·이벤트의 실제 진행은 각 매니저에 맡깁니다.
[DefaultExecutionOrder(-200)]
public sealed class MainGameDeveloperTools : MonoBehaviour
{
    // 미니게임 18종은 같은 지정 로드 API를 사용하며, 버튼과 씬 이름을 Inspector에서 함께 확인합니다.
    [System.Serializable]
    public sealed class MiniGameShortcut
    {
        [SerializeField] private UnityEngine.UI.Button button;
        [SerializeField] private string sceneName;
        public UnityEngine.UI.Button Button => button;
        public string SceneName => sceneName;
    }

    // 버튼과 이벤트를 Inspector 목록으로 연결합니다. 새 이벤트도 타입별 분기나 전용 메서드 없이 같은 지정 실행 경로를 사용합니다.
    [System.Serializable]
    public sealed class EventShortcut
    {
        [SerializeField] private UnityEngine.UI.Button button;
        [SerializeField] private MainGameEventBase eventBehaviour;
        public UnityEngine.UI.Button Button => button;
        public MainGameEventBase Event => eventBehaviour;
    }

    [SerializeField] private MiniGameManager miniGameManager;
    [SerializeField] private MainGameEventDirector eventDirector;
    [SerializeField] private GameObject toolsPanel;
    [SerializeField] private UnityEngine.UI.Button menuButton;
    [SerializeField] private UnityEngine.UI.Button nextEventButton;
    [SerializeField] private System.Collections.Generic.List<MiniGameShortcut> miniGameShortcuts = new System.Collections.Generic.List<MiniGameShortcut>();
    [SerializeField] private System.Collections.Generic.List<EventShortcut> eventShortcuts = new System.Collections.Generic.List<EventShortcut>();
    [SerializeField] private UnityEngine.UI.Button flappyButton;
    [SerializeField] private UnityEngine.UI.Button snakeButton;
    [SerializeField] private UnityEngine.UI.Button dinoButton;
    [SerializeField] private UnityEngine.UI.Button sortingButton;
    [SerializeField] private string flappySceneName = "MiniGame02";
    [SerializeField] private string snakeSceneName = "MiniGame01";
    [SerializeField] private string dinoSceneName = "MiniGame04";
    [SerializeField] private string sortingSceneName = "MiniGame03";

    // 빌드 플래그로 표시와 실행을 함께 제한합니다. 일반 배포 빌드에서는 루트 전체를 숨깁니다.
    public static bool IsAvailableInThisBuild
    {
        get
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            return true;
#else
            return false;
#endif
        }
    }

    private bool CanUse => IsAvailableInThisBuild && Application.isPlaying && miniGameManager != null &&
        miniGameManager.isActiveAndEnabled && !miniGameManager.IsGameOver && !miniGameManager.IsGameFinished && !miniGameManager.IsDayIntroActive;

    // 카메라가 개발자 패널을 펼친 동안 커서를 풀어 버튼을 조작할 수 있게 합니다.
    public bool IsPanelOpen => isActiveAndEnabled && toolsPanel != null && toolsPanel.activeInHierarchy;

    private void Awake()
    {
        // UI 표시와 클릭 수신만 끕니다. 루트는 활성 상태를 유지해야 P 입력을 계속 받을 수 있습니다.
        SetPanelVisible(false);
        if (!IsAvailableInThisBuild)
        {
            gameObject.SetActive(false);
            return;
        }
        RefreshButtons();
    }

    private void Update()
    {
        // MainGame에서 새로 누른 P만 처리합니다. 키를 누른 채 유지해도 반복해서 열리고 닫히지 않습니다.
        var keyboard = Keyboard.current;
        if (gameObject.scene.name == "MainGame" && keyboard != null && keyboard.pKey.wasPressedThisFrame)
            TogglePanel();
        RefreshButtons();
    }

    // 버튼 텍스트와 형제인 배경 Image도 포함하도록 전용 Canvas와 클릭 수신을 함께 전환합니다.
    // 루트 GameObject는 P 입력을 위해 계속 활성 상태로 두고, 카메라는 IsPanelOpen으로 커서를 해제합니다.
    private void SetPanelVisible(bool visible)
    {
        if (TryGetComponent<Canvas>(out var canvas)) canvas.enabled = visible;
        if (TryGetComponent<UnityEngine.UI.GraphicRaycaster>(out var raycaster)) raycaster.enabled = visible;
        if (toolsPanel != null) toolsPanel.SetActive(visible);
        if (menuButton != null) menuButton.gameObject.SetActive(visible);
    }

    // 컴포넌트가 꺼져 P를 받을 수 없을 때 조작 가능한 UI만 남지 않도록 정리합니다.
    private void OnDisable() => SetPanelVisible(false);

    // 게임오버·전환 중의 연속 클릭을 막습니다. 패널을 열어도 게임 시간이나 엄마 이벤트를 정지하지 않습니다.
    private void RefreshButtons()
    {
        bool usable = CanUse;
        if (menuButton != null) menuButton.interactable = usable;
        if (nextEventButton != null) nextEventButton.interactable = usable && eventDirector != null && eventDirector.isActiveAndEnabled;
        // 가중치는 클릭 가능 여부에 사용하지 않습니다. 확률이 낮거나 0인 연출도 개발 중 직접 재현할 수 있어야 합니다.
        foreach (var shortcut in eventShortcuts)
            if (shortcut != null && shortcut.Button != null)
                shortcut.Button.interactable = usable && eventDirector != null && eventDirector.CanRunEventForDevelopment(shortcut.Event);
        bool canSwitch = usable && !miniGameManager.IsTransitioning;
        foreach (var shortcut in miniGameShortcuts)
            if (shortcut != null && shortcut.Button != null)
                shortcut.Button.interactable = canSwitch;
        if (flappyButton != null) flappyButton.interactable = canSwitch;
        if (snakeButton != null) snakeButton.interactable = canSwitch;
        if (dinoButton != null) dinoButton.interactable = canSwitch;
        if (sortingButton != null) sortingButton.interactable = canSwitch;
        if (!usable) SetPanelVisible(false);
    }

    // P와 기존 메뉴 버튼이 같은 경로를 사용합니다. 버튼을 누르거나 P를 다시 누르면 UI 전체를 감춥니다.
    // 일차 도입·게임오버 중에는 기존 CanUse 정책을 유지하며 일반 배포 빌드에서도 열 수 없습니다.
    public void TogglePanel()
    {
        if (CanUse && toolsPanel != null) SetPanelVisible(!toolsPanel.activeSelf);
    }

    public void RunNextEventImmediately()
    {
        if (CanUse && eventDirector != null) eventDirector.TryRunNextEventImmediately();
        RefreshButtons();
    }

    // 각 버튼 OnClick에 해당 이벤트를 Object 인자로 미리 저장합니다. UI는 추첨 목록·진행도·미니게임 상태를 수정하지 않습니다.
    public void RunEventImmediately(MainGameEventBase selected)
    {
        if (CanUse && eventDirector != null) eventDirector.TryRunEventForDevelopment(selected);
        RefreshButtons();
    }

    public void OpenFlappyMiniGame() => OpenMiniGame(flappySceneName);
    public void OpenSnakeMiniGame() => OpenMiniGame(snakeSceneName);
    // 추가 게임도 동일한 전환 경로에서 목숨·진행도·엄마 이벤트를 유지하며 R 시작을 기다립니다.
    public void OpenDinoMiniGame() => OpenMiniGame(dinoSceneName);
    public void OpenSortingMiniGame() => OpenMiniGame(sortingSceneName);

    // 저장된 버튼 OnClick의 문자열 인자로 씬을 지정합니다. 등록 여부와 전환 중 중복 요청은 매니저가 검사합니다.
    public void OpenMiniGame(string sceneName)
    {
        if (CanUse) miniGameManager.TryLoadMiniGameForDevelopment(sceneName);
        RefreshButtons();
    }
}
