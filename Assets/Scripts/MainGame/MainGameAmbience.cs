using System;
using UnityEngine;

// MainGame 방의 환경음(방 공기음·창밖 풀벌레·복도 냉장고·책상 시계)을 루프로 재생합니다.
// 매니저 상태를 조회만 하며 게임 진행·발각 판정에는 관여하지 않습니다.
// 각 층은 자식 오브젝트의 AudioSource + SoundSource(MainEvent)이고, 위치·3D 감쇠·기본 음량은 그 AudioSource Inspector에서 조절합니다.
// 배치는 Tools > Art > Place Room Ambience가 만듭니다(저장 안 함).
[DisallowMultipleComponent]
public sealed class MainGameAmbience : MonoBehaviour
{
    [Serializable]
    private sealed class Layer
    {
        public SoundId id;
        public AudioSource source;
        [Tooltip("시작 위치를 무작위로 정해 Retry마다 같은 구간이 반복되지 않게 합니다.")]
        public bool randomStart = true;
        [NonSerialized] public float baseVolume;
    }

    [Tooltip("조회 전용입니다. 비어 있으면 게임오버·완료 시 줄이는 처리만 하지 않습니다(싱글턴을 만들지 않음).")]
    [SerializeField] private MiniGameManager miniGameManager;
    [SerializeField] private Layer[] layers = Array.Empty<Layer>();
    [Tooltip("씬 시작 후 환경음이 커지는 시간(초)입니다. 일차 전환 화면 동안 서서히 들립니다.")]
    [SerializeField, Min(0f)] private float fadeInSeconds = 2f;
    [Tooltip("게임오버·목표 달성 때 환경음이 사라지는 시간(초)입니다. 게임오버 연출 소리가 묻히지 않게 합니다. 실제 시간 기준입니다.")]
    [SerializeField, Min(0f)] private float fadeOutSeconds = 0.4f;

    private float level;

    // 게임오버 연출 검증에서 현재 배율을 확인할 때 사용합니다.
    public float Level => level;

    private void Start()
    {
        foreach (var layer in layers)
        {
            if (layer == null || layer.source == null) continue;
            // 음원 교체는 GameAudio.asset의 공용 목록을 따르고, AudioSource에 직접 지정한 클립이 있으면 그것을 우선합니다.
            var clip = SoundManager.ResolveClip(layer.id, layer.source.clip);
            if (clip == null) continue;
            layer.baseVolume = layer.source.volume;
            layer.source.clip = clip;
            layer.source.loop = true;
            layer.source.volume = 0f;
            if (layer.randomStart) layer.source.time = UnityEngine.Random.Range(0f, clip.length * 0.9f);
            layer.source.Play();
        }
        level = 0f;
    }

    private void Update()
    {
        bool silenced = miniGameManager != null && (miniGameManager.IsGameOver || miniGameManager.IsGameFinished);
        // 게임오버는 timeScale 0이므로 실제 시간으로 페이드합니다.
        float seconds = silenced ? fadeOutSeconds : fadeInSeconds;
        float step = seconds > 0f ? Time.unscaledDeltaTime / seconds : 1f;
        level = Mathf.MoveTowards(level, silenced ? 0f : 1f, step);
        foreach (var layer in layers)
            if (layer != null && layer.source != null) layer.source.volume = layer.baseVolume * level;
    }

    private void OnDestroy()
    {
        // 씬 언로드·Retry 때 남은 재생과 변경한 음량을 원래 기준값으로 돌립니다.
        foreach (var layer in layers)
        {
            if (layer == null || layer.source == null) continue;
            layer.source.Stop();
            if (layer.baseVolume > 0f) layer.source.volume = layer.baseVolume;
        }
    }
}
