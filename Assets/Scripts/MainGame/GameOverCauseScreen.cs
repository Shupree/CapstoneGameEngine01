using System;
using System.Collections.Generic;
using GE.MiniGames;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

// 게임오버 화면에 "왜 이 판이 끝났는지"를 한 줄로 설명하고, 잠시 보여 준 뒤 다음 일차로 넘깁니다.
// - 엄마 발각: 어떤 등장(문·돌진·창문·옷장·모니터·천장)에 들켰는지. 이벤트별 문구는 Inspector의 Event Causes 목록에서 고칩니다.
// - 목숨 소진: 마지막 목숨을 잃은 미니게임 제목(각 미니게임 시작 화면의 MiniGameScreenUI.startTitle).
// - 잠듦: 졸음 게이지가 가득 차 잠든 경우.
//
// 연결 계약
// - 매니저의 GameOverTriggered를 구독하고 Director·연출 상태를 조회만 합니다. 게임오버 판정·timeScale·오버레이 표시는 매니저 그대로입니다.
// - 게임오버 연출(점프스케어·목숨 소진·잠듦)이 끝나 원인 화면이 드러나면 Hold Seconds(실제 시간) 뒤
//   Retry와 같은 공개 경로 MiniGameManager.RestartMainGame()을 한 번 호출합니다. 그 전에 R·Retry?를 누르면 그대로 바로 넘어갑니다.
//   두 연출(MotherLivesDepletedScene·FallAsleepScene)은 Advance To Next Day를 꺼서 이 화면을 거치게 합니다.
// - 재시작이 확정돼 일차 화면이 준비되면(MainGameDayTransition.Phase == Prepared) 게임오버 오버레이를 끕니다.
//   두 Canvas의 정렬 순서가 같아 Retry 화면이 검은 일차 화면 위에 잠깐 남던 문제를 막기 위해서입니다. 씬을 다시 로드하므로 원래 상태 복원은 필요 없습니다.
// - 원인 문구는 GameOverOverlay의 Text(Game over cause)에만 씁니다. 새 Image는 만들지 않습니다.
// 씬 배치는 Tools > Art > Place Game Over Cause가 만듭니다(저장 안 함).
[DisallowMultipleComponent]
public sealed class GameOverCauseScreen : MonoBehaviour
{
    [Serializable]
    public sealed class EventCause
    {
        public MainGameEventBase mainEvent;
        [Tooltip("이 이벤트에 들켰을 때 표시할 문구.")]
        public string text;
    }

    [Header("연결")]
    [SerializeField] private MiniGameManager miniGameManager;
    [SerializeField] private MainGameEventDirector eventDirector;
    [SerializeField] private MainGameDayTransition dayTransition;
    [Tooltip("매니저의 GameOverOverlay. 재시작이 확정되면 끕니다.")]
    [SerializeField] private GameObject gameOverOverlay;
    [SerializeField] private TMP_Text causeLabel;
    [Tooltip("이 연출들이 재생 중이면 원인 화면 대기 시간을 세지 않습니다.")]
    [SerializeField] private MotherJumpscare jumpscare;
    [SerializeField] private MotherLivesDepletedScene livesDepletedScene;
    [SerializeField] private FallAsleepScene fallAsleepScene;

    [Header("자동 진행")]
    [Tooltip("연출이 끝나고 원인 화면을 보여 주는 시간(초, 실제 시간). 끝나면 다음 일차로 넘어갑니다.")]
    [SerializeField, Min(0.5f)] private float holdSeconds = 4f;
    [Tooltip("끄면 예전처럼 R·Retry?를 누를 때까지 원인 화면에 머뭅니다.")]
    [SerializeField] private bool autoAdvance = true;

    [Header("문구")]
    [SerializeField] private List<EventCause> eventCauses = new List<EventCause>();
    [Tooltip("목록에 없는 엄마 이벤트에 들켰을 때의 문구.")]
    [SerializeField] private string caughtFallback = "엄마에게 들켰다";
    [Tooltip("{0} = 마지막 목숨을 잃은 미니게임 제목.")]
    [SerializeField] private string livesDepletedFormat = "'{0}'에서 마지막 목숨을 잃었다";
    [Tooltip("미니게임 제목을 찾지 못했을 때의 문구.")]
    [SerializeField] private string livesDepletedFallback = "미니게임에서 목숨을 모두 잃었다";
    [SerializeField] private string fellAsleepText = "게임기를 내려놓고 버티다 잠들어 버렸다";

