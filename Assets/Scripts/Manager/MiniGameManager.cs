using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem; // New Input System 사용
using GE.MiniGames;

// 미니게임의 Update보다 먼저 입력을 처리해, 정지 프레임에 게임이 한 틱 더 진행되지 않게 합니다.
[DefaultExecutionOrder(-100)]
public class MiniGameManager : SingletonMono<MiniGameManager>
{
    [Header("Scene Configuration")]
    [Tooltip("18개의 미니게임 씬 이름 목록 (Build Profiles / Settings에 등록 필요)")]
    [SerializeField] private List<string> miniGameSceneNames = new List<string>();

    [Header("Game Progress")]
    [SerializeField] private int totalMiniGamesToClear = 18;
    [SerializeField] private int currentClearedCount = 0;

    [Header("MainGame Lives")]
    // 시작 목숨은 로비에서 확정한 난이도(MainGameDifficultySession)로 고릅니다. Retry는 같은 난이도라 같은 수로 다시 시작합니다.
    [Tooltip("쉬움 난이도의 시작 목숨입니다.")]
    [SerializeField, Min(1)] private int startingLives = 4;
    [Tooltip("보통 난이도의 시작 목숨입니다.")]
    [SerializeField, Min(1)] private int hardStartingLives = 3;
    [Tooltip("어려움 난이도의 시작 목숨입니다.")]
    [SerializeField, Min(1)] private int hardcoreStartingLives = 1;
    [SerializeField] private int currentLives = 4;
    private int appliedStartingLives = 4;

    [Header("MainGame Game Over UI")]
    [Tooltip("MainGame 하이어라키에 배치한 전체 화면 게임오버 Image입니다.")]
    [SerializeField] private GameObject gameOverOverlay;
    [SerializeField] private UnityEngine.UI.Button gameOverRetryButton;
    [SerializeField] private GameOverCauseScreen gameOverCauseScreen;
    [Header("MainGame Day Transition")]
    [Tooltip("MainGame 하이어라키에 배치한 일차 표시 화면입니다. 최초 진입과 전체 Retry에서 사용합니다.")]
    [SerializeField] private MainGameDayTransition dayTransition;
    private MiniGameController introInputController;
    private bool keyboardInputBeforeIntro;
    private bool isStartingSession;
    private bool isGameOver;
    private double? lastLifeLostAt;
    private bool isRestarting;
    private float timeScaleBeforeGameOver = 1f;
    private EGameOverReason gameOverReason = EGameOverReason.None;
    [Tooltip("마지막 목숨을 잃은 순간 엄마 이벤트가 진행 중인지 확인합니다.")]
    [SerializeField] private MainGameEventDirector eventDirector;
    private int lastFailedRunId = -1;
    private string currentMiniGameTitle;

    private string currentLoadedMiniGame = string.Empty;            // 현재 로드된 미니게임 씬 이름
    private List<string> remainingMiniGames = new List<string>();   // 아직 로드되지 않은 미니게임 씬 이름 목록
    private bool isLoading = false;
    private bool isMiniGameHidden;
    private string loadingMiniGameScene = string.Empty;
    // 루트를 끄면 로직도 멈추므로, 그리기 컴포넌트만 원래 활성 상태와 함께 보관합니다.
    private readonly Dictionary<Camera, bool> cameraVisibility = new Dictionary<Camera, bool>();
    private readonly Dictionary<Canvas, bool> canvasVisibility = new Dictionary<Canvas, bool>();

    [Header("MiniGame Pause UI")]
    [Tooltip("MainGame 하이어라키에 배치한 일시정지 Image의 RectTransform입니다. 자식 Text도 함께 표시됩니다.")]
    [SerializeField] private RectTransform miniGamePauseOverlay;
    private bool isMiniGamePaused;
    private MiniGameTestUI currentMiniGameTestUI;

    // 현재 로드된 미니게임 씬의 루트 오브젝트 리스트
    private List<GameObject> currentMiniGameRootObjects = new List<GameObject>();

    // 현재 클리어한 미니게임 수
    public int CurrentClearedCount => currentClearedCount;
    // 게임오버 요약 등 화면 표시용 조회. 목표 판정은 기존 OnMiniGameCleared가 그대로 담당합니다.
    public int TotalMiniGamesToClear => totalMiniGamesToClear;
    public int CurrentLives => currentLives;
    /// <summary>이번 MainGame의 시작 목숨(난이도별)입니다. 하트 HUD가 표시할 칸 수로 조회합니다.</summary>
    public int StartingLives => appliedStartingLives;
    public bool IsGameOver => isGameOver;
    public bool IsGameFinished { get; private set; }
    public EGameOverReason GameOverReason => gameOverReason;
    // 발각 연출은 공유하되 원인 화면에는 미니게임 실패를 들킨 경우를 따로 표시합니다.
    public bool CaughtOnLastFailure { get; private set; }

    // 목숨 표시나 엄마 시스템은 이 이벤트를 구독할 수 있습니다. UI 오브젝트를 코드로 만들지는 않습니다.
    public event System.Action<int> LivesChanged;
    public event System.Action<EGameOverReason> GameOverTriggered;
    // 엔딩 화면은 기존 개발 영역에 두고, 목표 달성 시 MainGame 이벤트의 중단만 알립니다.
    public event System.Action GameFinished;

