using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GE.Art.Editor
{
    /// <summary>
    /// 미니게임 플레이 화면 밖의 설명·안내 문구를 둥근모(DungGeunMo SDF)로 바꾸는 Editor 전용 도구
    /// (Tools > Art > Apply DungGeunMo Font To Description Text). 씬을 저장합니다.
    ///
    /// 대상
    /// - Lobby: 타이틀·메뉴·설정·크레딧의 모든 텍스트.
    /// - MainGame: DayTransitionCanvas(일차·시계), MiniGamePauseCanvas(정지·게임오버 문구), AllClearCanvas(올클리어).
    ///   개발자 도구(DeveloperToolsCanvas)와 미니게임 화면 위 HUD(목숨 LIFE)는 갈무리 그대로 둡니다.
    /// - MiniGame00: 시작 안내 화면 전체.
    /// - MiniGame01~: 시작 화면의 설명 상자(이름이 "Start hint"인 텍스트)만. 플레이 화면 문구·결과 문구는 갈무리 그대로입니다.
    /// 글꼴과 공유 머티리얼 참조만 바꾸며 크기·색·배치·문구는 건드리지 않습니다. 프리팹 인스턴스에 속한 텍스트는 건너뛰고 보고합니다.
    /// 둥근모에 없는 기호는 대체 폰트(갈무리)로 그려집니다. 새 문구가 네모로 보이면 Bake DungGeunMo Font (Static)을 다시 실행합니다.
    /// </summary>
    public static class DungGeunMoFontApplier
    {
        public const string FontPath = "Assets/MiniGames/Fonts/DungGeunMo/DungGeunMo SDF.asset";
        public const string FamilyName = "DungGeunMo";
        private static readonly string[] MainGameRoots = { "DayTransitionCanvas", "MiniGamePauseCanvas", "AllClearCanvas" };

        [MenuItem("Tools/Art/Apply DungGeunMo Font To Description Text")]
        public static void ApplyFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(Apply());
        }

        public static string Apply()
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (font == null) return "둥근모 폰트 에셋이 없습니다. Tools > Art > Bake DungGeunMo Font (Static)을 먼저 실행하세요.";
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) return "저장 안 된 씬이 있어 중단했습니다: " + SceneManager.GetSceneAt(i).name;

            string previous = SceneManager.GetActiveScene().path;
            var report = new List<string>();
            int total = 0;
            foreach (var entry in EditorBuildSettings.scenes.Where(s => s.enabled && File.Exists(s.path)))
            {
                string name = Path.GetFileNameWithoutExtension(entry.path);
                var scene = EditorSceneManager.OpenScene(entry.path, OpenSceneMode.Single);
                var texts = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<TMP_Text>(true))
                    .Where(text => IsTarget(name, text)).ToArray();
                var changed = new List<string>();
                foreach (var text in texts)
                {
                    if (PrefabUtility.IsPartOfPrefabInstance(text)) { changed.Add($"{text.name}(프리팹 인스턴스라 건너뜀)"); continue; }
                    if (text.font == font) continue;
                    text.font = font;
                    // 이전 폰트의 머티리얼이 남으면 아틀라스가 맞지 않아 글자가 깨지므로 둥근모 기본 머티리얼로 바꿉니다.
                    text.fontSharedMaterial = font.material;
                    EditorUtility.SetDirty(text);
                    changed.Add(text.name);
                    total++;
                }
                if (changed.Count == 0) continue;
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                report.Add($"{name}: {string.Join(", ", changed)}");
            }
            if (!string.IsNullOrEmpty(previous)) EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
            return $"[DungGeunMoFontApplier] 둥근모로 바꾼 텍스트 {total}개\n" + string.Join("\n", report);
        }

        private static bool IsTarget(string sceneName, TMP_Text text)
        {
            if (sceneName == "Lobby" || sceneName == "MiniGame00") return true;
            if (sceneName == "MainGame")
            {
                for (var t = text.transform; t != null; t = t.parent)
                    if (MainGameRoots.Contains(t.name)) return true;
                return false;
            }
            return sceneName.StartsWith("MiniGame") && text.name == "Start hint";
        }
    }
}
