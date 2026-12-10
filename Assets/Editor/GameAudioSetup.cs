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
        // 기존 공용 목록에도 새 문 음원만 추가하고, 이미 지정한 교체 클립과 그룹 밸런스는 유지합니다.
        AddClip(library, SoundId.DoorOpen, "방문 열림", "Door_Open", SoundBus.MainEvent, "DoorMovementAudio에서 지정한 방문 이벤트의 실제 문 열림 신호에 맞춰 재생합니다.");
        AddClip(library, SoundId.DoorClose, "방문 닫힘", "Door_Close", SoundBus.MainEvent, "DoorMovementAudio에서 지정한 방문 이벤트의 실제 문 닫힘 신호에 맞춰 재생합니다.");
        AddClip(library, SoundId.UIClick, "로비 버튼 클릭", "Click_8bit", SoundBus.UI, "TitleScreen의 클릭 가능한 텍스트 버튼에서 재생합니다. 실제 소리가 있는 앞부분을 재생하며 초기화·Esc에는 소리를 내지 않습니다.");
        // 개별 미니게임에는 재생 코드를 복제하지 않고 메인 매니저가 결과 화면과 함께 관리합니다.
        AddClip(library, SoundId.MiniGameClear, "미니게임 클리어", "Clear_8bit", SoundBus.MiniGame, "모든 미니게임 성공 시 한 번 재생합니다. MiniGameManager가 재생 완료까지 PASS를 유지하며 마지막 클리어에도 적용합니다.");
        // BGM도 공용 목록에서 교체하되, 게임별 선택과 낮은 음량은 전용 컨트롤러에서 관리합니다.
        AddBgmClip(library, SoundId.MiniGameBgmPlayful, "BGM: Playful", "Minigame_Bgm_Playful.wav");
        AddBgmClip(library, SoundId.MiniGameBgmTension, "BGM: Tension", "Minigame_Bgm_Tension.wav");
        // 02는 긴 후행 무음을 제거한 WAV를 사용합니다. 기존 에셋 GUID는 유지합니다.
        AddBgmClip(library, SoundId.MiniGameBgm02, "BGM: 02", "Minigame_Bgm02.wav");
        AddBgmClip(library, SoundId.MiniGameBgmDanceDrive, "BGM: Dance Drive", "Minigame_Bgm_DanceDrive.wav");
        AddBgmClip(library, SoundId.MiniGameBgmBubbleCircuit, "BGM: Bubble Circuit", "Minigame_Bgm_BubbleCircuit.wav");
        AddBgmClip(library, SoundId.MiniGameBgmNeonSwitch, "BGM: Neon Switch", "Minigame_Bgm_NeonSwitch.wav");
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
            else if (source.GetComponent<MainGameEventBase>() != null || source.GetComponent<DoorMovementAudio>() != null) mapping.Add(source, SoundBus.MainEvent);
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
        // 재설정을 반복해도 사용자가 교체한 동일 ID의 음원을 덮어쓰지 않습니다. 효과음은 Audio 아래의 공용 폴더에서 찾습니다.
        if (library.sounds.Exists(entry => entry != null && entry.id == id)) return;
        var clip = file != null ? AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SoundEffect/" + file + ".mp3") : null;
        library.sounds.Add(new SoundLibrary.SoundEntry { id = id, name = name, clip = clip, legacyDefaultClip = clip, defaultCategory = category, usage = usage });
    }

    [MenuItem("Tools/Audio/Configure Door Movement Audio")]
    private static void ConfigureDoorMenu() => Debug.Log(ConfigureDoorMovementAudio());

    [MenuItem("Tools/Audio/Configure Lobby Click Audio")]
    private static void ConfigureLobbyMenu() => Debug.Log(ConfigureLobbyClickAudio());

    [MenuItem("Tools/Audio/Configure MiniGame Clear Audio")]
    private static void ConfigureMiniGameClearMenu() => Debug.Log(ConfigureMiniGameClearAudio());

    // 기존 효과음과 사용자가 교체한 BGM을 덮어쓰지 않고 미등록 곡만 보충합니다.
    private static void AddBgmClip(SoundLibrary library, SoundId id, string name, string file)
    {
        if (library.sounds.Exists(entry => entry != null && entry.id == id)) return;
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/MiniGameBgm/" + file);
        library.sounds.Add(new SoundLibrary.SoundEntry { id = id, name = name, clip = clip, legacyDefaultClip = clip,
            defaultCategory = SoundBus.MiniGame, usage = "미니게임 Playing 상태에서 낮게 반복합니다. 곡 배정과 음량은 MiniGameBgmController에서 조절합니다." });
    }

    [MenuItem("Tools/Audio/Configure MiniGame BGM")]
    private static void ConfigureBgmMenu() => Debug.Log(ConfigureMiniGameBgm());

    // 새 씬을 구성할 때의 기본 배정입니다. 기존 씬의 사용자 배정은 Configure 호출로 덮어쓰지 않습니다.
    public static MiniGameBgmController.Track GetDefaultMiniGameBgmTrack(int index)
    {
        switch (index)
        {
            case 3: case 15: case 17: return MiniGameBgmController.Track.BubbleCircuit;
            case 4: case 6: case 16: return MiniGameBgmController.Track.NeonSwitch;
            case 8: case 13: return MiniGameBgmController.Track.DanceDrive;
            case 7: case 12: return MiniGameBgmController.Track.Tension;
            case 2: case 9: case 10: case 11: case 18: return MiniGameBgmController.Track.Bgm02;
            case 1: case 5: case 14: return MiniGameBgmController.Track.Playful;
            default: return MiniGameBgmController.Track.None;
        }
    }

    // 씬을 재구성하지 않고 매니저 아래의 소스 하나와 연결만 추가합니다. 재실행해도 기존 배정·음량을 보존합니다.
    public static string ConfigureMiniGameBgm()
    {
        if (Application.isPlaying) throw new InvalidOperationException("편집 모드에서만 BGM을 연결합니다.");
        var manager = UnityEngine.Object.FindFirstObjectByType<MiniGameManager>();
        if (manager == null || manager.gameObject.scene.name != "MainGame") return "MainGame의 MiniGameManager를 찾을 수 없습니다.";
        ConfigureOpenScene();
        var child = manager.transform.Find("MiniGameBgmAudio");
        if (child == null)
        {
            var go = new GameObject("MiniGameBgmAudio");
            Undo.RegisterCreatedObjectUndo(go, "Create minigame BGM");
            go.transform.SetParent(manager.transform, false);
            child = go.transform;
        }
        var controller = child.GetComponent<MiniGameBgmController>();
        bool created = controller == null;
        if (created) controller = Undo.AddComponent<MiniGameBgmController>(child.gameObject);
        var source = child.GetComponent<AudioSource>();
        if (created)
        {
            source.playOnAwake = false; source.loop = true; source.spatialBlend = 0f;
            // 새로 배치하는 BGM도 컨트롤러의 기본 음량과 맞추며, 기존 소스의 사용자 설정은 유지합니다.
            source.priority = 200; source.volume = 0.096f;
        }
        ConfigureSource(source, SoundBus.MiniGame);
        var setup = new SerializedObject(controller);
        setup.FindProperty("eventDirector").objectReferenceValue = UnityEngine.Object.FindFirstObjectByType<MainGameEventDirector>();
        var assignments = setup.FindProperty("assignments");
        for (int index = 1; index <= 18; index++)
        {
            string scene = $"MiniGame{index:00}";
            bool exists = false;
            for (int i = 0; i < assignments.arraySize; i++)
                if (assignments.GetArrayElementAtIndex(i).FindPropertyRelative("sceneName").stringValue == scene) exists = true;
            if (exists) continue;
            int slot = assignments.arraySize; assignments.arraySize++;
            var item = assignments.GetArrayElementAtIndex(slot);
            item.FindPropertyRelative("sceneName").stringValue = scene;
            item.FindPropertyRelative("track").enumValueIndex = (int)GetDefaultMiniGameBgmTrack(index);
            item.FindPropertyRelative("volumeMultiplier").floatValue = 1f;
        }
        setup.ApplyModifiedProperties();
        var managerSetup = new SerializedObject(manager);
        managerSetup.FindProperty("miniGameBgm").objectReferenceValue = controller;
        managerSetup.ApplyModifiedProperties();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
        return "미니게임 18개의 BGM 배정과 낮은 음량을 연결했습니다. MiniGameBgmAudio Inspector에서 조절합니다.";
    }

    // 매니저와 수명을 공유하는 전용 소스만 추가합니다. 반복 실행 시 기존 음량·pitch와 UI는 건드리지 않습니다.
    public static string ConfigureMiniGameClearAudio()
    {
        if (Application.isPlaying) throw new InvalidOperationException("편집 모드에서만 클리어 소리를 연결합니다.");
        var manager = UnityEngine.Object.FindFirstObjectByType<MiniGameManager>();
        if (manager == null || manager.gameObject.scene.name != "MainGame") return "MainGame의 MiniGameManager를 찾을 수 없습니다.";
        ConfigureOpenScene();
        var child = manager.transform.Find("MiniGameClearAudio");
        if (child == null)
        {
            var go = new GameObject("MiniGameClearAudio");
            Undo.RegisterCreatedObjectUndo(go, "Create minigame clear audio");
            go.transform.SetParent(manager.transform, false);
            child = go.transform;
        }
        var source = child.GetComponent<AudioSource>();
        if (source == null)
        {
            source = Undo.AddComponent<AudioSource>(child.gameObject);
            source.playOnAwake = false; source.loop = false; source.spatialBlend = 0f; source.volume = 0.7f;
        }
        ConfigureSource(source, SoundBus.MiniGame);
        var serialized = new SerializedObject(manager);
        serialized.FindProperty("miniGameClearSource").objectReferenceValue = source;
        serialized.ApplyModifiedProperties();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
        return "MiniGameClearAudio를 MiniGame 그룹에 연결했습니다. 클리어음을 끝까지 재생한 뒤 다음 게임으로 전환합니다.";
    }

    // 기존 UI 배치·색·글자를 유지하면서 패널 바깥의 전용 소스와 닫기 버튼 연결만 보충합니다.
    public static string ConfigureLobbyClickAudio(TitleScreen screen = null)
    {
        if (Application.isPlaying) throw new InvalidOperationException("편집 모드에서만 로비 소리를 연결합니다.");
        if (screen == null) screen = UnityEngine.Object.FindFirstObjectByType<TitleScreen>();
        if (screen == null || screen.gameObject.scene.name != "Lobby") return "Lobby의 TitleScreen을 찾을 수 없습니다.";
        ConfigureOpenScene();
        var child = screen.transform.Find("ButtonClickAudio");
        if (child == null)
        {
            var go = new GameObject("ButtonClickAudio");
            Undo.RegisterCreatedObjectUndo(go, "Create lobby click audio");
            go.transform.SetParent(screen.transform, false);
            child = go.transform;
        }
        var source = child.GetComponent<AudioSource>();
        if (source == null)
        {
            source = Undo.AddComponent<AudioSource>(child.gameObject);
            source.playOnAwake = false; source.loop = false; source.spatialBlend = 0f; source.volume = 0.7f;
        }
        ConfigureSource(source, SoundBus.UI);
        var serialized = new SerializedObject(screen);
        serialized.FindProperty("buttonClickSource").objectReferenceValue = source;
        serialized.ApplyModifiedProperties();
        foreach (var button in screen.GetComponentsInChildren<UnityEngine.UI.Button>(true))
        {
            for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                if (button.onClick.GetPersistentTarget(i) == screen && button.onClick.GetPersistentMethodName(i) == nameof(TitleScreen.CloseAllPanels))
                {
                    Undo.RecordObject(button, "Connect lobby close click");
                    UnityEditor.Events.UnityEventTools.RegisterPersistentListener(button.onClick, i, screen.ClosePanelsFromButton);
                    EditorUtility.SetDirty(button);
                }
        }
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(screen.gameObject.scene);
        return "Lobby 클릭음을 UI 그룹에 연결했습니다. 씬을 저장해 주세요.";
    }

    // 씬에 전용 3D 소스 하나만 배치합니다. 재실행할 때는 기존 위치·음량·이벤트별 세부 설정을 보존합니다.
    public static string ConfigureDoorMovementAudio()
    {
        if (Application.isPlaying) throw new InvalidOperationException("편집 모드에서만 문 소리를 배치합니다.");
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (scene.name != "MainGame") return "MainGame 씬을 열어 주세요.";
        var door = UnityEngine.Object.FindFirstObjectByType<DoorController>();
        var root = GameObject.Find("MainGameEvents");
        if (door == null || root == null) return "Door_7과 MainGameEvents를 찾을 수 없습니다.";
        ConfigureOpenScene();
        var child = root.transform.Find("DoorMovementAudio");
        bool created = child == null;
        if (created)
        {
            var go = new GameObject("DoorMovementAudio");
            Undo.RegisterCreatedObjectUndo(go, "Create door audio");
            go.transform.SetParent(root.transform, false);
            var renderer = door.GetComponentInChildren<Renderer>();
            go.transform.position = renderer != null ? renderer.bounds.center : door.transform.position;
            child = go.transform;
        }
        var component = child.GetComponent<DoorMovementAudio>();
        if (component == null) component = Undo.AddComponent<DoorMovementAudio>(child.gameObject);
        var source = child.GetComponent<AudioSource>();
        if (created)
        {
            source.playOnAwake = false; source.loop = false; source.volume = 1f; source.spatialBlend = 1f;
            source.dopplerLevel = 0f; source.minDistance = 4f; source.maxDistance = 15f;
        }
        ConfigureSource(source, SoundBus.MainEvent);
        var serialized = new SerializedObject(component);
        serialized.FindProperty("door").objectReferenceValue = door;
        serialized.FindProperty("miniGameManager").objectReferenceValue = UnityEngine.Object.FindFirstObjectByType<MiniGameManager>();
        var entries = serialized.FindProperty("events");
        foreach (var eventType in new[] { typeof(MotherDoorVisitEvent), typeof(MotherDoorRushEvent), typeof(MotherClosetVisitEvent), typeof(MotherComputerVisitEvent), typeof(MotherCeilingVisitEvent) })
        {
            var behaviour = UnityEngine.Object.FindFirstObjectByType(eventType) as MainGameEventBase;
            if (behaviour == null) throw new InvalidOperationException(eventType.Name + " 이벤트가 없습니다.");
            bool exists = false;
            for (int i = 0; i < entries.arraySize; i++)
                if (entries.GetArrayElementAtIndex(i).FindPropertyRelative("eventBehaviour").objectReferenceValue == behaviour) exists = true;
            if (exists) continue;
            int index = entries.arraySize++;
            var entry = entries.GetArrayElementAtIndex(index);
            entry.FindPropertyRelative("eventBehaviour").objectReferenceValue = behaviour;
            foreach (string cue in new[] { "opening", "closing" })
            {
                var settings = entry.FindPropertyRelative(cue);
                settings.FindPropertyRelative("volume").floatValue = 1f;
                settings.FindPropertyRelative("moment").enumValueIndex = 0;
                settings.FindPropertyRelative("delaySeconds").floatValue = 0f;
            }
        }
        serialized.ApplyModifiedProperties();
        EditorUtility.SetDirty(source);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        return "지정한 방문 이벤트 5종의 개폐음을 연결했습니다. MainGameEvents/DoorMovementAudio에서 음량과 기준·지연을 조절하고 씬을 저장해 주세요.";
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
