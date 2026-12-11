using System;
using System.Collections.Generic;
using UnityEngine;

// 보통은 씬에 저장한 값을 사용합니다. 이 에셋은 어려움 진입 때만 실행 인스턴스에 복사하며 원본 씬은 변경하지 않습니다.
[CreateAssetMenu(menuName = "MainGame/어려움 난이도 설정", fileName = "HardDifficulty")]
public sealed class MainGameDifficultyProfile : ScriptableObject
{
    [Serializable]
    public sealed class EventWeight
    {
        [InspectorName("이벤트 이름")] public string name;
        [Tooltip("MainGameEventBase 파생 스크립트의 클래스명입니다. 새 이벤트를 추가할 때만 지정합니다.")]
        [InspectorName("이벤트 스크립트명")] public string eventTypeName;
        [Min(0), InspectorName("선택 가중치")] public int weight;
    }

    [Header("다음 이벤트 대기 (이벤트가 완전히 끝난 뒤, 초)")]
    public Vector2 intervalSeconds = new Vector2(15f, 60f);
    [Min(0f), InspectorName("2개 클리어당 최소 시간 감소")] public float minimumDelayReduction = 0.75f;
    [Min(0f), InspectorName("2개 클리어당 최대 시간 감소")] public float maximumDelayReduction = 1.5f;
    [Header("재등장 확률 조절")]
    [Min(0f), InspectorName("발생할 때마다 감소 (%p)")] public float probabilityReductionPercent = 4f;
    [Min(0f), InspectorName("최소 확률 (%)")] public float minimumEventProbabilityPercent = 1f;
    [Tooltip("합계 100이면 각 값이 첫 추첨의 %입니다. 이후에는 기존의 발생 이력 감소 규칙을 적용합니다. 미등록 이벤트는 씬의 가중치를 유지합니다.")]
    [InspectorName("이벤트별 초기 가중치")] public List<EventWeight> eventWeights = new List<EventWeight>();

    [Serializable] public sealed class DoorVisitTiming
    {
        [Min(0f), InspectorName("발소리 종료 후 대기")] public float afterFootstepsDelay = 0.6f;
        [Min(0f), InspectorName("문 열기 시작 후 발각 유예")] public float detectionDelay = 0.6f;
        [InspectorName("침대 앞 관찰 시간 (최소·최대)")] public Vector2 watchSeconds = new Vector2(5f, 8f);
    }
    [Serializable] public sealed class DoorGapPeekSettings
    {
        [Range(0f,100f), InspectorName("재등장 확률 (%)")] public float chancePercent = 50f;
        [Range(0.05f,0.95f), InspectorName("남겨둘 문 열림 정도")] public float gapOpenness = 0.3f;
        [Min(0f), InspectorName("문틈 정지 후 등장 대기 (초)")] public float beforePeekSeconds = 0.5f;
        [Min(0f), InspectorName("문틈 관찰 시간 (초)")] public float watchSeconds = 0.8f;
    }
    [Serializable] public sealed class DoorRushTiming
    {
        [Min(0f), InspectorName("발소리 종료 후 대기")] public float afterFootstepsDelay = 0.6f;
        [Min(0f), InspectorName("문 열기 시작 후 발각 유예")] public float detectionDelay = 0.5f;
        [Min(0f), InspectorName("문이 열린 뒤 돌진 전 대기")] public float beforeRushDelay = 0.5f;
        [Min(0f), InspectorName("침대 앞 관찰 시간")] public float watchSeconds = 2.5f;
    }
    [Serializable] public sealed class WindowPeekTiming
    {
        [Min(0f), InspectorName("첫 노크 종료 후 대기")] public float afterFirstKnockDelay = 0.6f;
        [Min(0f), InspectorName("두 번째 노크 종료 후 대기")] public float afterSecondKnockDelay = 0.6f;
        [Min(0f), InspectorName("관찰 시간")] public float watchSeconds = 2.5f;
        [Min(0.01f), InspectorName("상체 등장·복귀 시간")] public float peekTransitionSeconds = 0.25f;
        [Min(0.01f), InspectorName("창문 열기 시간")] public float windowOpenSeconds = 0.6f;
        [Min(0.01f), InspectorName("창문 닫기 시간")] public float windowCloseSeconds = 0.6f;
    }
    [Serializable] public sealed class ClosetVisitTiming
    {
        [Min(0f), InspectorName("작은 소리 사이 간격")] public float quietSoundInterval = 0.3f;
        [Min(0f), InspectorName("두 번째 소리 종료 후 등장 대기")] public float revealDelay = 0.6f;
        [Min(0f), InspectorName("등장 후 돌진 전 대기")] public float beforeRushDelay = 0.25f;
        [Min(0f), InspectorName("침대 앞 관찰 시간")] public float watchSeconds = 2.5f;
    }
    [Serializable] public sealed class ComputerVisitTiming
    {
        [Min(0f), InspectorName("모니터 잡음 경고 시간")] public float noiseSeconds = 1f;
        [Min(0.01f), InspectorName("기어 나오는 시간")] public float crawlSeconds = 1.5f;
        [Min(0.01f), InspectorName("일어서는 시간")] public float standSeconds = 0.5f;
        [Min(0f), InspectorName("침대 앞 관찰 시간")] public float watchSeconds = 2.5f;
    }
    [Serializable] public sealed class FootstepsTiming
    {
        [Min(0f), InspectorName("되돌아가기 전 대기")] public float turnaroundDelay = 0.6f;
    }
    [Serializable] public sealed class ClosetScareTiming
    {
        [Min(0f), InspectorName("작은 소리 사이 간격")] public float quietSoundInterval = 0.3f;
        [Min(0f), InspectorName("두 번째 소리 종료 후 열기 대기")] public float beforeOpenDelay = 0.6f;
        [Min(0f), InspectorName("완전 개방 후 유지 시간")] public float openHoldSeconds = 1f;
        [Min(0f), InspectorName("닫힌 뒤 마지막 소리까지 대기")] public float afterCloseDelay = 0.3f;
    }
    [Serializable] public sealed class ComputerScareTiming
    {
        [Min(0f), InspectorName("모니터 잡음 경고 시간")] public float noiseSeconds = 1f;
        [Min(0f), InspectorName("의자 이동 시간")] public float moveOutSeconds = 0.4f;
        [Min(0f), InspectorName("의자 도착 후 대기")] public float chairHoldSeconds = 0.75f;
        [Min(0f), InspectorName("의자 복귀 시간")] public float returnSeconds = 0.4f;
    }
    [Serializable] public sealed class WindowScareTiming
    {
        [Min(0f), InspectorName("첫 노크 종료 후 대기")] public float afterFirstKnockDelay = 0.6f;
        [Min(0f), InspectorName("두 번째 노크 종료 후 대기")] public float afterSecondKnockDelay = 0.6f;
        [Min(0f), InspectorName("완전 개방 후 유지 시간")] public float openHoldSeconds = 2f;
        [Min(0.01f), InspectorName("창문 열기 시간")] public float windowOpenSeconds = 0.6f;
        [Min(0.01f), InspectorName("창문 닫기 시간")] public float windowCloseSeconds = 0.6f;
    }

