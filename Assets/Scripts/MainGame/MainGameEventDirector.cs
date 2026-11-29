using System.Collections.Generic;
using UnityEngine;

// MainGame 씬에만 존재합니다. 미니게임 로딩/Tab 정지와 독립적으로 한 번에 하나의 이벤트를 진행합니다.
public sealed class MainGameEventDirector : MonoBehaviour
{
    public enum DirectorState { Waiting, Running, Stopped }

    // 이벤트 종류와 선택 비중을 한 목록에서 관리합니다. 합이 100이 아니어도 유효한 가중치의 비율로 선택합니다.
    [System.Serializable]
    public sealed class EventEntry
    {
        [SerializeField, InspectorName("이벤트")] private MainGameEventBase eventBehaviour;
        [SerializeField, Min(0), InspectorName("가중치")]
        [Tooltip("0이면 선택하지 않습니다. 선택 비율은 실행 가능한 이벤트들의 가중치 합을 기준으로 계산합니다.")]
        private int weight = 1;

        public MainGameEventBase Event => eventBehaviour;
        public int Weight => Mathf.Max(0, weight);

        public EventEntry(MainGameEventBase eventBehaviour, int weight)
        {
            this.eventBehaviour = eventBehaviour;
            this.weight = Mathf.Max(0, weight);
        }
    }

    [SerializeField] private MiniGameManager miniGameManager;
    // 이전 씬의 단순 참조 목록을 유지해 역직렬화 시 참조를 잃지 않습니다. 새 목록으로 옮긴 뒤 비웁니다.
    [SerializeField, HideInInspector]
    private List<MainGameEventBase> events = new List<MainGameEventBase>();
    [Header("Weighted Random Events")]
    [Tooltip("이벤트 참조와 가중치를 함께 설정합니다. 실행 가능한 이벤트들의 가중치 합을 기준으로 확률을 계산합니다.")]
    [SerializeField, InspectorName("이벤트별 선택 가중치")]
    private List<EventEntry> eventEntries = new List<EventEntry>();
    [Header("Next Event Delay (Seconds)")]
    [Tooltip("이벤트가 완전히 종료된 뒤 다음 이벤트까지의 기본 대기 범위입니다. X=최소, Y=최대입니다. 아래의 2개 클리어당 감소량을 적용하며, 변경값은 다음 대기 예약부터 반영됩니다.")]
    [SerializeField] private Vector2 intervalSeconds = new Vector2(30f, 120f);
    [Header("미니게임 2개 클리어당 감소량 (초)")]
    // 최소/최대 감소량을 독립적으로 조절합니다. 0으로 설정한 쪽은 클리어 수에 따른 단축을 적용하지 않습니다.
    [Tooltip("미니게임 2개를 클리어할 때마다 기본 최소 대기 시간에서 줄일 시간입니다. 다음 대기 예약부터 적용됩니다.")]
    [SerializeField, Min(0f)]
    private float minimumDelayReduction = 0.5f;
    [Tooltip("미니게임 2개를 클리어할 때마다 기본 최대 대기 시간에서 줄일 시간입니다. 다음 대기 예약부터 적용됩니다.")]
    [SerializeField, Min(0f)]
    private float maximumDelayReduction = 1f;
    [Header("Runtime State (Read for debugging)")]
    [SerializeField] private DirectorState state;
    [SerializeField] private float secondsUntilNextEvent;
    private readonly List<EventEntry> candidates = new List<EventEntry>();
    private MainGameEventBase activeEvent;

    public DirectorState State => state;
    public MainGameEventBase ActiveEvent => activeEvent;
    public float SecondsUntilNextEvent => secondsUntilNextEvent;
    // 실제 발각 판정과 심장 소리가 각 이벤트의 같은 위험 구간을 읽습니다.
    public bool IsDetectionActive => state == DirectorState.Running && activeEvent != null && activeEvent.IsDetectionActive;

