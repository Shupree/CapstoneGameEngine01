using System;
using UnityEditor;
using UnityEngine;

// Tools > Art > Place Player Foley: 열린 MainGame에 주인공 동작음 MainGameEvents/PlayerFoley를 만들고 GameAudio.asset에 음원 항목을 보충합니다.
// 다시 실행하면 이 도구가 만든 PlayerFoley만 지우고 새로 만듭니다. 씬은 저장하지 않습니다.
// 이미 GameAudio.asset에 있는 같은 ID 항목의 Clip(사용자 교체)은 덮어쓰지 않습니다.
public static class PlayerFoleyBuilder
{
    private const string LibraryPath = "Assets/Resources/Audio/GameAudio.asset";

    [MenuItem("Tools/Art/Place Player Foley")]
    private static void PlaceMenu() => Debug.Log(Place());

    public static string Place()
    {
        if (Application.isPlaying) throw new InvalidOperationException("편집 모드에서만 배치합니다.");
        var events = GameObject.Find("MainGameEvents");
        var manager = UnityEngine.Object.FindFirstObjectByType<MiniGameManager>(FindObjectsInactive.Include);
        var director = UnityEngine.Object.FindFirstObjectByType<MainGameEventDirector>(FindObjectsInactive.Include);
        if (events == null || manager == null) throw new InvalidOperationException("MainGame 씬(MainGameEvents·MiniGameManager)을 열어 주세요.");

        AddEntry(SoundId.PlayerBlanketLower, "주인공: 이불 바스락(내림)", "Player_BlanketLower.wav", "Shift로 게임기를 내릴 때 한 번 재생합니다.");
        AddEntry(SoundId.PlayerBlanketRaise, "주인공: 이불 바스락(듦)", "Player_BlanketRaise.wav", "Shift를 떼어 게임기를 들 때 한 번 재생합니다.");
        AddEntry(SoundId.PlayerBreathing, "주인공: 숨소리", "Player_BreathingLoop.wav", "숨긴 상태에서 엄마가 와 있을 때(발각 구간)만 반복합니다.");

        var old = events.transform.Find("PlayerFoley");
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        var root = new GameObject("PlayerFoley");
        Undo.RegisterCreatedObjectUndo(root, "Place Player Foley");
        root.transform.SetParent(events.transform, false);
        var foley = root.AddComponent<PlayerFoley>();

        var so = new SerializedObject(foley);
        so.FindProperty("miniGameManager").objectReferenceValue = manager;
        so.FindProperty("eventDirector").objectReferenceValue = director;
        so.FindProperty("rustleSource").objectReferenceValue = CreateSource(root.transform, "BlanketRustle", 0.8f, false);
        so.FindProperty("breathingSource").objectReferenceValue = CreateSource(root.transform, "Breathing", 0.35f, true);
        so.ApplyModifiedPropertiesWithoutUndo();
        return "PlayerFoley 동작음(이불 바스락·숨소리)을 배치했습니다. 씬을 저장해 주세요.";
    }

    // 주인공 자신의 소리라 2D로 재생합니다. 클립은 비워 두고 실행 시 공용 목록에서 받습니다.
    private static AudioSource CreateSource(Transform parent, string name, float volume, bool loop)
    {
        var child = new GameObject(name);
        child.transform.SetParent(parent, false);
        var source = child.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = loop;
        source.volume = volume;
        source.spatialBlend = 0f;
        GameAudioSetup.ConfigureSource(source, SoundBus.MainEvent);
        return source;
    }

    private static void AddEntry(SoundId id, string name, string file, string usage)
    {
        var library = AssetDatabase.LoadAssetAtPath<SoundLibrary>(LibraryPath);
        if (library == null) throw new InvalidOperationException(LibraryPath + "가 없습니다.");
        if (library.sounds.Exists(entry => entry != null && entry.id == id)) return;
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SoundEffect/" + file);
        if (clip == null) throw new InvalidOperationException("음원이 없습니다: " + file);
        library.sounds.Add(new SoundLibrary.SoundEntry
        {
            id = id, name = name, clip = clip, legacyDefaultClip = clip, defaultCategory = SoundBus.MainEvent, usage = usage
        });
        EditorUtility.SetDirty(library);
        AssetDatabase.SaveAssetIfDirty(library);
    }
}
