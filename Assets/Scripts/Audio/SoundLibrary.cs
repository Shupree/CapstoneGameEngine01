using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

// 음원 교체와 믹서 연결을 한 에셋에서 관리합니다. 각 이벤트의 재생 순서·소리 크기 변화는 이벤트가 소유합니다.
[CreateAssetMenu(menuName = "Audio/게임 사운드 설정", fileName = "GameAudio")]
public sealed class SoundLibrary : ScriptableObject
{
    public const string ResourcePath = "Audio/GameAudio";

    [Serializable] public sealed class GroupBinding
    {
        public SoundBus category;
        public AudioMixerGroup group;
        [Tooltip("그룹별 저장 음량이 없을 때 사용할 선형 배율입니다. 1이면 기존 음량을 유지합니다.")]
        [Range(0f, 1f)] public float defaultVolume = 1f;
        [Tooltip("Audio Mixer 창에서 노출한 그룹 Volume 파라미터 이름입니다.")]
        public string volumeParameter;
    }

    [Serializable] public sealed class SoundEntry
    {
        public string name;
        public SoundId id;
        [Tooltip("음원 목록의 용도 분류입니다. 실제 출력은 사용하는 SoundSource의 Category가 결정합니다.")]
        public SoundBus defaultCategory;
        [Tooltip("기본 음원을 교체합니다. 비어 있는 합성 음원은 기존 연출 스크립트의 합성을 사용합니다.")]
        public AudioClip clip;
        [TextArea] public string usage;
        // 마이그레이션 당시 기본 참조입니다. 개별 이벤트의 별도 클립과 테스트 클립을 구분해 덮어쓰지 않습니다.
        [HideInInspector] public AudioClip legacyDefaultClip;
    }

    public AudioMixer mixer;
    public List<GroupBinding> groups = new List<GroupBinding>();
    public List<SoundEntry> sounds = new List<SoundEntry>();

    public GroupBinding FindGroup(SoundBus category)
    {
        foreach (var entry in groups) if (entry != null && entry.category == category) return entry;
        return null;
    }

    // 기존 기본 참조는 공용 목록을 따르고, 이벤트 Inspector에서 별도로 지정한 클립은 우선합니다.
    // null인 합성 항목은 호출자의 기존 합성 코드로 되돌려 현재 게임오버 소리를 그대로 보존합니다.
    public AudioClip ResolveClip(SoundId id, AudioClip localOverride)
    {
        SoundEntry entry = null;
        foreach (var item in sounds) if (item != null && item.id == id) { entry = item; break; }
        if (entry == null) return localOverride;
        if (localOverride != null && localOverride != entry.legacyDefaultClip) return localOverride;
        return entry.clip != null ? entry.clip : localOverride;
    }
}