    // 현재 미니게임이 활성화되었는지 여부
    public bool IsMiniGameActive => !string.IsNullOrEmpty(currentLoadedMiniGame);
    public bool IsMiniGameHidden => isMiniGameHidden;
    public bool IsMiniGamePaused => isMiniGamePaused;
    // 개발자 UI는 전환 중 버튼을 잠그고 기존 비동기 씬 작업이 끝난 뒤 다시 요청합니다.
    public bool IsTransitioning => isLoading || isRestarting || isStartingSession || IsDayIntroActive || IsShowingClearProgress;
    public bool IsShowingClearProgress => progressRoutine != null;
    public bool IsDayIntroActive => dayTransition != null && (dayTransition.IsPlaying || isStartingSession);
    // 읽기 전용: 화면 빛 연출(MiniGameScreenGlow)이 미니게임 영역 색을 읽을 때 같은 viewport를 쓰기 위해 공개합니다.
    public Rect MiniGameViewportRect => miniGameRect;
    // 게임기 리그의 크기/위치는 유지하고, 실제 베젤 안쪽에 맞춰 미니게임 표시 영역만 확장합니다.
    // MainGame 합성 화면 기준 보정입니다. 콘텐츠 자체의 4:3 확대는 MiniGameScreenUI가 담당합니다.
    public Rect MiniGameContentViewportRect
    {
        get
        {
            var size=miniGameRect.size*1.1f;
            var center=miniGameRect.center+new Vector2(0,-.02f);
            return new Rect(center-size*.5f,size);
        }
    }

    [Header("MiniGame Camera Viewport Settings")]
    [Tooltip("미니게임 카메라의 위치 및 크기 (X, Y: 위치 / W, H: 크기 비율 0~1)")]
    [SerializeField] private Rect miniGameRect = new Rect(0.15f, 0.15f, 0.7f, 0.7f);

    private Camera currentMiniGameCamera;
    // 올클리어 UI도 마지막 미니게임과 같은 카메라·viewport로 그려 게임기 베젤 안에 유지합니다.
    public Camera MiniGameCamera => currentMiniGameCamera;
    // 추가 연결부: 현재 씬의 결과 구독만 보관하며, 클리어 집계는 기존 OnMiniGameCleared가 담당합니다.
    private MiniGameController currentMiniGameController;
    private System.Action<MiniGameResult> currentResultHandler;
    private bool currentClearHandled;
    private MiniGameController passSource;
    private Coroutine passRoutine;
    // PASS는 개별 게임이, 집계 후 2초 진행도와 엔딩은 메인 게임기 캔버스가 표시합니다.
    [SerializeField] private MainGameAllClear clearDisplay;
    private Coroutine progressRoutine;

    [Header("MiniGame Clear Audio")]
    [Tooltip("하이어라키의 클리어음 전용 2D 소스입니다. 음량은 해당 AudioSource 또는 MiniGame 믹서 그룹에서 조절합니다.")]
    [SerializeField] private AudioSource miniGameClearSource;

    [Header("MiniGame BGM")]
    [Tooltip("곡 배정·음량은 연결된 MiniGameBgmController에서 조절합니다. 상태 전환만 이 매니저가 전달합니다.")]
    [SerializeField] private MiniGameBgmController miniGameBgm;

    protected override void Awake()
    {
        // SingletonMono의 Awake()를 호출하여 DontDestroyOnLoad 및 중복 방지 처리
        base.Awake();
        if (Singleton != this) return;
        SceneManager.sceneLoaded += HandleMiniGameSceneLoaded;
        // 새 일차의 실제 씬 진입부터 잽니다. Tab 정지와 데스신의 timeScale 변경은 총시간에 영향을 주지 않습니다.
        MainGameDayTransition.Run.BeginDay(MainGameDayTransition.CurrentDay, Time.realtimeSinceStartupAsDouble);

        // MainGame을 새로 생성할 때마다 진행도와 목숨을 초기화합니다. 미니게임 로컬 재시도에는 적용하지 않습니다.
        currentClearedCount = 0;
        appliedStartingLives = Mathf.Max(1, MainGameDifficultySession.Selected switch
        {
            MainGameDifficulty.Hard => hardStartingLives,
            MainGameDifficulty.Hardcore => hardcoreStartingLives,
            _ => startingLives,
        });
        currentLives = appliedStartingLives;
        ResetMiniGamePool();
        RefreshPauseOverlay();
        if (gameOverOverlay != null) gameOverOverlay.SetActive(false);
    }

    private IEnumerator Start()
    {
        isStartingSession = true;
        // 안내 씬을 검은 화면 뒤에서 먼저 준비합니다. 연출이 끝날 때까지 입력과 엄마 이벤트는 대기합니다.
        yield return RoutineLoadMiniGame("MiniGame00");
        if (dayTransition != null) yield return dayTransition.PlayIntro();
        RestoreDayIntroInput();
        // 페이드 완료와 입력 복원 사이의 한 프레임도 준비 중으로 취급합니다.
        isStartingSession = false;
    }

    // 시작 화면은 성공 결과를 보내지 않습니다. 첫 게임 선택만 기존 랜덤 로드 경로에 맡깁니다.
    public void StartMiniGameSession()
    {
        if (currentLoadedMiniGame != "MiniGame00" || isLoading || isGameOver || isRestarting || IsDayIntroActive) return;
        LoadRandomMiniGame();
    }

