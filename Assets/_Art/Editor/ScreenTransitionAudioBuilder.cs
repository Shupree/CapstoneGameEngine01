using System;
using UnityEditor;
using UnityEngine;

// Tools > Art > Place Screen Transition Audio: 열린 MainGame에 화면 전환 소리 MainGameEvents/ScreenTransitionAudio를 만들고 GameAudio.asset에 음원 항목을 보충합니다.
// 다시 실행하면 이 도구가 만든 ScreenTransitionAudio만 지우고 새로 만듭니다. 씬은 저장하지 않습니다.
// 이미 GameAudio.asset에 있는 같은 ID 항목의 Clip(사용자 교체)은 덮어쓰지 않습니다.
public static class ScreenTransitionAudioBuilder
{
    private const string LibraryPath = "Assets/Resources/Audio/GameAudio.asset";

    [MenuItem("Tools/Art/Place Screen Transition Audio")]
    private static void PlaceMenu() => Debug.Log(Place());

    public static string Place()
    {
        if (Application.isPlaying) throw new InvalidOperationException("편집 모드에서만 배치합니다.");
        var events = GameObject.Find("MainGameEvents");
        T Find<T>() where T : UnityEngine.Object => UnityEngine.Object.FindFirstObjectByType<T>(FindObjectsInactive.Include);
        var manager = Find<MiniGameManager>();
        if (events == null || manager == null) throw new InvalidOperationException("MainGame 씬(MainGameEvents·MiniGameManager)을 열어 주세요.");

        AddEntry(SoundId.TransitionDayClock, "화면 전환: 일차 시계", "Transition_DayClock.mp3", SoundBus.UI, "일차 문구가 보일 때 재생하고 페이드에 맞춰 줄입니다.");
        AddEntry(SoundId.GameOverStinger, "화면 전환: 게임오버 스팅어", "Transition_GameOverStinger.mp3", SoundBus.GameOver, "게임오버 연출이 끝나 Retry 화면이 드러날 때 한 번 재생합니다.");

        var old = events.transform.Find("ScreenTransitionAudio");
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        var root = new GameObject("ScreenTransitionAudio");
        Undo.RegisterCreatedObjectUndo(root, "Place Screen Transition Audio");
        root.transform.SetParent(events.transform, false);
        var audio = root.AddComponent<ScreenTransitionAudio>();

        var so = new SerializedObject(audio);
        so.FindProperty("miniGameManager").objectReferenceValue = manager;
        so.FindProperty("dayTransition").objectReferenceValue = Find<MainGameDayTransition>();
        so.FindProperty("jumpscare").objectReferenceValue = Find<MotherJumpscare>();
        so.FindProperty("livesDepletedScene").objectReferenceValue = Find<MotherLivesDepletedScene>();
        so.FindProperty("fallAsleepScene").objectReferenceValue = Find<FallAsleepScene>();
        so.FindProperty("dayClockSource").objectReferenceValue = CreateSource(root.transform, "DayClock", 0.6f, SoundBus.UI);
        so.FindProperty("stingerSource").objectReferenceValue = CreateSource(root.transform, "GameOverStinger", 0.7f, SoundBus.GameOver);
        so.ApplyModifiedPropertiesWithoutUndo();
        return "ScreenTransitionAudio(일차 시계·게임오버 스팅어)를 배치했습니다. 씬을 저장해 주세요.";
    }

    // 화면 소리라 2D로 재생합니다. 클립은 비워 두고 실행 시 공용 목록에서 받습니다.
    private static AudioSource CreateSource(Transform parent, string name, float volume, SoundBus bus)
    {
        var child = new GameObject(name);
        child.transform.SetParent(parent, false);
        var source = child.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.volume = volume;
        source.spatialBlend = 0f;
        GameAudioSetup.ConfigureSource(source, bus);
        return source;
    }

    private static void AddEntry(SoundId id, string name, string file, SoundBus bus, string usage)
    {
        var library = AssetDatabase.LoadAssetAtPath<SoundLibrary>(LibraryPath);
        if (library == null) throw new InvalidOperationException(LibraryPath + "가 없습니다.");
        if (library.sounds.Exists(entry => entry != null && entry.id == id)) return;
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SoundEffect/" + file);
        if (clip == null) throw new InvalidOperationException("음원이 없습니다: " + file);
        library.sounds.Add(new SoundLibrary.SoundEntry
        {
            id = id, name = name, clip = clip, legacyDefaultClip = clip, defaultCategory = bus, usage = usage
        });
        EditorUtility.SetDirty(library);
        AssetDatabase.SaveAssetIfDirty(library);
    }
}
