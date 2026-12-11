using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

// 게임오버 화면에 "왜 이 판이 끝났는지"를 한 줄로 설명하고, 잠시 보여 준 뒤 다음 일차로 넘깁니다.
// - 엄마 발각: 어떤 등장(문·돌진·창문·옷장·모니터·천장)에 들켰는지. 이벤트별 문구는 Inspector의 Event Causes 목록에서 고칩니다.
// - 목숨 소진: 마지막 목숨을 잃은 미니게임 제목(각 미니게임 시작 화면의 MiniGameScreenUI.startTitle).
// - 잠듦: 졸음 게이지가 가득 차 잠든 경우.
//
// 연결 계약
// - 매니저가 GameOverTriggered를 보내기 직전에 원인 문구를 확정하고 엔딩에도 같은 문구를 넘깁니다. 게임오버 판정·timeScale·오버레이 표시는 매니저 그대로입니다.
// - 게임오버 연출(점프스케어·목숨 소진·잠듦)이 끝나 원인 화면이 드러나면 Hold Seconds(실제 시간) 뒤
//   다음 일차로 자동 진행합니다. 연출과 원인 화면을 플레이어 입력으로 건너뛸 수 없습니다.
//   두 연출(MotherLivesDepletedScene·FallAsleepScene)은 Advance To Next Day를 꺼서 이 화면을 거치게 합니다.
// - 재시작이 확정돼 일차 화면이 준비되면(MainGameDayTransition.Phase == Prepared) 게임오버 오버레이를 끕니다.
//   두 Canvas의 정렬 순서가 같아 실패 원인 화면이 검은 일차 화면 위에 잠깐 남던 문제를 막기 위해서입니다. 씬을 다시 로드하므로 원래 상태 복원은 필요 없습니다.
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

    [Header("문구")]
    [SerializeField] private List<EventCause> eventCauses = new List<EventCause>();
    [Tooltip("목록에 없는 엄마 이벤트에 들켰을 때의 문구.")]
    [SerializeField] private string caughtFallback = "엄마에게 들켰다";
    [SerializeField] private string caughtOnLastFailureText = "미니게임에 실패한 걸 엄마에게 들켰다";
    [Tooltip("{0} = 마지막 목숨을 잃은 미니게임 제목.")]
    [SerializeField] private string livesDepletedFormat = "'{0}'에서 마지막 목숨을 잃었다";
    [Tooltip("미니게임 제목을 찾지 못했을 때의 문구.")]
    [SerializeField] private string livesDepletedFallback = "미니게임에서 목숨을 모두 잃었다";
    [SerializeField] private string fellAsleepText = "게임기를 내려놓고 버티다 잠들어 버렸다";

    private float shownSeconds;
    private bool requestedRestart;

    /// <summary>이번 게임오버에 표시하는 원인 문구(테스트·확인용).</summary>
    public string CauseText { get; private set; } = string.Empty;
    /// <summary>원인 화면이 드러난 뒤 흐른 실제 시간(테스트·확인용).</summary>
    public float ShownSeconds => shownSeconds;

    // 이벤트 정리 전 한 번만 호출해 원인 화면과 일차별 기록의 문구가 달라지지 않게 합니다.
    internal string CaptureCause(EGameOverReason reason, string miniGameTitle)
    {
        shownSeconds = 0f;
        requestedRestart = false;
        CauseText = Describe(reason, miniGameTitle);
        if (causeLabel != null) causeLabel.text = CauseText;
        return CauseText;
    }

    private void Update()
    {
        if (miniGameManager == null || !miniGameManager.IsGameOver) return;

        // 다음 일차가 준비되면 검은 화면 위에 이전 실패 원인이 남지 않게 합니다.
        if (dayTransition != null && dayTransition.Phase == MainGameDayTransition.TransitionPhase.Prepared)
        {
            if (gameOverOverlay != null && gameOverOverlay.activeSelf) gameOverOverlay.SetActive(false);
            return;
        }
        if (requestedRestart || miniGameManager.IsTransitioning || CutscenePlaying()) return;

        shownSeconds += Time.unscaledDeltaTime;
        if (shownSeconds < holdSeconds) return;
        requestedRestart = true;
        miniGameManager.RestartMainGame();
    }

    private bool CutscenePlaying() =>
        (jumpscare != null && jumpscare.IsPlaying) || (livesDepletedScene != null && livesDepletedScene.IsPlaying) ||
        (fallAsleepScene != null && fallAsleepScene.IsPlaying);

    private string Describe(EGameOverReason reason, string title)
    {
        switch (reason)
        {
            case EGameOverReason.CaughtByMother:
                // 마지막 목숨을 잃고 FAIL이 보이는 동안 엄마가 퇴장할 수도 있어 당시의 판정을 우선합니다.
                if (miniGameManager.CaughtOnLastFailure) return caughtOnLastFailureText;
                var caughtBy = eventDirector != null ? eventDirector.ActiveEvent : null;
                foreach (var entry in eventCauses)
                    if (entry != null && entry.mainEvent != null && entry.mainEvent == caughtBy && !string.IsNullOrEmpty(entry.text)) return entry.text;
                return caughtFallback;
            case EGameOverReason.LivesDepleted:
                return string.IsNullOrEmpty(title) ? livesDepletedFallback : string.Format(livesDepletedFormat, title);
            case EGameOverReason.FellAsleep:
                return fellAsleepText;
            default:
                return string.Empty;
        }
    }
}
