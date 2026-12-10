using System;
using UnityEditor;
using UnityEngine;

// Tools > Art > Place Lobby Music: 열린 Lobby의 TitleCanvas 아래에 로비 배경음 LobbyMusic을 만들고 GameAudio.asset에 음원 항목을 보충합니다.
// 다시 실행하면 이 도구가 만든 LobbyMusic만 지우고 새로 만듭니다. 메뉴 실행 시 씬은 저장하지 않습니다.
// TitleScreenBuilder가 TitleCanvas를 다시 만들 때도 이 도구를 호출해 배경음이 빠지지 않게 합니다.
// 이미 GameAudio.asset에 있는 같은 ID 항목의 Clip(사용자 교체)은 덮어쓰지 않습니다.
public static class LobbyMusicBuilder
{
    private const string LibraryPath = "Assets/Resources/Audio/GameAudio.asset";

    [MenuItem("Tools/Art/Place Lobby Music")]
    private static void PlaceMenu() => Debug.Log(Place());

    public static string Place(TitleScreen screen = null)
    {
        if (Application.isPlaying) throw new InvalidOperationException("편집 모드에서만 배치합니다.");
        if (screen == null) screen = UnityEngine.Object.FindFirstObjectByType<TitleScreen>(FindObjectsInactive.Include);
        if (screen == null || screen.gameObject.scene.name != "Lobby") return "Lobby의 TitleScreen을 찾을 수 없습니다.";

        AddEntry(SoundId.LobbyDrone, "로비: 어두운 드론", "Lobby_DarkDrone.wav", "로비가 열려 있는 동안 계속 반복하고, 시작 페이드에 맞춰 줄입니다.");
        AddEntry(SoundId.LobbyMusicBox, "로비: 오르골", "Lobby_MusicBox.mp3", "로비에서 한 곡씩 간격을 두고 반복하고, 시작 페이드에 맞춰 줄입니다.");

        var old = screen.transform.Find("LobbyMusic");
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        var root = new GameObject("LobbyMusic");
        Undo.RegisterCreatedObjectUndo(root, "Place Lobby Music");
        root.transform.SetParent(screen.transform, false);
        var music = root.AddComponent<LobbyMusic>();

        // 시작 페이드는 TitleScreen이 이미 참조하는 CanvasGroup을 그대로 읽습니다.
        var fade = new SerializedObject(screen).FindProperty("fadeOverlay").objectReferenceValue;
        var so = new SerializedObject(music);
        so.FindProperty("fadeOverlay").objectReferenceValue = fade;
        so.FindProperty("droneSource").objectReferenceValue = CreateSource(root.transform, "DarkDrone", 0.5f, true);
        so.FindProperty("musicBoxSource").objectReferenceValue = CreateSource(root.transform, "MusicBox", 0.35f, false);
        so.ApplyModifiedPropertiesWithoutUndo();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(screen.gameObject.scene);
        return "LobbyMusic(드론·오르골)을 배치했습니다" + (fade == null ? "(시작 페이드 참조 없음)" : "") + ". 씬을 저장해 주세요.";
    }

    // 배경음이라 2D로 재생합니다. 클립은 비워 두고 실행 시 공용 목록에서 받습니다.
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
