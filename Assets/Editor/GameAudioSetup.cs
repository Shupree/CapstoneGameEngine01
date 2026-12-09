using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

// 믹서 구조는 Audio Mixer 창에서 작성합니다. 이 도구는 공개 API로 설정 에셋과 기존 소스의 연결만 구성합니다.
public static class GameAudioSetup
{
    public const string LibraryPath = "Assets/Resources/Audio/GameAudio.asset";
    public const string MixerPath = "Assets/Audio/GameAudio.mixer";

    [MenuItem("Tools/Audio/Configure Game Audio")]
    private static void ConfigureMenu() => Debug.Log(ConfigureOpenScene());

    public static string ConfigureOpenScene()
    {
        if (Application.isPlaying) throw new InvalidOperationException("편집 모드에서만 오디오 연결을 저장합니다.");
        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
        if (mixer == null) return "Audio Mixer 창에서 Assets/Audio/GameAudio.mixer를 먼저 만들어 주세요.";
        var library = AssetDatabase.LoadAssetAtPath<SoundLibrary>(LibraryPath);
        var groups = mixer.FindMatchingGroups("");
        foreach (SoundBus bus in Enum.GetValues(typeof(SoundBus)))
        {
            if (Array.Find(groups, group => group.name == bus.ToString()) == null)
                return $"Audio Mixer 창에 {bus} 그룹이 필요합니다.";
            var binding = library != null ? library.FindGroup(bus) : null;
            string parameter = binding != null && !string.IsNullOrEmpty(binding.volumeParameter) ? binding.volumeParameter : VolumeParameter(bus);
            if (!mixer.GetFloat(parameter, out _))
                return $"Audio Mixer 창에서 {bus}의 Volume 노출 항목을 확인해 주세요.";
        }
        EnsureFolder("Assets/Resources"); EnsureFolder("Assets/Resources/Audio");
        if (library == null)
        {
            library = ScriptableObject.CreateInstance<SoundLibrary>();
            AssetDatabase.CreateAsset(library, LibraryPath);
            AddClip(library, SoundId.Footsteps, "발소리", "Step_Walk", SoundBus.MainEvent, "문 방문·돌진·천장·발소리만과 목숨 소진 장면에서 공유합니다. 출력 분류는 사용 소스가 결정합니다.");
            AddClip(library, SoundId.WindowKnock, "창문 노크", "Knock_Window", SoundBus.MainEvent, "창문 등장·빈 창문의 노크입니다.");
            AddClip(library, SoundId.ClosetNoise, "옷장 소리", "Closet_Sound", SoundBus.MainEvent, "옷장 등장·빈 옷장입니다. 작은 소리의 75% 배율은 이벤트에서 유지합니다.");
            AddClip(library, SoundId.ComputerNoise, "컴퓨터 잡음", "Computer_Noise", SoundBus.MainEvent, "컴퓨터 등장·의자 연출의 반복 잡음입니다.");
            AddClip(library, SoundId.HeartbeatFast, "심장 소리", "Heartbeat_Fast", SoundBus.Heartbeat, "Shift 숨김 중 반복하며 안전 시 0.5625 배율은 기존 스크립트가 유지합니다.");
            AddClip(library, SoundId.JumpscareScream, "발각 비명", null, SoundBus.GameOver, "비워 두면 MotherJumpscare의 기존 합성 비명을 사용합니다.");
            AddClip(library, SoundId.JumpscareStatic, "발각 노이즈", null, SoundBus.GameOver, "비워 두면 MotherJumpscare의 기존 합성 노이즈를 사용합니다.");
            AddClip(library, SoundId.LivesDepletedSlam, "게임기 내리치기", null, SoundBus.GameOver, "비워 두면 MotherLivesDepletedScene의 기존 합성을 사용합니다.");
            AddClip(library, SoundId.DoorBang, "게임오버 문 충격", null, SoundBus.GameOver, "비워 두면 MotherLivesDepletedScene의 기존 합성을 사용합니다.");
            AddClip(library, SoundId.SwitchClick, "스위치 클릭", null, SoundBus.GameOver, "비워 두면 MotherLivesDepletedScene의 기존 합성을 사용합니다.");
            AddClip(library, SoundId.LegacyHeartbeatBasic, "미사용: 이전 심장 소리", "Heartbeat_Basic", SoundBus.Heartbeat, "기존 파일 보관용입니다. 현재 재생 경로에 자동 연결하지 않습니다.");
            AddClip(library, SoundId.UnusedWindowOpen, "미사용: 창문 개폐", "Open_Window", SoundBus.MainEvent, "기획에서 제거한 소리입니다. 현재 창문 이벤트에 자동 연결하지 않습니다.");
        }
        library.mixer = mixer;
        // 재실행해도 사용자가 조정한 기본 음량과 노출 파라미터 이름은 보존하고 출력 그룹만 재연결합니다.
        foreach (SoundBus bus in Enum.GetValues(typeof(SoundBus)))
        {
            var binding = library.FindGroup(bus);
            if (binding == null) { binding = new SoundLibrary.GroupBinding { category = bus }; library.groups.Add(binding); }
            binding.group = Array.Find(groups, item => item.name == bus.ToString());
            if (string.IsNullOrEmpty(binding.volumeParameter)) binding.volumeParameter = VolumeParameter(bus);
        }
        EditorUtility.SetDirty(library); AssetDatabase.SaveAssetIfDirty(library);

        var sources = UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var mapping = new Dictionary<AudioSource, SoundBus>();
        foreach (var source in sources)
        {
            if (source.GetComponent<MainGameHeartbeat>() != null) mapping.Add(source, SoundBus.Heartbeat);
            else if (source.GetComponentInParent<MotherJumpscare>(true) != null || source.GetComponentInParent<MotherLivesDepletedScene>(true) != null)
                mapping.Add(source, SoundBus.GameOver);
            else if (source.GetComponent<MainGameEventBase>() != null) mapping.Add(source, SoundBus.MainEvent);
            else if (source.TryGetComponent<SoundSource>(out var configured)) mapping.Add(source, configured.Category);
            else throw new InvalidOperationException($"{source.name}: 소리 용도를 분류할 수 없어 기존 연결을 변경하지 않고 중단합니다.");
        }
        foreach (var item in mapping) ConfigureSource(item.Key, item.Value);
        return $"AudioSource {mapping.Count}개를 연결했습니다. 음량·pitch·loop·거리 감쇠·기존 클립은 유지했습니다. 씬을 저장해 주세요.";
    }