    private MainGameEventBase lastActiveEvent;
    private float shownSeconds;
    private bool requestedRestart;

    /// <summary>이번 게임오버에 표시하는 원인 문구(테스트·확인용).</summary>
    public string CauseText { get; private set; } = string.Empty;
    /// <summary>원인 화면이 드러난 뒤 흐른 실제 시간(테스트·확인용).</summary>
    public float ShownSeconds => shownSeconds;

    private void OnEnable()
    {
        if (miniGameManager != null) miniGameManager.GameOverTriggered += HandleGameOver;
    }

    private void OnDisable()
    {
        if (miniGameManager != null) miniGameManager.GameOverTriggered -= HandleGameOver;
    }

    private void HandleGameOver(EGameOverReason reason)
    {
        shownSeconds = 0f;
        requestedRestart = false;
        CauseText = Describe(reason);
        if (causeLabel != null) causeLabel.text = CauseText;
    }

    private void Update()
    {
        if (miniGameManager == null) return;
        // Director는 게임오버에서 이벤트를 먼저 정리할 수 있으므로, 진행 중이던 이벤트를 매 프레임 기억해 둡니다.
        if (!miniGameManager.IsGameOver)
        {
            if (eventDirector != null && eventDirector.ActiveEvent != null) lastActiveEvent = eventDirector.ActiveEvent;
            return;
        }

        // 재시작이 확정됐으면(R·Retry?·자동 진행 모두) 검은 일차 화면 위에 Retry 화면이 남지 않게 오버레이를 끕니다.
        if (dayTransition != null && dayTransition.Phase == MainGameDayTransition.TransitionPhase.Prepared)
        {
            if (gameOverOverlay != null && gameOverOverlay.activeSelf) gameOverOverlay.SetActive(false);
            return;
        }
        if (!autoAdvance || requestedRestart || miniGameManager.IsTransitioning || CutscenePlaying()) return;

        shownSeconds += Time.unscaledDeltaTime;
        if (shownSeconds < holdSeconds) return;
        requestedRestart = true;
        miniGameManager.RestartMainGame();
    }

    private bool CutscenePlaying() =>
        (jumpscare != null && jumpscare.IsPlaying) || (livesDepletedScene != null && livesDepletedScene.IsPlaying) ||
        (fallAsleepScene != null && fallAsleepScene.IsPlaying);

    private string Describe(EGameOverReason reason)
    {
        switch (reason)
        {
            case EGameOverReason.CaughtByMother:
                var caughtBy = eventDirector != null && eventDirector.ActiveEvent != null ? eventDirector.ActiveEvent : lastActiveEvent;
                foreach (var entry in eventCauses)
                    if (entry != null && entry.mainEvent != null && entry.mainEvent == caughtBy && !string.IsNullOrEmpty(entry.text)) return entry.text;
                return caughtFallback;
            case EGameOverReason.LivesDepleted:
                string title = FindMiniGameTitle();
                return string.IsNullOrEmpty(title) ? livesDepletedFallback : string.Format(livesDepletedFormat, title);
            case EGameOverReason.FellAsleep:
                return fellAsleepText;
            default:
                return string.Empty;
        }
    }

    // 목숨 소진 게임오버 시점에는 마지막 미니게임 씬이 아직 Additive로 남아 있습니다(언로드는 재시작에서 함).
    // 매니저 내부 상태를 늘리지 않고, 로드된 MiniGame## 씬의 시작 화면 제목을 읽습니다. 시작 안내 MiniGame00은 제외합니다.
    private static string FindMiniGameTitle()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded || !scene.name.StartsWith("MiniGame") || scene.name == "MiniGame00") continue;
            foreach (var root in scene.GetRootGameObjects())
            {
                var ui = root.GetComponentInChildren<MiniGameScreenUI>(true);
                if (ui != null && !string.IsNullOrWhiteSpace(ui.startTitle)) return ui.startTitle.Trim();
            }
        }
        return null;
    }
}
