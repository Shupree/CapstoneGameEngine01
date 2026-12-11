using System;
using System.Collections.Generic;
using UnityEngine;

// Door_7의 실제 이동 신호만 읽습니다. 이벤트의 문·배우·발각 시간은 변경하지 않고 전용 소스로 개폐음만 재생합니다.
[DisallowMultipleComponent, RequireComponent(typeof(AudioSource), typeof(SoundSource))]
public sealed class DoorMovementAudio : MonoBehaviour
{
    public enum PlaybackMoment
    {
        [InspectorName("이동 시작")] MovementStarted,
        [InspectorName("이동 완료")] MovementFinished
    }

    [Serializable]
    public sealed class CueSettings
    {
        [Range(0f, 1f), InspectorName("개별 음량 배율")] public float volume = 1f;
        [InspectorName("재생 기준")] public PlaybackMoment moment;
        [Min(0f), InspectorName("기준 이후 지연 (초)")] public float delaySeconds;
    }

    [Serializable]
    public sealed class EventSettings
    {
        [InspectorName("적용 이벤트")] public MainGameEventBase eventBehaviour;
        [InspectorName("문 열림 소리")] public CueSettings opening = new CueSettings();
        [InspectorName("문 닫힘 소리")] public CueSettings closing = new CueSettings();
    }

    [SerializeField, InspectorName("방문 제어기")] private DoorController door;
    [SerializeField, InspectorName("메인 게임 매니저")] private MiniGameManager miniGameManager;
    [SerializeField, Range(0f, 1f), InspectorName("전체 개폐음 음량")] private float volume = 0.8f;
    [Tooltip("등록한 이벤트가 실행 중일 때만 방문 소리를 재생합니다. 새 이벤트는 이 목록에 추가하면 됩니다.")]
    [SerializeField, InspectorName("이벤트별 설정")] private List<EventSettings> events = new List<EventSettings>();
    private AudioSource source;
    private bool? trackedOpening;
    private bool waitingForFinish;
    private float cueVolume, cueDelay;

    private void Awake() => source = GetComponent<AudioSource>();

    private void OnEnable()
    {
        if (!Application.isPlaying || door == null) return;
        door.MovementStarted += HandleStarted;
        door.MovementFinished += HandleFinished;
        door.StateSetImmediately += StopPlayback;
        // 이벤트가 이미 정상 종료된 뒤 남아 있는 닫힘 소리·지연 예약도 전체 게임 종료에서는 정리합니다.
        if (miniGameManager != null)
        {
            miniGameManager.GameOverTriggered += HandleGameOver;
            miniGameManager.GameFinished += StopPlayback;
        }
    }

    // Director는 한 번에 한 이벤트만 실행합니다. 첫 일치 항목을 선택해 다른 안전 연출·게임오버에는 소리를 추가하지 않습니다.
    private EventSettings FindRunningEvent()
    {
        foreach (var entry in events)
            if (entry != null && entry.eventBehaviour != null && entry.eventBehaviour.IsRunning) return entry;
        return null;
    }

    private void HandleStarted(bool opening)
    {
        // 반대 방향 이동이나 새 이벤트가 시작되면 이전 클립과 DSP 예약을 함께 취소합니다.
        StopPlayback();
        // 문틈에 멈추는 동작에는 완전 개폐용 음원을 내지 않습니다. 마지막 Close에서 기존 설정대로 한 번 재생합니다.
        if (door != null && door.TargetOpenness > 0f && door.TargetOpenness < 1f) return;
        var entry = FindRunningEvent();
        if (entry == null) return;
        var cue = opening ? entry.opening : entry.closing;
        if (cue == null) return;
        trackedOpening = opening;
        // 이동 도중 Inspector를 수정해도 시작·완료 양쪽에서 중복 재생되지 않도록 이번 동작의 설정을 저장합니다.
        waitingForFinish = cue.moment == PlaybackMoment.MovementFinished;
        cueVolume = Mathf.Clamp01(cue.volume);
        cueDelay = Mathf.Max(0f, cue.delaySeconds);
        if (!waitingForFinish) PlayCue(opening);
    }

    private void HandleFinished(bool opening)
    {
        if (trackedOpening != opening) return;
        if (waitingForFinish) PlayCue(opening);
        trackedOpening = null;
        waitingForFinish = false;
        // 정상 종료 후의 클립 잔향은 유지합니다. 초기화·이벤트 취소는 StateSetImmediately로 따로 정리합니다.
    }

    private void PlayCue(bool opening)
    {
        if (source == null || !source.isActiveAndEnabled || cueVolume <= 0f || volume <= 0f) return;
        var clip = SoundManager.ResolveClip(opening ? SoundId.DoorOpen : SoundId.DoorClose);
        if (clip == null)
        {
            Debug.LogWarning("[DoorMovementAudio] GameAudio의 DoorOpen/DoorClose 음원 연결을 확인해 주세요.", this);
            return;
        }
        source.clip = clip;
        source.loop = false;
        source.volume = Mathf.Clamp01(volume) * cueVolume;
        // 오디오 시계로 지연을 예약합니다. Tab·Shift는 방문 소리의 시계를 멈추지 않습니다.
        if (cueDelay <= 0f) source.Play();
        else source.PlayDelayed(cueDelay);
    }

    private void StopPlayback()
    {
        trackedOpening = null;
        waitingForFinish = false;
        if (source == null) return;
        // Stop은 아직 시작하지 않은 PlayDelayed도 취소하므로 게임오버 뒤에 늦은 개폐음이 남지 않습니다.
        source.Stop();
        source.clip = null;
    }

    private void HandleGameOver(EGameOverReason reason) => StopPlayback();

    private void OnDisable()
    {
        if (door != null)
        {
            door.MovementStarted -= HandleStarted;
            door.MovementFinished -= HandleFinished;
            door.StateSetImmediately -= StopPlayback;
        }
        if (miniGameManager != null)
        {
            miniGameManager.GameOverTriggered -= HandleGameOver;
            miniGameManager.GameFinished -= StopPlayback;
        }
        StopPlayback();
    }
}