    // 재생성하는 연출도 같은 분류를 사용하고, 메인 이벤트 소스를 복사했어도 게임오버 소리는 전용 그룹에 연결합니다.
    public static void ConfigureSource(AudioSource source, SoundBus category)
    {
        var library = AssetDatabase.LoadAssetAtPath<SoundLibrary>(LibraryPath);
        if (source == null || library == null) return;
        Undo.RecordObject(source, "Route game audio");
        var owner = source.GetComponent<SoundSource>();
        if (owner == null) owner = Undo.AddComponent<SoundSource>(source.gameObject);
        Undo.RecordObject(owner, "Classify game audio");
        owner.SetCategory(category);
        var binding = library.FindGroup(category);
        if (binding == null || binding.group == null) throw new InvalidOperationException(category + " 출력 그룹이 없습니다.");
        source.outputAudioMixerGroup = binding.group;
        EditorUtility.SetDirty(source); EditorUtility.SetDirty(owner);
    }

    private static void AddClip(SoundLibrary library, SoundId id, string name, string file, SoundBus category, string usage)
    {
        var clip = file != null ? AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SoundEffect/" + file + ".mp3") : null;
        library.sounds.Add(new SoundLibrary.SoundEntry { id = id, name = name, clip = clip, legacyDefaultClip = clip, defaultCategory = category, usage = usage });
    }

    // Unity 믹서 창에서 실제로 노출한 이름을 연결합니다. 그룹의 표시 이름과 스크립트 파라미터 이름은 별개입니다.
    private static string VolumeParameter(SoundBus bus)
    {
        switch (bus)
        {
            case SoundBus.GameOver: return "MyExposedParam";
            case SoundBus.MainEvent: return "MyExposedParam 1";
            case SoundBus.Heartbeat: return "MyExposedParam 2";
            case SoundBus.MiniGame: return "MyExposedParam 3";
            default: return "MyExposedParam 4";
        }
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int split = path.LastIndexOf('/');
        EnsureFolder(path.Substring(0, split));
        AssetDatabase.CreateFolder(path.Substring(0, split), path.Substring(split + 1));
    }
}
