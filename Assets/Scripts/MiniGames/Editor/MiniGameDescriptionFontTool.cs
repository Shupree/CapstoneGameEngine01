using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace GE.MiniGames.Editor
{
    // 미니게임 안내와 폰트만 갱신합니다. 모델, 메인 씬, 게임 설정과 기존 폰트 원본은 수정하지 않습니다.
    public static class MiniGameDescriptionFontTool
    {
        private const string FontPath = "Assets/MiniGames/Fonts/Galmuri/Galmuri11 SDF.asset";

        [MenuItem("Tools/Mini Games/Apply Galmuri and Refresh Descriptions")]
        public static void Apply()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (font == null)
            {
                var source = AssetDatabase.LoadAssetAtPath<Font>("Assets/MiniGames/Fonts/Galmuri/Galmuri11.ttf");
                if (source == null) throw new InvalidOperationException("Galmuri11.ttf is missing.");
                font = TMP_FontAsset.CreateFontAsset(source, 48, 5, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
                font.name = "Galmuri11 SDF";
                AssetDatabase.CreateAsset(font, FontPath);
                foreach (var texture in font.atlasTextures) AssetDatabase.AddObjectToAsset(texture, font);
                AssetDatabase.AddObjectToAsset(font.material, font);
            }
            var characters = new HashSet<char>();
            try
            {
                for (int index = 1; index <= 18; index++)
                {
                    var scene = EditorSceneManager.OpenScene($"Assets/Scenes/MiniGame{index:00}.unity");
                    var roots = scene.GetRootGameObjects();
                    var game = roots.SelectMany(r => r.GetComponentsInChildren<MiniGameController>(true)).Single();
                    var labels = roots.SelectMany(r => r.GetComponentsInChildren<TMP_Text>(true)).ToArray();
                    foreach (var label in labels)
                    {
                        label.font = font;
                        label.fontSharedMaterial = font.material;
                        foreach (char c in label.text) if (!char.IsControl(c)) characters.Add(c);
                    }
                    foreach (char c in game.StartInstructions) if (!char.IsControl(c)) characters.Add(c);
                    // 공통 UI와 02·03 전용 View의 직렬화 참조를 사용해 실제 안내 라벨만 바꿉니다.
                    foreach (var component in game.GetComponents<MonoBehaviour>())
                    {
                        var serialized = new SerializedObject(component);
                        var description = serialized.FindProperty("description");
                        if (description == null || !(description.objectReferenceValue is TMP_Text body)) continue;
                        body.text = game.StartInstructions;
                        body.enableAutoSizing = true;
                        body.fontSizeMax = body.fontSize;
                        body.fontSizeMin = body.fontSize * .65f;
                        var instructions = serialized.FindProperty("instructions");
                        if (instructions != null) instructions.stringValue = game.StartInstructions;
                        serialized.ApplyModifiedPropertiesWithoutUndo();
                    }
                    EditorSceneManager.SaveScene(scene);
                }
                // 현재 문구를 미리 생성하되 새 결과 문구도 추가할 수 있도록 동적 한글 원본 연결을 유지합니다.
                // 이미 들어 있는 글자는 다시 추가하지 않습니다. TMP는 추가할 글자가 없는 호출도 false로 반환할 수 있습니다.
                string needed = new string(characters.Where(c => !font.HasCharacter(c)).ToArray());
                if (needed.Length > 0 && !font.TryAddCharacters(needed, out string missing))
                    throw new InvalidOperationException("Galmuri missing characters: " + missing);
                EditorUtility.SetDirty(font);
                AssetDatabase.SaveAssetIfDirty(font);
                Debug.Log("GALMURI_DESCRIPTIONS_UPDATED: 18 scenes, " + characters.Count + " characters.");
            }
            finally
            {
                // 배치 실행은 처음 열린 씬이 없을 수 있으므로 유효한 작업 화면이 있을 때만 복원합니다.
                if (setup.Any(s => s.isLoaded && s.isActive)) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }
    }
}
