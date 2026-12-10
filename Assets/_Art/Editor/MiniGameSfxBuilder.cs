using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using GE.MiniGames;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > Art > Place MiniGame Sfx Sources: Build Settings의 MiniGame01~ 씬마다 8bit 효과음용 AudioSource를 배치하고 저장합니다.
// - 각 씬의 대표 MiniGameController 아래에 "MiniGameSfx"(2D AudioSource, MiniGame 그룹 SoundSource)를 만들고 컨트롤러의 sfxSource에 연결합니다.
//   MiniGame 그룹이라 MainGame의 Tab 정지·그룹 음량을 따릅니다. 효과음 자체는 GE.MiniGames의 RetroSfx가 실행 중 합성합니다.
// - 이미 있으면 기존 오브젝트를 재사용해 음량 등 Inspector 조절값을 보존하고 연결만 보충합니다. MiniGame00(빈 대기 씬)은 건너뜁니다.
// - 메인 씬·매니저는 건드리지 않으며, 작업이 끝나면 처음 열려 있던 씬을 다시 엽니다.
public static class MiniGameSfxBuilder
{
    private const string ObjectName = "MiniGameSfx";

    [MenuItem("Tools/Art/Place MiniGame Sfx Sources")]
    private static void PlaceMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Debug.Log(PlaceAll());
    }

    public static string PlaceAll()
    {
        if (Application.isPlaying) throw new System.InvalidOperationException("편집 모드에서만 배치합니다.");
        string previous = EditorSceneManager.GetActiveScene().path;
        var report = new List<string>();
        foreach (var buildScene in EditorBuildSettings.scenes)
        {
            string name = Path.GetFileNameWithoutExtension(buildScene.path);
            if (!Regex.IsMatch(name, @"^MiniGame\d\d$") || name == "MiniGame00") continue;
            var scene = EditorSceneManager.OpenScene(buildScene.path, OpenSceneMode.Single);
            var controller = Object.FindFirstObjectByType<MiniGameController>(FindObjectsInactive.Include);
            if (controller == null) { report.Add(name + ": 컨트롤러 없음"); continue; }

            var child = controller.transform.Find(ObjectName);
            bool created = child == null;
            if (created)
            {
                child = new GameObject(ObjectName).transform;
                child.SetParent(controller.transform, false);
            }
            var source = child.GetComponent<AudioSource>();
            if (source == null)
            {
                source = child.gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.spatialBlend = 0f;
                source.volume = 0.26f; // 새로 배치하는 효과음 소스도 실행 중 자동 생성 소스와 같은 기본 음량을 사용합니다.
                source.dopplerLevel = 0f;
            }
            GameAudioSetup.ConfigureSource(source, SoundBus.MiniGame);
            var so = new SerializedObject(controller);
            so.FindProperty("sfxSource").objectReferenceValue = source;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            report.Add(name + (created ? ": 생성" : ": 연결 보충"));
        }
        if (!string.IsNullOrEmpty(previous)) EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
        return "미니게임 효과음 소스 배치: " + string.Join(", ", report);
    }
}