    private void Update()
    {
        // 미니게임이 동작 중일 때, Inspector에서 바꾼 Viewport Rect 수치를 실시간 반영 (디버깅용 코드)
        if (IsMiniGameActive && currentMiniGameCamera != null)
        {
            currentMiniGameCamera.rect = MiniGameContentViewportRect;
        }

        // 숨김을 먼저 처리합니다. Shift로 게임기를 닫은 동안에는 Tab 전환을 받지 않습니다.
        if (!isGameOver && !isRestarting && !IsGameFinished && !IsDayIntroActive)
        {
            HandleShiftHideInput();
            if (IsMiniGameActive && !isLoading) HandleTabPauseInput();
        }

        // Inspector에서 바꾼 카메라 영역과 하이어라키의 정지 UI 영역을 함께 맞춥니다.
        RefreshPauseOverlay();
    }

    // Tab의 눌림 순간만 처리합니다. 키를 계속 누르고 있어도 정지/재개가 반복되지 않습니다.
    private void HandleTabPauseInput()
    {
        if (Keyboard.current == null || isMiniGameHidden) return;
        if (!Keyboard.current.tabKey.wasPressedThisFrame) return;
        if (currentMiniGameController == null) return;

        // 시작 대기와 결과 화면은 그대로 두고, 실제 플레이 중인 미니게임만 전환합니다.
        if (currentMiniGameController.State == MiniGameState.Playing)
            currentMiniGameController.PauseGame();
        else if (currentMiniGameController.State == MiniGameState.Paused)
            currentMiniGameController.ResumeGame();
    }

    // 컨트롤러의 실제 상태를 기준으로 UI를 갱신합니다. 포커스 상실로 정지해도 표시가 일치합니다.
    private void HandleMiniGameStateChanged(MiniGameState state)
    {
        isMiniGamePaused = state == MiniGameState.Paused;
        // 미니게임 소리만 상태를 따릅니다. 엄마 경고음과 게임오버 연출의 오디오 시계는 계속 진행합니다.
        SoundManager.Singleton?.SetMiniGamePaused(isMiniGamePaused);
        // 재개는 믹서 소스의 UnPause 이후 처리해 곡을 처음부터 다시 재생하지 않습니다.
        if (miniGameBgm != null && currentMiniGameController != null)
            miniGameBgm.HandleState(currentLoadedMiniGame, currentMiniGameController.RunId, state);
        RefreshPauseOverlay();
    }

    // UI는 씬에 미리 배치하고 여기서는 표시와 영역만 제어합니다. Tab은 전역 시간을 멈추지 않습니다.
    private void RefreshPauseOverlay()
    {
        if (miniGamePauseOverlay == null) return;

        miniGamePauseOverlay.anchorMin = MiniGameContentViewportRect.position;
        miniGamePauseOverlay.anchorMax = MiniGameContentViewportRect.position + MiniGameContentViewportRect.size;
        miniGamePauseOverlay.offsetMin = Vector2.zero;
        miniGamePauseOverlay.offsetMax = Vector2.zero;

        bool visible = IsMiniGameActive && !isLoading && isMiniGamePaused && !isMiniGameHidden && !isGameOver;
        if (miniGamePauseOverlay.gameObject.activeSelf != visible)
            miniGamePauseOverlay.gameObject.SetActive(visible);
    }

    // Shift는 누르고 있는 동안 화면만 숨깁니다. 정지가 필요하면 숨기기 전에 Tab을 눌러야 합니다.
    private void HandleShiftHideInput()
    {
        bool held = Keyboard.current != null &&
            (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed);
        if (held != isMiniGameHidden) SetMiniGameHidden(held);
    }

    // 시간·컨트롤러 상태·루트 활성 상태는 변경하지 않습니다. 원래 꺼져 있던 카메라/Canvas도 보존합니다.
    private void SetMiniGameHidden(bool hidden)
    {
        isMiniGameHidden = hidden;
        if (hidden)
        {
            CaptureAndHidePresentation(SceneManager.GetSceneByName(currentLoadedMiniGame));
            CaptureAndHidePresentation(SceneManager.GetSceneByName(loadingMiniGameScene));
        }
        else RestorePresentation();
        RefreshPauseOverlay();
    }

    private void LateUpdate()
    {
        if (!isMiniGameHidden) return;
        // 게임 실행 중 새 Canvas가 생성되거나 로컬 UI가 갱신되어도 렌더링 직전까지 숨김을 유지합니다.
        CaptureAndHidePresentation(SceneManager.GetSceneByName(currentLoadedMiniGame));
        CaptureAndHidePresentation(SceneManager.GetSceneByName(loadingMiniGameScene));
    }