    private void OnEnable()
    {
        UpgradeLegacyEvents();
        // Singleton getter로 없는 매니저를 생성하지 않습니다. 저장된 MainGame 참조로만 연결합니다.
        if (miniGameManager == null)
        {
            state = DirectorState.Stopped;
            Debug.LogError("[MainGame Event] MiniGameManager 참조가 필요합니다.", this);
            return;
        }
        miniGameManager.GameOverTriggered += HandleGameOver;
        miniGameManager.GameFinished += StopEvents;
        if (miniGameManager.IsGameOver || miniGameManager.IsGameFinished) StopEvents();
        else ScheduleNextEvent();
    }

    private void Update()
    {
        if (state == DirectorState.Stopped) return;
        if (state == DirectorState.Running)
        {
            // 완료는 각 이벤트의 엄마 퇴장과 문·창문 닫힘까지 포함합니다. 그 프레임부터 새 대기 시간을 셉니다.
            if (activeEvent == null || !activeEvent.IsRunning)
            {
                activeEvent = null;
                ScheduleNextEvent();
            }
            return;
        }

        secondsUntilNextEvent = Mathf.Max(0f, secondsUntilNextEvent - Time.deltaTime);
        if (secondsUntilNextEvent > 0f) return;
        TryStartRandomEvent();
    }

    // 자동 예약과 개발자 도구가 같은 가중치 선택 경로를 사용합니다. 이전 종류가 다시 선택되는 것도 허용합니다.
    private bool TryStartRandomEvent()
    {
        var selected = SelectEvent(Random.value);
        if (selected == null)
        {
            Debug.LogWarning("[MainGame Event] 실행 가능한 이벤트가 없어 다음 주기에 다시 확인합니다.", this);
            ScheduleNextEvent();
            return false;
        }
        return TryStartEvent(selected);
    }

    // 무작위 선택과 개발자 지정 실행 모두 같은 상태 전환을 거칩니다. 완료 뒤의 대기 예약·발각 판정도 기존 경로를 유지합니다.
    private bool TryStartEvent(MainGameEventBase selected)
    {
        activeEvent = selected;
        state = DirectorState.Running;
        secondsUntilNextEvent = 0f;
        if (!activeEvent.TryBegin())
        {
            activeEvent = null;
            ScheduleNextEvent();
            return false;
        }
        return true;
    }

