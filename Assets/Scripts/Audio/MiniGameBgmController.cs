using System;
using System.Collections.Generic;
using GE.MiniGames;
using UnityEngine;

// 미니게임 진행·씬 전환은 매니저가 소유하고, 이 컴포넌트는 곡 선택·반복·BGM 음량만 담당합니다.
[DisallowMultipleComponent, RequireComponent(typeof(AudioSource), typeof(SoundSource))]
public sealed class MiniGameBgmController : MonoBehaviour
{
    public enum Track
    {
        [InspectorName("재생 안 함")] None,
        [InspectorName("Playful — 경쾌함")] Playful,
        [InspectorName("Tension — 긴장감")] Tension,
        [InspectorName("Minigame Bgm 02")] Bgm02,
        // 기존 씬에 저장된 선택 번호를 보존하고 승인된 새 곡은 끝에 추가합니다.
        [InspectorName("Dance Drive — 댄스")] DanceDrive,
        [InspectorName("Bubble Circuit — 경쾌한 바운스")] BubbleCircuit,
        [InspectorName("Neon Switch — 빠른 액션")] NeonSwitch
    }

    [Serializable]
    public sealed class Assignment
    {
        [InspectorName("미니게임 씬")] public string sceneName;
        [InspectorName("사용할 BGM")] public Track track;
        [Range(0f, 1f), InspectorName("개별 음량 배율")] public float volumeMultiplier = 1f;
    }

    [Header("BGM 음량")]
    [Tooltip("BGM 전용 음량입니다. 클리어음·엄마 효과음은 변경하지 않습니다. 플레이 중에도 바로 반영됩니다.")]
    // 효과음과 별도로 기존 BGM 0.08에서 20% 높입니다. 이벤트 중에는 아래 감쇠 배율을 그대로 적용합니다.
    [SerializeField, Range(0f, 1f), InspectorName("BGM 기본 음량")] private float volume = 0.096f;
    [Tooltip("발소리만 나는 안전 이벤트를 포함해 엄마 이벤트가 진행 중일 때 BGM에 추가로 곱합니다.")]
    [SerializeField, Range(0f, 1f), InspectorName("엄마 이벤트 중 음량 배율")] private float eventVolumeMultiplier = 0.25f;
    [SerializeField, Min(0f), InspectorName("감쇠 전환 시간 (초)")] private float duckSeconds = 0.15f;
    [SerializeField] private MainGameEventDirector eventDirector;
    [Header("미니게임별 곡 선택")]
    [SerializeField] private List<Assignment> assignments = new List<Assignment>();

    private AudioSource source;
    private Assignment activeAssignment;
    private string activeScene;
    private int activeRun = -1;
    private float eventGain = 1f;
    public AudioSource Source => source != null ? source : source = GetComponent<AudioSource>();

    // Ready에서는 침묵하고, R 시작·실패 후 R 재도전은 새 실행 번호로 처음부터 재생합니다.
    // Tab 정지·재개는 기존 SoundManager가 MiniGame 그룹을 Pause/UnPause하므로 같은 위치를 유지합니다.
    public void HandleState(string sceneName, int runId, MiniGameState state)
    {
        if (state == MiniGameState.Paused) return;
        if (state != MiniGameState.Playing) { StopPlayback(); return; }
        if (activeAssignment != null && activeScene == sceneName && activeRun == runId) return;

        StopPlayback();
        var assignment = assignments.Find(item => item != null && item.sceneName == sceneName);
        if (assignment == null || assignment.track == Track.None || Source == null) return;
        SoundId id;
        switch (assignment.track)
        {
            case Track.Playful: id = SoundId.MiniGameBgmPlayful; break;
            case Track.Tension: id = SoundId.MiniGameBgmTension; break;
            case Track.Bgm02: id = SoundId.MiniGameBgm02; break;
            case Track.DanceDrive: id = SoundId.MiniGameBgmDanceDrive; break;
            case Track.BubbleCircuit: id = SoundId.MiniGameBgmBubbleCircuit; break;
            case Track.NeonSwitch: id = SoundId.MiniGameBgmNeonSwitch; break;
            default: return;
        }
        var clip = SoundManager.ResolveClip(id);
        if (clip == null) { Debug.LogWarning($"[MiniGame BGM] {sceneName}: {id} 음원이 없습니다.", this); return; }
        activeAssignment = assignment;
        activeScene = sceneName;
        activeRun = runId;
        Source.clip = clip;
        Source.loop = true;
        ApplyVolume();
        Source.Play();
    }

    private void Update()
    {
        // 전역 시간이나 효과음 소스는 건드리지 않고 BGM만 부드럽게 낮춥니다. 숨김(Shift)은 게임 상태를 바꾸지 않습니다.
        bool eventRunning = eventDirector != null && eventDirector.ActiveEvent != null && eventDirector.ActiveEvent.IsRunning;
        float target = eventRunning ? eventVolumeMultiplier : 1f;
        eventGain = duckSeconds <= 0f ? target : Mathf.MoveTowards(eventGain, target, Time.unscaledDeltaTime / duckSeconds);
        ApplyVolume();
    }

    private void ApplyVolume()
    {
        if (Source != null) Source.volume = Mathf.Clamp01(volume * eventGain * (activeAssignment != null ? activeAssignment.volumeMultiplier : 1f));
    }

    // 성공·실패·게임오버·씬 교체에서는 클리어음과 겹치거나 이전 곡이 남지 않도록 즉시 정리합니다.
    public void StopPlayback()
    {
        if (Source != null) { Source.Stop(); Source.clip = null; }
        activeAssignment = null;
        activeScene = null;
        activeRun = -1;
    }

    private void OnDisable() => StopPlayback();
}