    private void HandleMiniGameSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // Additive 로드 완료 콜백은 첫 렌더링보다 먼저 옵니다. Shift 중 씬이 바뀌어도 화면이 깜빡이지 않습니다.
        if (isMiniGameHidden && scene.name == loadingMiniGameScene) CaptureAndHidePresentation(scene);
    }

    private void CaptureAndHidePresentation(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) return;
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var camera in root.GetComponentsInChildren<Camera>(true))
            {
                if (!cameraVisibility.ContainsKey(camera)) cameraVisibility.Add(camera, camera.enabled);
                camera.enabled = false;
            }
            foreach (var canvas in root.GetComponentsInChildren<Canvas>(true))
            {
                if (!canvasVisibility.ContainsKey(canvas)) canvasVisibility.Add(canvas, canvas.enabled);
                canvas.enabled = false;
            }
        }
    }

    private void RestorePresentation()
    {
        foreach (var item in cameraVisibility) if (item.Key != null) item.Key.enabled = item.Value;
        foreach (var item in canvasVisibility) if (item.Key != null) item.Key.enabled = item.Value;
        cameraVisibility.Clear();
        canvasVisibility.Clear();
    }

    private void ResetMiniGamePool()
    {
        remainingMiniGames.Clear();
        foreach (string sceneName in miniGameSceneNames)
        {
            if (!string.IsNullOrWhiteSpace(sceneName) && sceneName != "MiniGame00" && !remainingMiniGames.Contains(sceneName))
                remainingMiniGames.Add(sceneName);
        }
    }

    // 랜덤 미니게임 씬을 Additive 모드로 로드
    public void LoadRandomMiniGame()
    {
        if (isLoading || isGameOver || isRestarting || IsGameFinished || IsDayIntroActive || IsShowingClearProgress) return;
        if (currentClearedCount >= totalMiniGamesToClear)
        {
            OnGameEnding();
            return;
        }

        if (remainingMiniGames.Count == 0)
        {
            ResetMiniGamePool();
        }

        if (remainingMiniGames.Count == 0)
        {
            Debug.LogWarning("[MiniGame] 등록된 미니게임 씬이 없습니다.");
            return;
        }

        // 풀이 새로 채워져도 다른 후보가 있으면 방금 끝낸 씬을 연속 선택하지 않습니다.
        var candidateIndices = new List<int>();
        for (int i = 0; i < remainingMiniGames.Count; i++)
        {
            if (remainingMiniGames[i] != currentLoadedMiniGame) candidateIndices.Add(i);
        }
        int randomIndex = candidateIndices.Count > 0
            ? candidateIndices[Random.Range(0, candidateIndices.Count)]
            : 0;
        string selectedScene = remainingMiniGames[randomIndex];
        if (!Application.CanStreamedLevelBeLoaded(selectedScene))
        {
            Debug.LogError($"[MiniGame] Build Profiles에 등록되지 않은 씬입니다: {selectedScene}");
            return;
        }
        remainingMiniGames.RemoveAt(randomIndex);

        StartCoroutine(RoutineLoadMiniGame(selectedScene));
    }

    // 테스트용 지정 씬 교체입니다. 진행도·목숨·엄마 이벤트는 유지하고 새 컨트롤러가 Ready 상태에서 R 입력을 받습니다.
    public bool TryLoadMiniGameForDevelopment(string sceneName)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (!isActiveAndEnabled || isLoading || isGameOver || isRestarting || IsGameFinished || IsDayIntroActive) return false;
        if (string.IsNullOrWhiteSpace(sceneName) || !miniGameSceneNames.Contains(sceneName) ||
            !Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogWarning($"[Developer Tools] 등록되지 않았거나 로드할 수 없는 미니게임입니다: {sceneName}", this);
            return false;
        }
        // 강제 선택도 이번 선택 풀에서 사용한 씬으로 처리하되 전체 풀이나 누적 기록은 초기화하지 않습니다.
        remainingMiniGames.Remove(sceneName);
        StartCoroutine(RoutineLoadMiniGame(sceneName));
        return true;
#else
        // 일반 빌드에서는 UI 외부에서 메서드를 호출해도 테스트용 씬 전환을 수행하지 않습니다.
        return false;
