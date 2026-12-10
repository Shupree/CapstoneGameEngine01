using System;
using UnityEditor;
using UnityEngine;

// Tools > Art > Place Room Ambience: 열린 MainGame에 방 환경음 MainGameEvents/RoomAmbience를 만들고 GameAudio.asset에 음원 항목을 보충합니다.
// 다시 실행하면 이 도구가 만든 RoomAmbience만 지우고 새로 만듭니다. 씬은 저장하지 않습니다.
// 이미 GameAudio.asset에 있는 같은 ID 항목의 Clip(사용자 교체)은 덮어쓰지 않습니다.
public static class RoomAmbienceBuilder
{
    private const string LibraryPath = "Assets/Resources/Audio/GameAudio.asset";

    // 각 층의 기본 위치·음량·3D 설정입니다. 위치는 방 기준 월드 좌표이며 씬에서 직접 옮겨도 됩니다.
    private struct Spec
    {
        public SoundId id; public string name, label, file, usage; public Vector3 position;
        public float volume, spatial, minDistance, maxDistance;
    }

    private static readonly Spec[] Specs =
    {
        new Spec { id = SoundId.AmbienceRoomTone, name = "RoomTone", label = "방 공기음", file = "Ambience_RoomTone.wav", position = Vector3.zero,
            volume = 0.25f, spatial = 0f, minDistance = 1f, maxDistance = 10f, usage = "방 공기음(2D 루프). 30초 모노 루프로 앞뒤 페이드를 크로스페이드로 이었습니다." },
        new Spec { id = SoundId.AmbienceCrickets, name = "Crickets", label = "창밖 풀벌레", file = "Ambience_Crickets.mp3", position = new Vector3(-0.61f, 1.4f, -3.1f),
            volume = 0.9f, spatial = 0.85f, minDistance = 1.5f, maxDistance = 12f, usage = "침대 옆 창문 밖 풀벌레(3D 루프)." },
        new Spec { id = SoundId.AmbienceFridge, name = "Fridge", label = "복도 냉장고", file = "Ambience_FridgeHum.mp3", position = new Vector3(2.6f, 0.6f, 5.6f),
            volume = 0.35f, spatial = 1f, minDistance = 1f, maxDistance = 10f, usage = "문 밖 복도의 냉장고 험(3D 루프)." },
        new Spec { id = SoundId.AmbienceClock, name = "Clock", label = "책상 시계", file = "Ambience_ClockTick.wav", position = new Vector3(-0.53f, 1.0f, 2.1f),
            volume = 0.6f, spatial = 1f, minDistance = 1f, maxDistance = 8f, usage = "책상 쪽 시계 초침(3D 루프). 틱 15개 주기로 잘라 반복 간격을 유지했습니다." },
    };

    [MenuItem("Tools/Art/Place Room Ambience")]
    private static void PlaceMenu() => Debug.Log(Place());

    public static string Place()
    {
        if (Application.isPlaying) throw new InvalidOperationException("편집 모드에서만 배치합니다.");
        var events = GameObject.Find("MainGameEvents");
        var manager = UnityEngine.Object.FindFirstObjectByType<MiniGameManager>(FindObjectsInactive.Include);
        if (events == null || manager == null) throw new InvalidOperationException("MainGame 씬(MainGameEvents·MiniGameManager)을 열어 주세요.");

        AddLibraryEntries();

        var old = events.transform.Find("RoomAmbience");
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        var root = new GameObject("RoomAmbience");
        Undo.RegisterCreatedObjectUndo(root, "Place Room Ambience");
        root.transform.SetParent(events.transform, false);
        var ambience = root.AddComponent<MainGameAmbience>();

        var so = new SerializedObject(ambience);
        so.FindProperty("miniGameManager").objectReferenceValue = manager;
        var layers = so.FindProperty("layers");
        layers.arraySize = Specs.Length;
        for (int i = 0; i < Specs.Length; i++)
        {
            var spec = Specs[i];
            var child = new GameObject(spec.name);
            child.transform.SetParent(root.transform, false);
            child.transform.position = spec.position;
            var source = child.AddComponent<AudioSource>();
            // 클립은 비워 두고 실행 시 GameAudio.asset에서 받아, 공용 목록의 교체를 따르게 합니다.
            source.playOnAwake = false;
            source.loop = true;
            source.volume = spec.volume;
            source.spatialBlend = spec.spatial;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = spec.minDistance;
            source.maxDistance = spec.maxDistance;
            source.dopplerLevel = 0f;
            GameAudioSetup.ConfigureSource(source, SoundBus.MainEvent);

            var element = layers.GetArrayElementAtIndex(i);
            element.FindPropertyRelative("id").intValue = (int)spec.id;
            element.FindPropertyRelative("source").objectReferenceValue = source;
            element.FindPropertyRelative("randomStart").boolValue = true;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        return $"RoomAmbience 환경음 {Specs.Length}층을 배치했습니다. 씬을 저장해 주세요.";
    }

    // GameAudio.asset에 환경음 항목이 없을 때만 추가합니다. 사용자가 바꾼 기존 Clip은 그대로 둡니다.
    private static void AddLibraryEntries()
    {
        var library = AssetDatabase.LoadAssetAtPath<SoundLibrary>(LibraryPath);
        if (library == null) throw new InvalidOperationException(LibraryPath + "가 없습니다.");
        foreach (var spec in Specs)
        {
            if (library.sounds.Exists(entry => entry != null && entry.id == spec.id)) continue;
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SoundEffect/" + spec.file);
            if (clip == null) throw new InvalidOperationException("음원이 없습니다: " + spec.file);
            library.sounds.Add(new SoundLibrary.SoundEntry
            {
                id = spec.id, name = "환경음: " + spec.label, clip = clip, legacyDefaultClip = clip,
                defaultCategory = SoundBus.MainEvent, usage = spec.usage
            });
        }
        EditorUtility.SetDirty(library);
        AssetDatabase.SaveAssetIfDirty(library);
    }
}