    // 개발자 지정 실행은 확률(0 포함)을 무시하되 등록 여부·참조·활성 상태는 검사합니다. 잘못된 요청이 현재 연출을 취소하면 안 됩니다.
    public bool CanRunEventForDevelopment(MainGameEventBase requested)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        return isActiveAndEnabled && miniGameManager != null && !miniGameManager.IsGameOver && !miniGameManager.IsGameFinished &&
            requested != null && requested.isActiveAndEnabled && requested.CanRun &&
            eventEntries.Exists(entry => entry != null && entry.Event == requested);
#else
        return false;
#endif
    }

    // 같은 종류를 다시 눌러도 먼저 Cancel로 공유 문·배우·소리를 정리합니다. 일반 배포 빌드의 직접 호출도 위 검사에서 거부합니다.
    public bool TryRunEventForDevelopment(MainGameEventBase requested)
    {
        if (!CanRunEventForDevelopment(requested)) return false;
        if (activeEvent != null) activeEvent.Cancel();
        activeEvent = null;
        return TryStartEvent(requested);
    }

    // 누적 가중치 구간으로 선택합니다. double 합계로 큰 정수들의 덧셈 오버플로를 피하고, 0 가중치는 제외합니다.
    private MainGameEventBase SelectEvent(float normalizedRoll)
    {
        candidates.Clear();
        double totalWeight = 0d;
        foreach (var entry in eventEntries)
        {
            if (entry == null || entry.Weight <= 0) continue;
            var behaviour = entry.Event;
            if (behaviour == null || !behaviour.isActiveAndEnabled || behaviour.IsRunning || !behaviour.CanRun) continue;
            candidates.Add(entry);
            totalWeight += entry.Weight;
        }
        if (candidates.Count == 0) return null;

        double roll = Mathf.Clamp01(normalizedRoll) * totalWeight;
        double cumulativeWeight = 0d;
        foreach (var entry in candidates)
        {
            cumulativeWeight += entry.Weight;
            if (roll < cumulativeWeight) return entry.Event;
        }
        // Random.value의 상한 1도 포함될 수 있으므로 마지막 유효 항목으로 마무리합니다.
        return candidates[candidates.Count - 1].Event;
    }

    // 기존 씬/프리팹은 기본 가중치 1로 한 번만 이전합니다. 이미 설정된 가중치와 새 목록은 덮어쓰지 않습니다.
    private void UpgradeLegacyEvents()
    {
        foreach (var legacyEvent in events)
        {
            if (legacyEvent == null || eventEntries.Exists(entry => entry != null && entry.Event == legacyEvent)) continue;
            eventEntries.Add(new EventEntry(legacyEvent, 1));
        }
        events.Clear();
    }

    // 즉시 실행은 현재 연출을 먼저 취소합니다. 소리·엄마·문 정리는 각 이벤트의 Cancel 계약을 통해 수행합니다.
    public bool TryRunNextEventImmediately()
    {
        if (!isActiveAndEnabled || miniGameManager == null || miniGameManager.IsGameOver || miniGameManager.IsGameFinished)
            return false;
        if (activeEvent != null) activeEvent.Cancel();
        activeEvent = null;
        return TryStartRandomEvent();
    }

    private void LateUpdate()
    {
        // 매니저의 Update에서 Shift 숨김을 먼저 반영합니다. Tab 정지 여부는 발각을 막지 않습니다.
        if (IsDetectionActive && miniGameManager != null && !miniGameManager.IsMiniGameHidden)
            miniGameManager.TriggerGameOver(EGameOverReason.CaughtByMother);
    }

    // 이벤트 완료 뒤 MiniGameManager의 누적 클리어 수로 난이도를 계산합니다. 기본 범위를 직접 줄이지 않아 중복 예약이나 재시작 때 감소량이 누적되지 않습니다.
    private void ScheduleNextEvent()
    {
        int clearedPairs = miniGameManager != null ? Mathf.Max(0, miniGameManager.CurrentClearedCount) / 2 : 0;
        float min = Mathf.Max(0f, intervalSeconds.x - clearedPairs * Mathf.Max(0f, minimumDelayReduction));
        // 짧은 기본 대기 범위에서도 음수와 최소/최대 역전을 방지합니다. 이미 진행 중인 대기는 재추첨하지 않습니다.
        float max = Mathf.Max(min, intervalSeconds.y - clearedPairs * Mathf.Max(0f, maximumDelayReduction));
        secondsUntilNextEvent = Random.Range(min, max);
        state = DirectorState.Waiting;
    }

    // Inspector의 역전된 범위와 음수 감소량을 보정합니다. 감소량의 최소/최대 항목은 서로 독립적인 설정입니다.
    private void OnValidate()
    {
        UpgradeLegacyEvents();
        intervalSeconds.x = Mathf.Max(0f, intervalSeconds.x);
        intervalSeconds.y = Mathf.Max(intervalSeconds.x, intervalSeconds.y);
        minimumDelayReduction = Mathf.Max(0f, minimumDelayReduction);
        maximumDelayReduction = Mathf.Max(0f, maximumDelayReduction);
    }

    private void HandleGameOver(EGameOverReason reason) => StopEvents();

    // 공통 종료만 담당하며 개별 이벤트의 문/배우 종류는 알지 못합니다.
    public void StopEvents()
    {
        state = DirectorState.Stopped;
        secondsUntilNextEvent = 0f;
        if (activeEvent != null) activeEvent.Cancel();
        activeEvent = null;
    }

    private void OnDisable()
    {
        if (miniGameManager != null)
        {
            miniGameManager.GameOverTriggered -= HandleGameOver;
            miniGameManager.GameFinished -= StopEvents;
        }
        StopEvents();
    }
}
