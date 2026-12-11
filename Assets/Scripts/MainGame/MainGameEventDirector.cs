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
        [Header("Runtime Probability (Read for debugging)")]
        [Tooltip("현재 실행 가능한 이벤트를 기준으로 계산한 다음 추첨 확률(%)입니다. 자동 갱신되는 조회용 값입니다.")]
        [SerializeField] private float currentProbabilityPercent;
        [Tooltip("이번 MainGame에서 이 이벤트가 실제로 시작된 횟수입니다. 전체 재시작 시 초기화됩니다.")]
        [SerializeField] private int occurrenceCount;

        public MainGameEventBase Event => eventBehaviour;
        public int Weight => Mathf.Max(0, weight);
        public float CurrentProbabilityPercent => currentProbabilityPercent;
        public int OccurrenceCount => occurrenceCount;

        // 기본 가중치는 수정하지 않고 실행 중 결과만 표시해 Inspector 설정과 재시작 기준을 보존합니다.
        internal void SetRuntimeProbability(float probability, int count)
        {
            currentProbabilityPercent = probability;
            occurrenceCount = count;
        }

        // 프로필은 이번 실행 인스턴스에만 적용됩니다. 보통 씬의 직렬화 데이터는 바꾸지 않습니다.
        internal void SetDifficultyWeight(int value) => weight = Mathf.Max(0, value);

        public EventEntry(MainGameEventBase eventBehaviour, int weight)
        {
            this.eventBehaviour = eventBehaviour;
            this.weight = Mathf.Max(0, weight);
        }
    }

    [SerializeField] private MiniGameManager miniGameManager;
    [Header("어려움 난이도")]
    [Tooltip("어려움으로 진입할 때만 적용합니다. 에셋에서 확률·발생 주기·이벤트별 시간을 조절하고 MainGame에 다시 진입하거나 Retry하면 반영됩니다. 보통은 기존 씬 설정을 사용합니다.")]
    [SerializeField] private MainGameDifficultyProfile hardDifficultyProfile;
    public MainGameDifficulty AppliedDifficulty { get; private set; }
    // 이전 씬의 단순 참조 목록을 유지해 역직렬화 시 참조를 잃지 않습니다. 새 목록으로 옮긴 뒤 비웁니다.
    [SerializeField, HideInInspector]
    private List<MainGameEventBase> events = new List<MainGameEventBase>();
    [Header("Weighted Random Events")]
    [Tooltip("이벤트 참조와 기본 가중치를 설정합니다. 시작 확률을 계산한 뒤 실제 발생 이력에 따라 다음 확률을 줄입니다.")]
    [SerializeField, InspectorName("이벤트별 선택 가중치")]
    private List<EventEntry> eventEntries = new List<EventEntry>();
    [Header("Event Repeat Probability")]
    [Tooltip("이벤트가 실제로 시작될 때마다 해당 이벤트의 다음 확률에서 줄일 퍼센트포인트입니다. 예: 38%에서 4를 줄이면 34%입니다. 0이면 감소하지 않습니다.")]
    [SerializeField, Min(0f)] private float probabilityReductionPercent = 4f;
    [Tooltip("실행 가능한 각 이벤트의 최소 실제 확률(%)입니다. 가중치 0은 계속 제외하며, 후보가 많아 불가능한 설정은 100/후보 수로 보정합니다.")]
    [SerializeField, Min(0f)] private float minimumEventProbabilityPercent = 1f;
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
    // 발생 순서를 보관하여 Inspector 설정이나 실행 가능 후보가 바뀌어도 누적 이력을 잃지 않고 다시 계산합니다.
    private readonly List<MainGameEventBase> eventHistory = new List<MainGameEventBase>();
    private readonly Dictionary<MainGameEventBase, int> occurrenceCounts = new Dictionary<MainGameEventBase, int>();
    private readonly Dictionary<EventEntry, double> candidateProbabilities = new Dictionary<EventEntry, double>();
    private readonly HashSet<EventEntry> minimumProbabilityEntries = new HashSet<EventEntry>();
    private MainGameEventBase activeEvent;
    // Director는 MainGame 재생성마다 새로 만들어집니다. 비활성화·타이머 재예약만으로 같은 일차의 초회 상태를 되돌리지 않습니다.
    private bool firstDoorVisitPending = true;

    public DirectorState State => state;
    public MainGameEventBase ActiveEvent => activeEvent;
    public float SecondsUntilNextEvent => secondsUntilNextEvent;
    public bool IsFirstDoorVisitPending => firstDoorVisitPending;
    // 실제 발각 판정과 심장 소리가 각 이벤트의 같은 위험 구간을 읽습니다.
    public bool IsDetectionActive => state == DirectorState.Running && activeEvent != null && activeEvent.IsDetectionActive;

    // Awake는 이 컴포넌트의 OnEnable보다 먼저 실행되어 첫 이벤트 예약부터 선택한 난이도를 사용합니다.
    private void Awake()
    {
        AppliedDifficulty = MainGameDifficultySession.Selected;
        // 하드코어도 어려움과 같은 이벤트 설정을 씁니다(차이는 매니저의 시작 목숨뿐).
        if (!MainGameDifficultySession.UsesHardProfile(AppliedDifficulty)) return;
        if (hardDifficultyProfile == null)
        {
            Debug.LogError("[MainGame Difficulty] 어려움 난이도 설정 에셋이 필요합니다.", this);
            return;
        }
        UpgradeLegacyEvents();
        var profile = hardDifficultyProfile;
        intervalSeconds = profile.intervalSeconds;
        intervalSeconds.x = Mathf.Max(0f, intervalSeconds.x);
        intervalSeconds.y = Mathf.Max(intervalSeconds.x, intervalSeconds.y);
        minimumDelayReduction = Mathf.Max(0f, profile.minimumDelayReduction);
        maximumDelayReduction = Mathf.Max(0f, profile.maximumDelayReduction);
        probabilityReductionPercent = Mathf.Max(0f, profile.probabilityReductionPercent);
        minimumEventProbabilityPercent = Mathf.Max(0f, profile.minimumEventProbabilityPercent);
        foreach (var entry in eventEntries)
        {
            if (entry == null || entry.Event == null) continue;
            if (profile.TryGetWeight(entry.Event, out int weight)) entry.SetDifficultyWeight(weight);
            entry.Event.ApplyDifficulty(profile);
        }
    }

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

    // 다른 이벤트의 Awake가 끝난 뒤 첫 확률 표시를 갱신하여 초기화 순서에 따른 후보 누락을 막습니다.
    private void Start() => RefreshProbabilities(true);

    private void Update()
    {
        if (state == DirectorState.Stopped) return;
        // 일차 화면이 표시되는 동안 다음 이벤트 대기를 소비하지 않습니다. 페이드가 끝난 뒤부터 진행합니다.
        if (miniGameManager != null && miniGameManager.IsDayIntroActive) return;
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

    // 자동 예약과 다음 이벤트 즉시 실행은 일차 첫 방문을 공유합니다. 이후에는 기존 감소 확률로 추첨합니다.
    private bool TryStartRandomEvent()
    {
        var selected = firstDoorVisitPending ? SelectFirstDoorVisit() : SelectEvent(Random.value);
        if (selected == null)
        {
            Debug.LogWarning("[MainGame Event] 실행 가능한 이벤트가 없어 다음 주기에 다시 확인합니다.", this);
            ScheduleNextEvent();
            return false;
        }
        return TryStartEvent(selected);
    }

    // 첫 방문은 가중치와 난이도에 관계없이 일반 문 방문으로 고정합니다. 돌진 등 다른 문 이벤트를 대신 고르지 않습니다.
    // 등록이 없거나 TryBegin이 실패하면 기존 재예약 경로를 사용하고 초회 권한을 소모하지 않습니다.
    private MainGameEventBase SelectFirstDoorVisit()
    {
        foreach (var entry in eventEntries)
            if (entry != null && entry.Event != null && entry.Event is MotherDoorVisitEvent) return entry.Event;
        return null;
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
        // 지정 실행도 일반 문 방문 자체가 성공했다면 초회를 수행한 것으로 봅니다. 다른 종류의 지정 실행은 그대로 허용합니다.
        if (selected is MotherDoorVisitEvent) firstDoorVisitPending = false;
        // 자동 추첨과 개발자 즉시 실행 모두 실제 시작에 성공했을 때만 한 번 기록합니다. 실패·조회·취소는 추가 차감하지 않습니다.
        eventHistory.Add(selected);
        occurrenceCounts.TryGetValue(selected, out int count);
        occurrenceCounts[selected] = count + 1;
        RefreshProbabilities(true);
        return true;
    }

    // 개발자 지정 실행은 확률(0 포함)을 무시하되 등록 여부·참조·활성 상태는 검사합니다. 잘못된 요청이 현재 연출을 취소하면 안 됩니다.
    public bool CanRunEventForDevelopment(MainGameEventBase requested)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        return isActiveAndEnabled && miniGameManager != null && !miniGameManager.IsGameOver && !miniGameManager.IsGameFinished && !miniGameManager.IsDayIntroActive &&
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

    // 누적 실제 확률로 선택합니다. 조회만으로 이력을 바꾸지 않으며, 가중치 0과 실행 불가능한 항목은 계속 제외합니다.
    private MainGameEventBase SelectEvent(float normalizedRoll)
    {
        RefreshProbabilities(false);
        double totalProbability = 0d;
        foreach (var entry in candidates) totalProbability += candidateProbabilities[entry];
        double roll = Mathf.Clamp01(normalizedRoll) * totalProbability;
        double cumulativeProbability = 0d;
        MainGameEventBase lastPositiveEvent = null;
        foreach (var entry in candidates)
        {
            double probability = candidateProbabilities[entry];
            if (probability <= 0d) continue;
            lastPositiveEvent = entry.Event;
            cumulativeProbability += probability;
            if (roll < cumulativeProbability) return entry.Event;
        }
        // 최소 확률을 0으로 설정해 소진된 항목이 있어도 상한 1에서는 마지막 양수 확률 항목만 선택합니다.
        return lastPositiveEvent;
    }

    // 실행 중인 이벤트도 포함하면 '현재 연출이 끝난 뒤'의 확률을 Inspector에 표시할 수 있습니다.
    private void RefreshProbabilities(bool includeRunningEvents)
    {
        candidates.Clear();
        candidateProbabilities.Clear();
        foreach (var entry in eventEntries)
        {
            if (entry == null) continue;
            var behaviour = entry.Event;
            int count = 0;
            if (behaviour != null) occurrenceCounts.TryGetValue(behaviour, out count);
            entry.SetRuntimeProbability(0f, count);
            if (entry.Weight <= 0 || behaviour == null || !behaviour.isActiveAndEnabled ||
                (!includeRunningEvents && behaviour.IsRunning) || !behaviour.CanRun) continue;
            candidates.Add(entry);
        }
        if (candidates.Count == 0) return;

        double minimum = System.Math.Min(Mathf.Clamp(minimumEventProbabilityPercent, 0f, 100f), 100d / candidates.Count);
        AssignInitialProbabilities(minimum);
        double reduction = Mathf.Clamp(probabilityReductionPercent, 0f, 100f);
        if (reduction > 0d)
            foreach (var occurred in eventHistory) ApplyOccurrenceReduction(occurred, reduction, minimum);
        foreach (var entry in candidates)
        {
            occurrenceCounts.TryGetValue(entry.Event, out int count);
            entry.SetRuntimeProbability((float)candidateProbabilities[entry], count);
        }
    }

    // 원래 가중치 비율을 유지하되 최소 확률 미만인 항목만 먼저 고정하고 남은 확률을 재배분합니다.
    private void AssignInitialProbabilities(double minimum)
    {
        minimumProbabilityEntries.Clear();
        double remainingWeight = 0d;
        foreach (var entry in candidates) remainingWeight += entry.Weight;
        double remainingProbability = 100d;
        bool changed;
        do
        {
            changed = false;
            foreach (var entry in candidates)
            {
                if (minimumProbabilityEntries.Contains(entry)) continue;
                double probability = remainingWeight > 0d ? remainingProbability * entry.Weight / remainingWeight : 0d;
                if (probability + 0.000000000001d >= minimum) continue;
                candidateProbabilities[entry] = minimum;
                minimumProbabilityEntries.Add(entry);
                remainingProbability -= minimum;
                remainingWeight -= entry.Weight;
                changed = true;
            }
        } while (changed && minimumProbabilityEntries.Count < candidates.Count);
        foreach (var entry in candidates)
            if (!minimumProbabilityEntries.Contains(entry))
                candidateProbabilities[entry] = remainingWeight > 0d ? remainingProbability * entry.Weight / remainingWeight : minimum;
    }

    // 실제 확률에서 감소량을 뺀 뒤 다른 후보의 현재 비율대로 돌려줍니다. 총합과 최소 확률을 함께 보장합니다.
    private void ApplyOccurrenceReduction(MainGameEventBase occurred, double reduction, double minimum)
    {
        if (occurred == null) return;
        double selectedTotal = 0d, otherTotal = 0d;
        int selectedEntries = 0;
        foreach (var entry in candidates)
        {
            if (entry.Event == occurred)
            {
                selectedTotal += candidateProbabilities[entry];
                selectedEntries++;
            }
            else otherTotal += candidateProbabilities[entry];
        }
        double availableReduction = selectedTotal - selectedEntries * minimum;
        // 후보가 하나뿐이면 다른 곳에 배분할 수 없으므로 100%를 유지합니다.
        if (otherTotal <= 0d || availableReduction <= 0.000000000001d) return;
        double loss = System.Math.Min(reduction, availableReduction);
        foreach (var entry in candidates)
        {
            double probability = candidateProbabilities[entry];
            double change = entry.Event == occurred
                ? -loss * System.Math.Max(0d, probability - minimum) / availableReduction
                : loss * probability / otherTotal;
            candidateProbabilities[entry] = System.Math.Max(minimum, probability + change);
        }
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
        if (!isActiveAndEnabled || miniGameManager == null || miniGameManager.IsGameOver || miniGameManager.IsGameFinished || miniGameManager.IsDayIntroActive)
            return false;
        if (activeEvent != null) activeEvent.Cancel();
        activeEvent = null;
        return TryStartRandomEvent();
    }

    private void LateUpdate()
    {
        // 매니저의 Update에서 Shift 숨김을 먼저 반영합니다. Tab 정지 여부는 발각을 막지 않습니다.
        if (IsDetectionActive && miniGameManager != null && !miniGameManager.IsDayIntroActive && !miniGameManager.IsMiniGameHidden)
            miniGameManager.TriggerGameOver(EGameOverReason.CaughtByMother);
    }

    // 이벤트 완료 뒤 MiniGameManager의 누적 클리어 수로 난이도를 계산합니다. 기본 범위를 직접 줄이지 않아 중복 예약이나 재시작 때 감소량이 누적되지 않습니다.
    private void ScheduleNextEvent()
    {
        RefreshProbabilities(true);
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
        probabilityReductionPercent = Mathf.Clamp(probabilityReductionPercent, 0f, 100f);
        minimumEventProbabilityPercent = Mathf.Clamp(minimumEventProbabilityPercent, 0f, 100f);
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
