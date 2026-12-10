using System;
using System.IO;
using System.Linq;
using GE.MiniGames.Merge2048;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace GE.MiniGames.Editor
{
    // MiniGame09 최초 제작만 담당합니다. 기존 씬과 다른 미니게임의 에셋, 메인 목록은 이 빌더에서 수정하지 않습니다.
    public static class Merge2048SceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/MiniGame09.unity";
        private const string ArtPath = "Assets/MiniGames/Merge2048";
        private static readonly Color Ink = new Color32(119, 110, 101, 255);
        private static readonly Color Paper = new Color32(250, 248, 239, 255);
        private static readonly Color Gold = new Color32(173, 126, 36, 255);

        [MenuItem("Tools/Mini Games/09 2048/Open or Create Scene")]
        public static void OpenOrCreate()
        { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Build(); }

        public static void Build()
        {
            if (File.Exists(ScenePath)) { EditorSceneManager.OpenScene(ScenePath); return; }
            Directory.CreateDirectory(ArtPath); AssetDatabase.Refresh();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var owner = new GameObject("MiniGame09 - 2048");
            var game = owner.AddComponent<Merge2048Game>(); var font = CreateFont(game.StartInstructions);
            var cameraRoot = new GameObject("2048 Camera", typeof(Camera)); cameraRoot.transform.SetParent(owner.transform, false);
            var camera = cameraRoot.GetComponent<Camera>(); camera.transform.position = new Vector3(0, 0, -10);
            camera.orthographic = true; camera.orthographicSize = 8; camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Paper; camera.cullingMask = 1 << 5; camera.depth = 1;
            camera.allowHDR = camera.allowMSAA = false; camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            var canvasRoot = Rect("2048 Canvas", owner.transform, Vector2.zero, Vector2.zero);
            var canvas = canvasRoot.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 10; canvas.sortingOrder = 1;
            var scaler = canvasRoot.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(680, 780);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var safe = Rect("Safe frame", canvasRoot, Vector2.zero, new Vector2(960,720));
            var area = Rect("Game area", safe, Vector2.zero, safe.sizeDelta);
            var field = Panel("Playfield 100 x 75", area, Vector2.zero, new Vector2(100,75), Color.white).rectTransform;
            field.gameObject.AddComponent<RectMask2D>();
            var screen = owner.AddComponent<MiniGameScreenUI>();
            screen.game=game; screen.surface=canvasRoot; screen.playArea=area; screen.field=field; screen.usePixelField=true;
            var overlay = Panel("Common state overlay", safe, Vector2.zero, new Vector2(480, 480), new Color(.98f, .973f, .937f, .97f));
            var title = Label("State title", overlay.transform, font, "128 만들기", new Vector2(0, 130), new Vector2(450, 60), 34, Ink);
            var body = Label("State instructions", overlay.transform, font, game.StartInstructions, new Vector2(0, 0), new Vector2(456, 160), 19, Ink);
            var prompt = Label("State prompt", overlay.transform, font, "R로 시작", new Vector2(0, -135), new Vector2(450, 48), 23, Gold);
            var commonUI = owner.AddComponent<MiniGameTestUI>();
            commonUI.Configure(game, overlay.gameObject, title, body, prompt, game.StartInstructions);
            var fields = new SerializedObject(commonUI);
            fields.FindProperty("gameTitle").stringValue = "128 만들기"; fields.FindProperty("progressLabel").stringValue = "최대 타일";
            fields.ApplyModifiedPropertiesWithoutUndo();
            BuildPixelField(game, field);
            game.ResetGame(); owner.GetComponent<Merge2048View>().Refresh();
            Directory.CreateDirectory("Assets/Scenes"); EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("MERGE2048_SCENE_BUILT " + ScenePath);
        }
        // 100×75 픽셀 화면의 (15,3)에 보드 원화를 두고 1픽셀 테두리 안에 숫자 타일을 맞춥니다.
        public static void BuildPixelField(Merge2048Game game, RectTransform field)
        {
            Sprite Load(string name) => AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Art/Sprites/09_2048/09_" + name + ".png");
            field.name = "Playfield 100 x 75"; field.sizeDelta = new Vector2(100,75); field.anchoredPosition = Vector2.zero;
            var background = field.GetComponent<Image>();
            background.sprite = Load("background"); background.color = Color.white;
            var boardArt = Load("base");
            var board = Panel("Board", field, new Vector2(-.5f,0), boardArt.rect.size, Color.white);
            board.sprite = boardArt;
            var values = Enumerable.Range(1,7).Select(power => Load("box_" + (1 << power))).ToArray();
            var tiles = new Image[Merge2048Model.Size * Merge2048Model.Size];
            for (int i=0; i<tiles.Length; i++)
            {
                var center = new Vector2(-25.5f + 17*(i%4), 25.5f - 17*(i/4));
                tiles[i] = Panel("Tile " + i, board.transform, center, values[0].rect.size, Color.white);
                tiles[i].sprite = values[0];
            }
            var view = game.GetComponent<Merge2048View>();
            if (view == null) view = game.gameObject.AddComponent<Merge2048View>();
            view.Configure(game, tiles, values);
        }

        // 전용 정적 한글 폰트만 생성해 공용 폰트와 다른 미니게임 에셋에 영향을 주지 않습니다.
        private static TMP_FontAsset CreateFont(string instructions)
        {
            string path = ArtPath + "/Merge2048UI SDF.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path); if (existing != null) return existing;
            var source = AssetDatabase.LoadAssetAtPath<Font>("Assets/TextMesh Pro/Resources/SpoqaHanSansNeo-Regular.ttf");
            var font = TMP_FontAsset.CreateFontAsset(source, 64, 6, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, false);
            string chars = new string(Enumerable.Range(32, 95).Select(x => (char)x).ToArray()) + instructions +
                "최대 타일 이동 회 같은 숫자를 합쳐 128 만들기 128 타일을 만들었습니다! 더 이상 움직일 수 없습니다." +
                "로 시작 대기 중 일시정지 으로 재개 현재 위치와 진행도는 유지됩니다 다시 도전! 를 놓고 다시 눌러 재시도 진행 대기 중 성공!";
            chars = new string(chars.Where(c => !char.IsControl(c)).Distinct().ToArray());
            if (!font.TryAddCharacters(chars, out string missing)) throw new InvalidOperationException("Missing glyphs: " + missing);
            font.atlasPopulationMode = AtlasPopulationMode.Static;
            AssetDatabase.CreateAsset(font, path); foreach (var texture in font.atlasTextures) AssetDatabase.AddObjectToAsset(texture, font);
            AssetDatabase.AddObjectToAsset(font.material, font); AssetDatabase.SaveAssetIfDirty(font); return font;
        }

        // 모든 표시 요소는 중앙 기준 UI 좌표이며, 팀원이 각 Image의 스프라이트를 교체할 수 있습니다.
        private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.gameObject.layer = 5; rect.SetParent(parent, false); rect.anchorMin = rect.anchorMax = Vector2.one * .5f;
            rect.anchoredPosition = position; rect.sizeDelta = size; return rect;
        }
        private static Image Panel(string name, Transform parent, Vector2 pos, Vector2 size, Color color)
        { var image = Rect(name, parent, pos, size).gameObject.AddComponent<Image>(); image.color = color; image.raycastTarget = false; return image; }
        private static TMP_Text Label(string name, Transform parent, TMP_FontAsset font, string text, Vector2 pos, Vector2 size,
            float fontSize, Color color, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            var label = Rect(name, parent, pos, size).gameObject.AddComponent<TextMeshProUGUI>(); label.font = font;
            label.text = text; label.fontSize = fontSize; label.color = color; label.alignment = alignment; label.raycastTarget = false; return label;
        }
    }
}