    [Serializable] public sealed class CeilingVisitTiming
    {
        [Min(0f), InspectorName("발소리 종료 후 등장 대기")] public float afterFootstepsDelay = 0.6f;
        [Min(0.01f), InspectorName("작은 크기에서 성장하는 시간")] public float growSeconds = 0.7f;
        [Min(0.01f), InspectorName("천장 전체 이동 시간")] public float crawlSeconds = 3f;
        [Min(0.01f), InspectorName("바닥으로 내려오는 시간")] public float descendSeconds = 0.8f;
        [Min(0f), InspectorName("침대 앞 관찰 시간")] public float watchSeconds = 1.5f;
        [Min(0.1f), InspectorName("기는 동작 재생 배율")] public float crawlAnimationSpeed = 1.25f;
        [Min(0.01f), InspectorName("퇴장 이동 속도")] public float exitMoveSpeed = 2.4f;
        [Min(0.1f), InspectorName("퇴장 걷기 재생 배율")] public float exitPlaybackSpeed = 0.85f;
    }

    [Header("어려움 전용 문틈 재등장")]
    // 일반·돌진 문 방문만 공유하는 어려움 전용 퇴장 변형입니다. 별도 이벤트 가중치를 추가하지 않습니다.
    [InspectorName("문 방문·돌진의 문틈 재등장")] public DoorGapPeekSettings doorGapPeek = new DoorGapPeekSettings();
    [Header("이벤트별 시간 (초)")]
    [InspectorName("문 방문")] public DoorVisitTiming doorVisit = new DoorVisitTiming();
    [InspectorName("문 돌진 방문")] public DoorRushTiming doorRush = new DoorRushTiming();
    [InspectorName("창문 등장")] public WindowPeekTiming windowPeek = new WindowPeekTiming();
    [InspectorName("옷장 등장")] public ClosetVisitTiming closetVisit = new ClosetVisitTiming();
    [InspectorName("컴퓨터 등장")] public ComputerVisitTiming computerVisit = new ComputerVisitTiming();
    [InspectorName("발소리만")] public FootstepsTiming footstepsOnly = new FootstepsTiming();
    [InspectorName("빈 옷장")] public ClosetScareTiming closetScare = new ClosetScareTiming();
    [InspectorName("빈 컴퓨터")] public ComputerScareTiming computerScare = new ComputerScareTiming();
    [InspectorName("빈 창문")] public WindowScareTiming windowScare = new WindowScareTiming();
    [InspectorName("천장 등장")] public CeilingVisitTiming ceilingVisit = new CeilingVisitTiming();

    // 종류별 분기는 Director에 추가하지 않습니다. 새 이벤트는 목록에 클래스명·가중치를 추가하고 ApplyDifficulty를 구현합니다.
    public bool TryGetWeight(MainGameEventBase eventBehaviour, out int weight)
    {
        foreach (var entry in eventWeights)
        {
            if (entry == null || entry.eventTypeName != eventBehaviour.GetType().Name) continue;
            weight = Mathf.Max(0, entry.weight);
            return true;
        }
        weight = 0;
        return false;
    }

    private void OnValidate()
    {
        intervalSeconds.x = Mathf.Max(0f, intervalSeconds.x);
        intervalSeconds.y = Mathf.Max(intervalSeconds.x, intervalSeconds.y);
    }
}