#endif
    }

    // 실제 미니게임 씬 로딩 코루틴
    private IEnumerator RoutineLoadMiniGame(string sceneName)
    {
        isLoading = true;
        // 숨김 입력은 씬 전환 중에도 유지합니다. 이전 씬의 참조만 정리하고 새 씬을 같은 숨김 상태로 받습니다.
        loadingMiniGameScene = sceneName;
        RestorePresentation();
        UnbindMiniGameResult(true);
        currentMiniGameCamera = null;

        if (!string.IsNullOrEmpty(currentLoadedMiniGame))
        {
            yield return SceneManager.UnloadSceneAsync(currentLoadedMiniGame);
            currentMiniGameRootObjects.Clear();
        }

        AsyncOperation asyncLoad = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
        while (!asyncLoad.isDone) yield return null;

        currentLoadedMiniGame = sceneName;
        currentClearHandled = false;
        lastFailedRunId = -1;

        Scene loadedScene = SceneManager.GetSceneByName(sceneName);
        if (loadedScene.IsValid())
        {
            currentMiniGameRootObjects.AddRange(loadedScene.GetRootGameObjects());

            // Additive 씬의 UI도 MainGame의 EventSystem 하나로 처리합니다. 중복 입력 시스템이 Retry 클릭을 경쟁하지 않게 합니다.
            foreach (GameObject root in currentMiniGameRootObjects)
            {
                foreach (var eventSystem in root.GetComponentsInChildren<UnityEngine.EventSystems.EventSystem>(true))
                {
                    foreach (var module in eventSystem.GetComponents<UnityEngine.EventSystems.BaseInputModule>())
                        module.enabled = false;
                    eventSystem.enabled = false;
                }
            }

            // 로드된 미니게임 씬의 메인 카메라 찾기
            currentMiniGameCamera = null;
            foreach (var rootObj in loadedScene.GetRootGameObjects())
            {
                Camera miniGameCam = rootObj.GetComponentInChildren<Camera>();
                if (miniGameCam != null)
                {
                    currentMiniGameCamera = miniGameCam;
                    currentMiniGameCamera.rect = MiniGameContentViewportRect;

                    // URP 적용 시 Priority 설정 (구버전 Depth 대체)
                    currentMiniGameCamera.depth = 1;
                    break;
                }
            }
        }

        isLoading = false;
        loadingMiniGameScene = string.Empty;
        BindMiniGameResult(loadedScene);
        if (isMiniGameHidden) CaptureAndHidePresentation(loadedScene);
        // 엄마의 발각이 로딩 중 발생했어도, 뒤늦게 로드된 미니게임을 플레이할 수 없게 합니다.
        if (isGameOver) StopMiniGameForGameOver();
    }

    // 추가 연결부: MainGame이 로드한 씬에서만 결과를 구독합니다. 단독 테스트 씬은 매니저를 만들지 않습니다.
    private void BindMiniGameResult(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) return;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            var controller = root.GetComponentInChildren<MiniGameController>(true);
            if (controller == null) continue;

            currentMiniGameController = controller;
            // 게임 교체와 최종 클리어는 컨트롤러부터 해제하므로 안내 화면의 제목은 새 게임이 연결될 때 갱신합니다.
            currentMiniGameTitle = controller.GetComponent<MiniGameScreenUI>()?.startTitle?.Trim();
            if (IsDayIntroActive)
            {
                introInputController = controller;
                keyboardInputBeforeIntro = controller.KeyboardInputEnabled;
                controller.KeyboardInputEnabled = false;
            }
            // 00의 시작 요청은 클리어 결과 구독과 분리하여 PASS/카운트 증가를 거치지 않습니다.
            if (controller is MiniGameStartScreen startScreen) startScreen.StartRequested += StartMiniGameSession;
            // MainGame에서는 매니저가 Tab과 정지 표시를 맡고, 단독 씬의 기존 조작은 유지합니다.
            controller.ExternalPauseControl = true;
            currentMiniGameTestUI = controller.GetComponent<MiniGameTestUI>();
            if (currentMiniGameTestUI != null)
                currentMiniGameTestUI.SetExternalPauseOverlay(true);
            currentResultHandler = result => HandleMiniGameCompleted(controller, result);
            controller.Completed += currentResultHandler;
            controller.StateChanged += HandleMiniGameStateChanged;
            HandleMiniGameStateChanged(controller.State);
            return;
        }
        // 아직 공통 컨트롤러가 없는 기존 씬은 OnMiniGameCleared 직접 호출을 유지합니다.
    }

    // 스네이크를 포함한 공통 컨트롤러의 결과를 메인 진행으로 연결합니다. 실패 재시도는 같은 씬에서 유지합니다.
    private void HandleMiniGameCompleted(MiniGameController source, MiniGameResult result)
    {
        // 이전 씬/재시도의 늦은 결과와 중복 통지로 클리어 수가 잘못 증가하는 것을 차단합니다.
        if (source == null || source != currentMiniGameController || isLoading || currentClearHandled || isGameOver) return;
        if (source.gameObject.scene.name != currentLoadedMiniGame) return;
        if (result.GameId != source.GameId || result.RunId != source.RunId) return;
        if (result.Outcome == MiniGameOutcome.Success && source.State == MiniGameState.Succeeded)
        {
            // 모든 공통 미니게임은 성공음을 끝까지 들려준 뒤 집계합니다. 그림 UI가 없어도 같은 전환 규칙을 씁니다.
            if (passSource == source) return;
            passRoutine = StartCoroutine(ShowPassThenContinue(source, result.RunId));
        }
        else if (result.Outcome == MiniGameOutcome.Failure && source.State == MiniGameState.Failed)
            OnMiniGameFailed();
    }

    private IEnumerator ShowPassThenContinue(MiniGameController source, int runId)
    {
        passSource = source;
        source.KeyboardInputEnabled = false;
        // Succeeded 상태와 현재 씬을 유지하면 기존 PASS UI가 계속 표시됩니다. Shift 숨김과 엄마 이벤트는 계속 동작합니다.
        var clip = SoundManager.ResolveClip(SoundId.MiniGameClear);
        if (miniGameClearSource != null && clip != null)
        {
            miniGameClearSource.Stop();
            miniGameClearSource.clip = clip;
            miniGameClearSource.loop = false;
            miniGameClearSource.Play();
            // 실제 재생 종료를 기다리므로 공용 음원 교체나 pitch 변경 후에도 성공음이 중간에 잘리지 않습니다.
            // 최소 한 프레임은 결과를 그린 뒤 확인합니다. 음량 0도 재생 시간은 동일하게 유지합니다.
            do { yield return null; } while (miniGameClearSource != null && miniGameClearSource.isPlaying);
        }
        else
        {
            // 누락된 연결 때문에 진행을 막지는 않습니다. 씬 설정 전에는 기존 PASS 유지 시간을 보존합니다.
            Debug.LogWarning("[MiniGame] 클리어 음원 또는 전용 AudioSource가 없습니다.", this);
            yield return new WaitForSecondsRealtime(2.4f);
        }
        passRoutine = null;
        if (passSource == source) passSource = null;
        // 대기 중 개발자 씬 교체나 게임오버가 발생하면 오래된 성공으로 다음 게임을 열지 않습니다.
        if (source != null && source == currentMiniGameController && source.RunId == runId &&
            source.State == MiniGameState.Succeeded && !isGameOver && !isRestarting && !isLoading)
            OnMiniGameCleared();
    }

    // 씬 교체·전체 패배·종료는 성공 연출보다 우선합니다. 이전 실행의 소리와 지연 전환을 함께 취소합니다.
    private void CancelClearPresentation()
    {
        // 강제 교체나 패배가 2초 대기 중에 들어오면 이전 화면과 예약된 다음 씬을 함께 취소합니다.
        if (progressRoutine != null)
        {
            StopCoroutine(progressRoutine);
            progressRoutine = null;
            if (clearDisplay != null) clearDisplay.HideProgress();
        }
        if (passRoutine != null) StopCoroutine(passRoutine);
        passRoutine = null;
        passSource = null;
        if (miniGameClearSource != null) miniGameClearSource.Stop();
    }

    // 실패 결과의 공통 진입점입니다. 실행 번호로 중복 차감을 막고, 목숨이 남으면 같은 미니게임을 R로 재시도합니다.
    public void OnMiniGameFailed()
    {
        if (isGameOver || isRestarting || isLoading || currentMiniGameController == null) return;
        if (currentMiniGameController.State != MiniGameState.Failed || currentClearHandled) return;
        if (lastFailedRunId == currentMiniGameController.RunId) return;

        lastFailedRunId = currentMiniGameController.RunId;
        currentLives = Mathf.Max(0, currentLives - 1);
        // 마지막 FAIL 표시 대기 시간은 일차별 실패 시각에 포함하지 않습니다.
        if (currentLives == 0) lastLifeLostAt = Time.realtimeSinceStartupAsDouble;
        // FAIL을 보여 주는 0.8초 사이에 엄마가 퇴장할 수 있어 숨김·발각 가능 여부와 무관하게 실패 순간을 기록합니다.
        CaughtOnLastFailure = currentLives == 0 && eventDirector != null &&
            eventDirector.State == MainGameEventDirector.DirectorState.Running &&
            eventDirector.ActiveEvent != null && eventDirector.ActiveEvent.IsRunning;
        Debug.Log($"[MainGame] 미니게임 실패: 남은 목숨 {currentLives}/{appliedStartingLives}");
        LivesChanged?.Invoke(currentLives);
        if (currentLives == 0)
        {
            // 마지막 목숨도 먼저 개별 FAIL로 표시합니다. 대기 중 R 재시도로 목숨 0 상태에서 플레이하지 못하게 합니다.
            currentMiniGameController.KeyboardInputEnabled = false;
            StartCoroutine(ShowLastFailureThenGameOver(currentMiniGameController, currentMiniGameController.RunId));
        }
    }

    // 마지막 실패 연출이 끝난 뒤에만 전체 GAME OVER로 전환하며, 오래된 씬의 지연 콜백은 무시합니다.
    private IEnumerator ShowLastFailureThenGameOver(MiniGameController source, int runId)
    {
        yield return new WaitForSecondsRealtime(.8f);
        if (!isGameOver && !isRestarting && !isLoading && source != null && source == currentMiniGameController &&
            source.RunId == runId && source.State == MiniGameState.Failed && currentLives == 0)
            TriggerGameOver(EGameOverReason.LivesDepleted);
    }
    // 엄마의 발각 등 새 패배 조건도 이 메서드를 호출합니다. 첫 원인만 확정하고 이후 입력과 결과는 차단합니다.
    public void TriggerGameOver(EGameOverReason reason)
    {
        if (reason == EGameOverReason.None || isGameOver || isRestarting || IsGameFinished) return;

        // FAIL 대기 중 발각·잠듦 판정이 먼저 들어와도 마지막 목숨을 잃을 때 확정된 발각 연출을 유지합니다.
        if (CaughtOnLastFailure) reason = EGameOverReason.CaughtByMother;
        isGameOver = true;
        // 무작위 씬 번호 대신 당일 진행 순번을 남깁니다. CLEAR 표시 중에는 방금 끝낸 게임에 해당합니다.
        int stage = currentClearedCount + (currentClearHandled ? 0 : 1);
        // GameOverTriggered 구독자가 엄마 이벤트를 정리하기 전에 실패 화면과 엔딩에 쓸 원인을 한 번만 확정합니다.
        double failedAt = lastLifeLostAt ?? Time.realtimeSinceStartupAsDouble;
        string cause = gameOverCauseScreen != null ? gameOverCauseScreen.CaptureCause(reason, currentMiniGameTitle) : "실패";
        MainGameDayTransition.Run.EndDay(stage, false, failedAt, currentMiniGameTitle, cause);
        if (miniGameBgm != null) miniGameBgm.StopPlayback();
        CancelClearPresentation();
        gameOverReason = reason;
        if (dayTransition != null) dayTransition.HideImmediately();
        // 전역 시간 정지는 MainGame 게임오버에서만 수행합니다. Shift와 Tab은 이 값에 관여하지 않습니다.
        timeScaleBeforeGameOver = Time.timeScale;
        if (isMiniGameHidden) SetMiniGameHidden(false);
        StopMiniGameForGameOver();
        RefreshPauseOverlay();
        Time.timeScale = 0f;
        // 원인 화면까지 자동 진행하므로 이곳에서 재시도 버튼을 다시 켜지 않습니다.
        if (gameOverRetryButton != null) gameOverRetryButton.interactable = false;
        if (gameOverOverlay != null) gameOverOverlay.SetActive(true);
        Debug.Log($"[MainGame] 게임오버: {reason}");
        GameOverTriggered?.Invoke(reason);
    }

    // 로드 중 발각되어 뒤늦게 연결된 게임도 키보드와 결과 화면 클릭을 함께 잠급니다.
    private void StopMiniGameForGameOver()
    {
        if (currentMiniGameController == null) return;
        currentMiniGameController.KeyboardInputEnabled = false;
        currentMiniGameController.StopGame();
    }

    // 연출과 원인 화면의 자동 진행에서만 호출합니다. 새 일차의 입력 복원은 Start가 담당합니다.
    public void RestartMainGame()
    {
        if (!isGameOver || isRestarting) return;
        string sceneName = ESceneType.MainGame.ToString();
        Scene mainScene = SceneManager.GetSceneByName(sceneName);
        if (!mainScene.IsValid() || !mainScene.isLoaded || !Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError("[MainGame] 재시작할 MainGame 씬을 찾을 수 없습니다.");
            return;
        }

        isRestarting = true;
        // 자동 진행 요청이 겹치더라도 일차는 한 번만 올립니다.
        MainGameDayTransition.AdvanceDay();
        if (dayTransition != null) dayTransition.Prepare();
        StartCoroutine(RoutineRestartMainGame(mainScene));
    }

    // Additive 씬을 먼저 정리한 뒤 MainGame 전체를 다시 로드합니다. 목숨·진행도 초기화는 새 매니저 Awake의 책임입니다.
    private IEnumerator RoutineRestartMainGame(Scene mainScene)
    {
        // 로딩 중 발각된 경우 현재 작업의 완료를 기다려 두 씬 전환이 서로 충돌하지 않게 합니다.
        while (isLoading) yield return null;
        isLoading = true;
        UnbindMiniGameResult(true);
        currentMiniGameCamera = null;
        if (!string.IsNullOrEmpty(currentLoadedMiniGame))
        {
            Scene miniScene = SceneManager.GetSceneByName(currentLoadedMiniGame);
            if (miniScene.IsValid() && miniScene.isLoaded) yield return SceneManager.UnloadSceneAsync(miniScene);
        }
        currentLoadedMiniGame = string.Empty;
        currentMiniGameRootObjects.Clear();
        Time.timeScale = timeScaleBeforeGameOver;

        // DontDestroyOnLoad 매니저도 기존 MainGame에 돌려놓아 함께 파괴되게 합니다. 새 매니저가 중복 싱글톤으로 제거되는 것을 방지합니다.
        transform.SetParent(null);
        if (gameObject.scene != mainScene) SceneManager.MoveGameObjectToScene(gameObject, mainScene);
        yield return SceneManager.LoadSceneAsync(mainScene.name, LoadSceneMode.Single);
    }

    // 씬 언로드 전에 구독을 먼저 해제합니다. StopGame은 로컬 정리만 하고 결과를 다시 보내지 않습니다.
    private void UnbindMiniGameResult(bool stopGame)
    {
        // 컨트롤러가 없는 로딩·강제 종료 경로에서도 BGM을 남기지 않습니다.
        if (miniGameBgm != null) miniGameBgm.StopPlayback();
        CancelClearPresentation();
        RestoreDayIntroInput();
        MiniGameController controller = currentMiniGameController;
        var handler = currentResultHandler;
        currentMiniGameController = null;
        currentResultHandler = null;
        isMiniGamePaused = false;
        // Additive 씬 교체·Retry에서 이전 게임의 오디오 정지 상태를 다음 게임으로 넘기지 않습니다.
        if (SoundManager.Singleton != null) SoundManager.Singleton.SetMiniGamePaused(false);
        RefreshPauseOverlay();
        if (currentMiniGameTestUI != null)
            currentMiniGameTestUI.SetExternalPauseOverlay(false);
        currentMiniGameTestUI = null;
        if (controller == null) return;
        if (controller is MiniGameStartScreen startScreen) startScreen.StartRequested -= StartMiniGameSession;
        if (handler != null) controller.Completed -= handler;
        controller.StateChanged -= HandleMiniGameStateChanged;
        controller.ExternalPauseControl = false;
        if (stopGame) controller.StopGame();
    }

    protected override void OnDestroy()
    {
        SceneManager.sceneLoaded -= HandleMiniGameSceneLoaded;
        RestorePresentation();
        UnbindMiniGameResult(false);
        // 게임오버 상태에서 씬을 외부에서 닫더라도 0배 시간이 다음 화면에 남지 않게 합니다.
        if (isGameOver) Time.timeScale = timeScaleBeforeGameOver;
        base.OnDestroy();
    }

    // 준비 화면의 원래 입력 상태만 복원합니다. 게임오버·재시작 중인 이전 씬에는 입력을 다시 열지 않습니다.
    private void RestoreDayIntroInput()
    {
        if (introInputController != null && introInputController == currentMiniGameController && !isGameOver && !isRestarting)
            introInputController.KeyboardInputEnabled = keyboardInputBeforeIntro;
        introInputController = null;
    }

    // 미니게임 완전 종료/언로드 (필요시 사용)
    public void CloseMiniGameImmediately()
    {
        if (isLoading || string.IsNullOrEmpty(currentLoadedMiniGame)) return;

        StartCoroutine(RoutineCloseMiniGame());
    }

    private IEnumerator RoutineCloseMiniGame()
    {
        isLoading = true;
        UnbindMiniGameResult(true);
        currentMiniGameCamera = null;

        SetMiniGameHidden(false);

        string sceneToUnload = currentLoadedMiniGame;
        currentLoadedMiniGame = string.Empty;
        currentMiniGameRootObjects.Clear();

        yield return SceneManager.UnloadSceneAsync(sceneToUnload);

        isLoading = false;
        Debug.Log("[MiniGame Closed]: 미니게임이 완전 종료되었습니다.");
    }

    // 기존 메인 진행 진입점: 클리어 수 증가와 다음 씬/전체 종료 결정은 이 함수에서만 처리합니다.
    public void OnMiniGameCleared()
    {
        // 외부의 직접 클리어 호출도 안내 씬을 18개 목표에 포함할 수 없습니다.
        if (currentLoadedMiniGame == "MiniGame00") return;
        // 성공음 대기 중 직접 호출되어도 PASS를 건너뛰거나 중복 집계하지 않습니다.
        if (passSource != null || isLoading || !IsMiniGameActive || currentClearHandled || isGameOver || isRestarting) return;

        currentClearHandled = true;
        currentClearedCount++;
        Debug.Log($"미니게임 클리어! 현재 클리어 수: {currentClearedCount}/{totalMiniGamesToClear}");

        if (currentClearedCount >= totalMiniGamesToClear)
        {
            // 마지막 씬의 카메라는 엔딩 출력에 빌려 쓰고, 입력·게임 로직·BGM과 결과 구독만 종료합니다.
            // Shift 중 성공해도 게임기를 다시 들어 축하 화면을 보여 줍니다. 씬 정리는 홈 복귀 시 담당합니다.
            UnbindMiniGameResult(true);
            SetMiniGameHidden(false);
            // 카메라를 남겨도 이전 게임의 준비·결과 UI와 보이지 않는 버튼은 엔딩에 끼어들 수 없게 닫습니다.
            foreach (var root in currentMiniGameRootObjects)
            {
                if (root == null) continue;
                foreach (var canvas in root.GetComponentsInChildren<Canvas>(true)) canvas.enabled = false;
                foreach (var raycaster in root.GetComponentsInChildren<UnityEngine.UI.GraphicRaycaster>(true)) raycaster.enabled = false;
            }
            OnGameEnding();
        }
        else
        {
            progressRoutine = StartCoroutine(ShowProgressThenLoad());
        }
    }

    // 마지막 성공은 곧바로 엔딩으로 갑니다. 여기서는 집계가 끝난 숫자만 표시하고 Shift와 엄마 이벤트는 유지합니다.
    private IEnumerator ShowProgressThenLoad()
    {
        if (currentMiniGameController != null)
        {
            // 직접 클리어 호출도 성공음 경로와 동일하게 이전 게임의 재시도 입력을 막습니다.
            currentMiniGameController.KeyboardInputEnabled = false;
            if (clearDisplay != null) clearDisplay.ShowProgress(currentMiniGameController.GetComponent<MiniGameScreenUI>());
        }
        yield return new WaitForSecondsRealtime(2f);
        progressRoutine = null;
        if (clearDisplay != null) clearDisplay.HideProgress();
        LoadRandomMiniGame();
    }

    // 목표 달성은 한 번만 알립니다. 엄마 이벤트 중단과 별도 MainGameAllClear의 엔딩 연출이 이 알림을 구독합니다.
    private void OnGameEnding()
    {
        if (IsGameFinished) return;
        IsGameFinished = true;
        // ALL CLEAR 연출과 엔딩 버튼을 기다리는 시간은 확정된 플레이 기록에 더하지 않습니다.
        MainGameDayTransition.Run.EndDay(currentClearedCount, true, Time.realtimeSinceStartupAsDouble, currentMiniGameTitle, string.Empty);
        GameFinished?.Invoke();
        Debug.Log("게임 승리! 엄마 몰래 18개의 미니게임을 모두 클리어했습니다.");
    }

    // MenuManager의 Lobby 전환 전에만 호출합니다. 살아남은 싱글턴이 다음 MainGame의 새 매니저를 파괴하지 않게 합니다.
    public bool PrepareToLeaveMainGame()
    {
        if (IsTransitioning) return false;
        var mainScene = SceneManager.GetSceneByName("MainGame");
        if (!mainScene.IsValid() || !mainScene.isLoaded) return false;
        isRestarting = true;
        UnbindMiniGameResult(true);
        RestorePresentation();
        transform.SetParent(null);
        if (gameObject.scene != mainScene) SceneManager.MoveGameObjectToScene(gameObject, mainScene);
        return true;
    }
}
