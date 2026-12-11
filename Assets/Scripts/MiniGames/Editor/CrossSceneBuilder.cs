using System;
using System.IO;
using System.Linq;
using GE.MiniGames.Cross;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace GE.MiniGames.Editor
{
    // MiniGame05의 최초 제작만 담당합니다. 기존 씬, 공용 폰트, 빌드 목록, 메인 게임 목록은 변경하지 않습니다.
    public static class CrossSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/MiniGame05.unity";
        private const string ArtPath = "Assets/MiniGames/Cross";
        private static readonly Color Ink = new Color32(51, 65, 85, 255);
        private static readonly Color Paper = new Color32(248, 250, 252, 255);
        private static readonly Color Teal = new Color32(13, 148, 136, 255);

        [MenuItem("Tools/Mini Games/05 Cross the Street/Open or Create Scene")]
        public static void OpenOrCreate()
        { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Build(); }

        public static void Build()
        {
            // 재실행은 열기만 합니다. 이후 팀원이 Inspector에서 편집한 씬을 덮어쓰지 않습니다.
            if (File.Exists(ScenePath)) { EditorSceneManager.OpenScene(ScenePath); return; }
            Directory.CreateDirectory(ArtPath); AssetDatabase.Refresh();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var owner = new GameObject("MiniGame05 - Cross the Street");
            var game = owner.AddComponent<CrossGame>();
            var font = CreateFont(game.StartInstructions);

            // 기존 미니게임처럼 독립 카메라와 ScreenSpaceCamera 캔버스를 사용하여 Additive 뷰포트에 대응합니다.
            var cameraRoot = new GameObject("Cross Camera", typeof(Camera));
            cameraRoot.transform.SetParent(owner.transform, false);
            var camera = cameraRoot.GetComponent<Camera>();
            camera.transform.position = new Vector3(0, 0, -10);
            camera.orthographic = true; camera.orthographicSize = 8;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Paper;
            camera.cullingMask = 1 << 5; camera.depth = 1;
            camera.allowHDR = camera.allowMSAA = false;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            var canvasRoot = Rect("Cross Canvas", owner.transform, Vector2.zero, Vector2.zero);
            var canvas = canvasRoot.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera;
            canvas.planeDistance = 10; canvas.sortingOrder = 1;
            var scaler = canvasRoot.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(960, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var safe = Rect("Safe frame", canvasRoot, Vector2.zero, new Vector2(960, 720));
            var area = Rect("Game area", safe, Vector2.zero, safe.sizeDelta);
            var field = Panel("Playfield 100 x 75", area, Vector2.zero,
                new Vector2(CrossModel.Width, CrossModel.ViewportHeight), Color.white).rectTransform;
            field.gameObject.AddComponent<RectMask2D>();
            var screen = owner.AddComponent<MiniGameScreenUI>();
            screen.game = game; screen.surface = canvasRoot; screen.playArea = area; screen.field = field;
            screen.usePixelField = true;
            BuildCourse(game, field);

            var overlay = Panel("Common state overlay", safe, Vector2.zero, new Vector2(500, 600), new Color(.886f, .91f, .94f, .96f));
            var title = Label("State title", overlay.transform, font, "길 건너기", new Vector2(0, 130), new Vector2(460, 70), 36, Ink);
            var body = Label("State instructions", overlay.transform, font, game.StartInstructions, new Vector2(0, 5), new Vector2(470, 150), 20, Ink);
            var prompt = Label("State prompt", overlay.transform, font, "R로 시작", new Vector2(0, -140), new Vector2(470, 50), 21, Teal);
            var commonUI = owner.AddComponent<MiniGameTestUI>();
            commonUI.Configure(game, overlay.gameObject, title, body, prompt, game.StartInstructions);
            var fields = new SerializedObject(commonUI);
            fields.FindProperty("gameTitle").stringValue = "길 건너기";
            fields.FindProperty("progressLabel").stringValue = "이동한 칸";
            fields.ApplyModifiedPropertiesWithoutUndo();
            game.ResetGame(); game.GetComponent<CrossView>().Refresh();
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("CROSS_SCENE_BUILT " + ScenePath);
        }

        // 한글은 전용 정적 폰트에 미리 구워 런타임 또는 임포트가 다른 게임의 동적 폰트를 변경하지 않게 합니다.
        // 씬을 다시 생성할 때도 원화에 맞춘 안내와 결과 글자를 포함합니다.
        private static TMP_FontAsset CreateFont(string instructions)
        {
            string path = ArtPath + "/CrossUI SDF.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (existing != null) return existing;
            var source = AssetDatabase.LoadAssetAtPath<Font>("Assets/TextMesh Pro/Resources/SpoqaHanSansNeo-Regular.ttf");
            var font = TMP_FontAsset.CreateFontAsset(source, 64, 6, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, false);
            string chars = new string(Enumerable.Range(32, 95).Select(x => (char)x).ToArray()) + instructions +
                "길 건너기 전진 이동 개 차선 통과 성공! 달팽이를 피해 목적지에 도착했습니다! 달팽이에 부딪혔습니다. 다시 도전하세요." +
                "로 시작 대기 중 일시정지 으로 재개 현재 위치와 진행도는 유지됩니다 다시 도전! 를 놓고 다시 눌러 재시도 진행 대기 중";
            chars = new string(chars.Where(c => !char.IsControl(c)).Distinct().ToArray());
            if (!font.TryAddCharacters(chars, out string missing)) throw new InvalidOperationException("Missing glyphs: " + missing);
            font.atlasPopulationMode = AtlasPopulationMode.Static;
            AssetDatabase.CreateAsset(font, path);
            foreach (var texture in font.atlasTextures) AssetDatabase.AddObjectToAsset(texture, font);
            AssetDatabase.AddObjectToAsset(font.material, font);
            AssetDatabase.SaveAssetIfDirty(font);
            return font;
        }

        // 모델의 안전 행 규칙으로 배경을 배치하므로 휴식 가능한 위치와 어두운 풀숲이 항상 일치합니다.
        public static void BuildCourse(CrossGame game, RectTransform field)
        {
            const string folder = "Assets/_Art/Sprites/05_crosstheroad/05_";
            Sprite Load(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(folder + name + ".png");
            var safeGrass = Load("background_1_1");
            var grass = Load("background_1_2");
            var course = Rect("Scrolling course", field, Vector2.zero, new Vector2(CrossModel.Width, CrossModel.Height));
            for (int row = 0; row < CrossModel.Rows; row++)
            {
                bool safe = CrossModel.IsSafeRow(row);
                var sprite = safe ? safeGrass : grass;
                float centerY = CrossModel.Height * .5f - (row + .5f) * CrossModel.LaneHeight;
                var lane = Panel((safe ? "Safe grass " : "Grass ") + row, course, new Vector2(0, centerY), sprite.rect.size, Color.white);
                lane.sprite = sprite;
            }
            var variants = Enumerable.Range(1, 5).Select(i => Load("obstacle_" + i)).ToArray();
            // 차선당 최대 두 마리까지 배치합니다. 모든 자세와 색상에 원본 크기를 그대로 적용합니다.
            int capacity = Enumerable.Range(0, CrossModel.Rows).Count(row => !CrossModel.IsSafeRow(row)) * 2;
            var cars = new Image[capacity];
            for (int i = 0; i < cars.Length; i++)
            {
                var sprite = variants[i % variants.Length];
                cars[i] = Panel("Snail " + (i + 1), course, Vector2.zero, sprite.rect.size, Color.white);
                cars[i].sprite = sprite;
            }
            var character = Load("player");
            var player = Panel("Player", course, Vector2.zero, character.rect.size, Color.white);
            player.sprite = character;
            var view = game.GetComponent<CrossView>();
            if (view == null) view = game.gameObject.AddComponent<CrossView>();
            view.Configure(game, course, player, cars, variants);
        }

        // 모든 UI는 같은 중앙 기준 좌표와 UI 레이어를 사용하며 입력은 공통 키보드 경로만 사용합니다.
        private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.gameObject.layer = 5; rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.anchoredPosition = position; rect.sizeDelta = size; return rect;
        }
        private static Image Panel(string name, Transform parent, Vector2 position, Vector2 size, Color color)
        {
            var image = Rect(name, parent, position, size).gameObject.AddComponent<Image>();
            image.color = color; image.raycastTarget = false; return image;
        }
        private static TMP_Text Label(string name, Transform parent, TMP_FontAsset font, string text, Vector2 position,
            Vector2 size, float fontSize, Color color, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            var label = Rect(name, parent, position, size).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font; label.text = text; label.fontSize = fontSize; label.color = color;
            label.alignment = alignment; label.raycastTarget = false; return label;
        }
    }
}
