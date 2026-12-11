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
    /// 게임에 등장하는 모든 텍스트(TMP)를 갈무리(Galmuri11) 글꼴로 맞추는 Editor 전용 도구.
    /// 대상: 프로젝트 프리팹(TextMesh Pro 예제 제외)과 Build Settings에 등록된 씬(Lobby·MainGame·MiniGame00~)의 모든 TMP_Text(비활성 포함).
    /// 프리팹 안의 텍스트는 원본 프리팹에서 바꾸고, 씬의 프리팹 인스턴스에는 덮어쓰기(override)를 만들지 않는다.
    /// 이미 갈무리 계열인 폰트(Galmuri11 SDF, 갈무리로 만든 Screen UI SDF·Start UI SDF 등)와 설명 문구용 둥근모(DungGeunMo SDF)는 그대로 둔다.
    /// 글꼴과 공유 머티리얼 참조만 바꾸며 크기·색·배치·문구는 건드리지 않는다.
    /// 새 텍스트를 추가했거나 다른 폰트가 섞였을 때 다시 실행한다. 글자가 네모로 보이면 `Bake Galmuri Font (Static)`을 실행한다.
    /// </summary>
    public static class GalmuriFontApplier
    {
        public const string GalmuriFontPath = "Assets/MiniGames/Fonts/Galmuri/Galmuri11 SDF.asset";
        private const string GalmuriFamily = "Galmuri11";

        [MenuItem("Tools/Art/Apply Galmuri Font To All Text")]
        public static void ApplyFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(Apply());
        }

        public static string Apply()
        {
            var galmuri = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(GalmuriFontPath);
            if (galmuri == null) return "갈무리 폰트를 찾을 수 없습니다: " + GalmuriFontPath;

            // 작업 뒤 원래 열려 있던 씬으로 돌아간다(저장되지 않은 씬은 메뉴에서 먼저 저장 여부를 묻는다).
            string previous = SceneManager.GetActiveScene().path;
            var report = new List<string>();
            int total = 0;

            // 1) 프리팹 원본. 다른 프리팹을 품은 경우 그 안쪽 텍스트는 해당 원본 프리팹 차례에 바꾼다.
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.Contains("/TextMesh Pro/")) continue;
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var texts = root.GetComponentsInChildren<TMP_Text>(true);
                    var changed = Replace(texts.Where(text => !PrefabUtility.IsPartOfPrefabInstance(text)), galmuri);
                    changed.AddRange(RevertFontOverrides(texts));
                    if (changed.Count == 0) continue;
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    total += changed.Count;
                    report.Add($"{Path.GetFileName(path)}: {changed.Count}개 — {string.Join(", ", changed)}");
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }

            // 2) 씬. 프리팹 인스턴스에 속한 텍스트는 위에서 원본을 바꿨으므로 건너뛴다.
            foreach (var entry in EditorBuildSettings.scenes.Where(s => s.enabled && File.Exists(s.path)))
            {
                var scene = EditorSceneManager.OpenScene(entry.path, OpenSceneMode.Single);
                var texts = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<TMP_Text>(true)).ToArray();
                var changed = Replace(texts.Where(text => !PrefabUtility.IsPartOfPrefabInstance(text)), galmuri);
                changed.AddRange(RevertFontOverrides(texts));
                if (changed.Count == 0) continue;
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                total += changed.Count;
                report.Add($"{Path.GetFileNameWithoutExtension(entry.path)}: {changed.Count}개 — {string.Join(", ", changed)}");
            }
            if (!string.IsNullOrEmpty(previous)) EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
            return $"[GalmuriFontApplier] 갈무리로 바꾼 텍스트 {total}개\n" + string.Join("\n", report);
        }

        // 갈무리가 아닌 텍스트의 글꼴·머티리얼을 바꾸고, 바꾼 텍스트 이름(이전 폰트)을 돌려준다.
        private static List<string> Replace(IEnumerable<TMP_Text> texts, TMP_FontAsset galmuri)
        {
            var changed = new List<string>();
            foreach (var text in texts)
            {
                if (IsGalmuri(text.font)) continue;
                changed.Add($"{text.name}({(text.font != null ? text.font.name : "없음")})");
                Undo.RecordObject(text, "Apply Galmuri Font");
                text.font = galmuri;
                // 이전 폰트의 머티리얼이 남으면 아틀라스가 맞지 않아 글자가 깨지므로 갈무리 기본 머티리얼로 바꾼다.
                text.fontSharedMaterial = galmuri.material;
                EditorUtility.SetDirty(text);
            }
            return changed;
        }

        // 프리팹 인스턴스가 원본 폰트를 다른 폰트로 덮어쓰고 있으면 그 덮어쓰기만 되돌려 원본(갈무리)을 따르게 한다.
        private static List<string> RevertFontOverrides(IEnumerable<TMP_Text> texts)
        {
            var changed = new List<string>();
            foreach (var text in texts.Where(t => PrefabUtility.IsPartOfPrefabInstance(t) && !IsGalmuri(t.font)))
            {
                var source = PrefabUtility.GetCorrespondingObjectFromSource(text);
                if (source == null || !IsGalmuri(source.font)) continue;
                var serialized = new SerializedObject(text);
                PrefabUtility.RevertPropertyOverride(serialized.FindProperty("m_fontAsset"), InteractionMode.AutomatedAction);
                PrefabUtility.RevertPropertyOverride(serialized.FindProperty("m_sharedMaterial"), InteractionMode.AutomatedAction);
                changed.Add($"{text.name}(인스턴스 덮어쓰기 해제)");
            }
            return changed;
        }

        // 갈무리 TTF로 만든 폰트 에셋은 모두 같은 글꼴로 본다(미니게임 공용 Screen UI SDF·Start UI SDF 포함).
        // 설명 문구용 둥근모(DungGeunMoFontApplier가 지정)도 의도한 글꼴이므로 갈무리로 되돌리지 않는다.
        private static bool IsGalmuri(TMP_FontAsset font) => font != null &&
            (font.faceInfo.familyName == GalmuriFamily || font.faceInfo.familyName == DungGeunMoFontApplier.FamilyName);
    }
}
