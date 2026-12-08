using System;
using System.IO;
using System.Linq;
using GE.MiniGames.Snake;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace GE.MiniGames.Editor
{
    public static class SnakeSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/MiniGame01.unity";
        public const string FontPath = "Assets/MiniGames/Art/SnakeUI SDF.asset";
        private const string RootName = "MiniGame01 - Snake";
        private static readonly Color Ink = new Color32(12, 27, 29, 255);
        private static readonly Color Paper = new Color32(232, 242, 218, 255);
        private static readonly Color Mint = new Color32(159, 222, 163, 255);

        [MenuItem("Tools/Mini Games/01 Snake/Open or Create Scene")]
        public static void OpenOrCreate()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
        }

        // Safe to call repeatedly: once built, retain authored Inspector settings and hierarchy.
        public static void Build()
        {
            Scene scene = File.Exists(ScenePath)
                ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var existing = scene.GetRootGameObjects().FirstOrDefault(go => go.name == RootName);
            if (existing != null)
            {
                // 이전에 저장한 10×10 씬은 기존 공통 UI와 입력 연결을 살려 한 번만 갱신합니다.
                var ui = existing.GetComponent<MiniGameScreenUI>();
                if (ui != null && !ui.usePixelField)
                {
                    ConfigurePixelBoard(existing.GetComponent<SnakeGame>(), existing.GetComponent<SnakeView>(), ui);
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene, ScenePath);
                }
                ValidateScene();
                Debug.Log("Snake scene already configured; retained existing content.");
                return;
            }

            TMP_FontAsset font = CreateFont();
            GameObject[] roots = scene.GetRootGameObjects();
            Camera camera = roots.SelectMany(go => go.GetComponentsInChildren<Camera>(true)).FirstOrDefault();
            if (camera == null) camera = new GameObject("MiniGame Camera", typeof(Camera)).GetComponent<Camera>();
            camera.gameObject.SetActive(true);
            camera.transform.position = new Vector3(0, 0, -10);
            camera.transform.rotation = Quaternion.identity;
            camera.orthographic = true;
            camera.orthographicSize = 6;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Ink;
            camera.cullingMask = 1 << 5;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 100f;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            camera.depth = 1;
            camera.tag = "Untagged"; // Do not compete for Camera.main when loaded additively.
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            foreach (var light in roots.SelectMany(go => go.GetComponentsInChildren<Light>(true))) light.enabled = false;

            Canvas canvas = roots.SelectMany(go => go.GetComponentsInChildren<Canvas>(true)).FirstOrDefault();
            if (canvas == null) canvas = new GameObject("UIsRoot", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler)).GetComponent<Canvas>();
            canvas.gameObject.layer = 5;
            canvas.gameObject.SetActive(true);
            foreach (Transform child in canvas.transform) child.gameObject.SetActive(false);
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 10;
            canvas.pixelPerfect = true;
            canvas.sortingOrder = 1;
            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>() ?? canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1000, 750);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            foreach (var es in roots.SelectMany(go => go.GetComponentsInChildren<EventSystem>(true))) es.gameObject.SetActive(false);
            foreach (var root in roots.Where(go => go.name == "TestObject")) root.SetActive(false);

            var controllerRoot = new GameObject(RootName);
            SnakeGame game = controllerRoot.AddComponent<SnakeGame>();
            RectTransform screen = Rect("Snake Screen", canvas.transform, Vector2.zero, Vector2.zero);
            Stretch(screen);
            Image backdrop = screen.gameObject.AddComponent<Image>();
            backdrop.color = Ink; backdrop.raycastTarget = false;
            // 새 씬도 저장된 씬과 같은 픽셀 배치 경로를 탑니다. 상태 패널은 독립적인 상위 레이어입니다.
            var safe = Rect("Safe frame", screen, Vector2.zero, new Vector2(960, 720));
            var area = Rect("Game area", safe, Vector2.zero, Vector2.zero);
            Stretch(area);
            var field = Panel("Board", area, Vector2.zero, new Vector2(100, 75), Color.white);
            var cells = Rect("Cells", field.transform, Vector2.zero, Vector2.zero);
            var view = controllerRoot.AddComponent<SnakeView>();
            view.Configure(game, cells, null, null);
            var screenUI = controllerRoot.AddComponent<MiniGameScreenUI>();
            screenUI.game = game;
            screenUI.surface = (RectTransform)canvas.transform;
            screenUI.playArea = area;
            screenUI.field = field.rectTransform;
            ConfigurePixelBoard(game, view, screenUI);
            Image overlay = Panel("State overlay", screen, Vector2.zero, Vector2.zero, new Color(0.025f, 0.065f, 0.07f, 0.87f));
            Stretch(overlay.rectTransform);
            Panel("Modal border", overlay.transform, Vector2.zero, new Vector2(612, 352), Mint);
            Image modal = Panel("Modal", overlay.transform, Vector2.zero, new Vector2(604, 344), Ink);
            TMP_Text heading = Text("State title", modal.transform, font, "스네이크", new Vector2(0, 113), new Vector2(560, 64), 43, Paper);
            TMP_Text body = Text("Instructions", modal.transform, font, game.StartInstructions, new Vector2(0, 10), new Vector2(558, 138), 25, Paper);
            TMP_Text hint = Text("Prompt", modal.transform, font, "R로 시작", new Vector2(0, -112), new Vector2(562, 44), 22, Mint);
            var testUI = controllerRoot.AddComponent<MiniGameTestUI>();
            testUI.Configure(game, overlay.gameObject, heading, body, hint, body.text);

            EditorSceneManager.MarkSceneDirty(scene);
            Directory.CreateDirectory("Assets/Scenes");
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new InvalidOperationException("Could not save Snake scene.");
            AssetDatabase.SaveAssets();
            ValidateScene();
            Debug.Log("SNAKE_SCENE_BUILT " + ScenePath);
        }

        // 배경색과 좌표는 100×75 미리보기를 기준으로 하고, 실제 그림은 모두 01번 폴더에서 연결합니다.
        private static void ConfigurePixelBoard(SnakeGame game, SnakeView view, MiniGameScreenUI ui)
        {
            ui.usePixelField = true;
            Stretch(ui.playArea);
            ui.field.sizeDelta = new Vector2(100, 75);
            Image background = ui.field.GetComponent<Image>();
            background.sprite = null;
            background.type = Image.Type.Simple;
            background.color = new Color32(132, 195, 203, 255);

            // 플레이 중 격자 위를 가리던 점수와 조작 안내를 숨기고, 기존 시작·결과 UI를 유지합니다.
            if (ui.progressBackground != null) ui.progressBackground.gameObject.SetActive(false);
            if (ui.progressDigits != null)
                foreach (var digit in ui.progressDigits) digit.gameObject.SetActive(false);
            var strip = ui.playArea.parent.Find("Instruction strip");
            if (strip != null) strip.gameObject.SetActive(false);

            var binding = new SerializedObject(view);
            void Bind(string field, string name)
            {
                string path = $"Assets/_Art/Sprites/01_snakegame/{name}.png";
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite == null) throw new InvalidOperationException("Missing snake sprite: " + path);
                binding.FindProperty(field).objectReferenceValue = sprite;
            }
            Bind("lineSprite", "001_background_line");
            Bind("tileSprite", "001_background_tile");
            // 원본 파일을 같은 경로에서 교체하면 씬과 생성기가 같은 스프라이트를 계속 사용합니다.
            Bind("bodySprite", "001_snakebody");
            Bind("appleSprite", "001_apple");
            Bind("headUpSprite", "001_snakehead_w");
            Bind("headLeftSprite", "001_snakehead_a");
            Bind("headDownSprite", "001_snakehead_s");
            Bind("headRightSprite", "001_snakehead_d");
            binding.ApplyModifiedPropertiesWithoutUndo();
            view.BuildGrid(SnakeGame.BoardWidth, SnakeGame.BoardHeight);
            game.ResetGame();
            view.Refresh();
            Canvas.ForceUpdateCanvases();
            ui.Refresh();
        }
        private static TMP_FontAsset CreateFont()
        {
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (existing != null) return existing;
            Directory.CreateDirectory("Assets/MiniGames/Art");
            AssetDatabase.Refresh();
            Font source = AssetDatabase.LoadAssetAtPath<Font>("Assets/TextMesh Pro/Resources/SpoqaHanSansNeo-Regular.ttf");
            if (source == null) throw new InvalidOperationException("Project Korean font is missing.");
            var font = TMP_FontAsset.CreateFontAsset(source, 64, 6, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, false);
            font.name = "SnakeUI SDF";
            string glyphs = new string(Enumerable.Range(32, 95).Select(value => (char)value).ToArray()) +
                "× 스네이크 방향 전환 사과 개를 먹으면 성공! 벽과 자신의 몸을 피하세요. R로 시작 " +
                "일시정지 Tab으로 재개 현재 위치와 진행도는 유지됩니다 다시 도전! 사과 목표를 달성했습니다! " +
                "벽에 부딪혔습니다. 몸에 부딪혔습니다. Spacebar를 놓고 다시 눌러 재시도 시작 대기 중 진행 대기 중 " +
                "사과 개를 모으세요 초마다 이동";
            if (!font.TryAddCharacters(glyphs, out string missing)) throw new InvalidOperationException("Missing UI glyphs: " + missing);
            font.atlasPopulationMode = AtlasPopulationMode.Static;
            AssetDatabase.CreateAsset(font, FontPath);
            foreach (Texture2D texture in font.atlasTextures) AssetDatabase.AddObjectToAsset(texture, font);
            AssetDatabase.AddObjectToAsset(font.material, font);
            EditorUtility.SetDirty(font);
            AssetDatabase.SaveAssets();
            return font;
        }

        [MenuItem("Tools/Mini Games/01 Snake/Validate Scene")]
        public static void ValidateScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath) throw new InvalidOperationException("Open MiniGame01 before validation.");
            var roots = scene.GetRootGameObjects();
            if (roots.SelectMany(go => go.GetComponentsInChildren<SnakeGame>()).Count() != 1) throw new InvalidOperationException("Expected one active SnakeGame.");
            // 시작·결과 캔버스와 별도로 실제 게임 화면에 연결된 카메라를 검사합니다.
            var screen = roots.SelectMany(go => go.GetComponentsInChildren<MiniGameScreenUI>()).Single();
            Canvas canvas = screen.surface.GetComponent<Canvas>();
            if (canvas.worldCamera == null || canvas.renderMode != RenderMode.ScreenSpaceCamera) throw new InvalidOperationException("Camera-space canvas not configured.");
            foreach (var transform in roots.SelectMany(go => go.GetComponentsInChildren<Transform>(true)))
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject) != 0)
                    throw new InvalidOperationException("Missing script on " + transform.name);
            Debug.Log("SNAKE_SCENE_VALIDATED: camera, canvas, controller and serialized scripts.");
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.layer = 5;
            var rect = (RectTransform)go.transform; rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * 0.5f;
            rect.anchoredPosition = position; rect.sizeDelta = size; return rect;
        }
        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
        private static Image Panel(string name, Transform parent, Vector2 position, Vector2 size, Color color)
        {
            var image = Rect(name, parent, position, size).gameObject.AddComponent<Image>();
            image.color = color; image.raycastTarget = false; return image;
        }
        private static TMP_Text Text(string name, Transform parent, TMP_FontAsset font, string value,
            Vector2 position, Vector2 size, float fontSize, Color color, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            var text = Rect(name, parent, position, size).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font; text.text = value; text.fontSize = fontSize;
            text.color = color; text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false; return text;
        }
    }
}
