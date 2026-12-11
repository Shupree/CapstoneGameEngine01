using System;
using System.IO;
using System.Linq;
using GE.MiniGames.Dino;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace GE.MiniGames.Editor
{
    // 최초 생성 전용입니다. 재실행하면 기존 씬을 열기만 하여 이후 Inspector/아트 교체 작업을 보존합니다.
    public static class DinoSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/MiniGame04.unity";
        public const string ArtPath = "Assets/MiniGames/Dino";
        private static readonly Color Paper = new Color32(245, 241, 226, 255);
        private static readonly Color Ink = new Color32(48, 65, 68, 255);
        private static readonly Color Green = new Color32(62, 139, 104, 255);

        [MenuItem("Tools/Mini Games/04 Dino/Open or Create Scene")]
        public static void OpenOrCreate()
        { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Build(); }

        public static void Build()
        {
            if (File.Exists(ScenePath)) { EditorSceneManager.OpenScene(ScenePath); return; }
            Directory.CreateDirectory(ArtPath); AssetDatabase.Refresh();
            DinoArt art = CreateArt();
            TMP_FontAsset font = CreateFont();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var owner = new GameObject("MiniGame04 - Dino Run");
            var game = owner.AddComponent<DinoGame>(); game.Configure(new DinoRules(), art);
            var cameraRoot = new GameObject("Dino Camera", typeof(Camera)); cameraRoot.transform.SetParent(owner.transform, false);
            var camera = cameraRoot.GetComponent<Camera>(); camera.transform.position = new Vector3(0, 0, -10);
            camera.orthographic = true; camera.orthographicSize = 3.3f;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Paper;
            camera.cullingMask = 1 << 5; camera.depth = 1; camera.allowHDR = camera.allowMSAA = false;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            var canvasRoot = Rect("Dino Canvas", owner.transform, Vector2.zero, Vector2.zero);
            var canvas = canvasRoot.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 10;
            var scaler = canvasRoot.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(960, 720); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            // 단독 생성 경로에서도 공통 픽셀 필드를 통해 100×75 전체를 같은 배율로 확대합니다.
            var safe = Rect("Safe frame", canvasRoot, Vector2.zero, new Vector2(960, 720));
            var area = Rect("Game area", safe, Vector2.zero, safe.sizeDelta);
            var field = Panel("Playfield 100 x 75", area, Vector2.zero, new Vector2(100, 75), Color.white).rectTransform;
            var screen = owner.AddComponent<MiniGameScreenUI>();
            screen.game = game; screen.surface = canvasRoot; screen.playArea = area; screen.field = field; screen.usePixelField = true;
            field.gameObject.AddComponent<RectMask2D>();
            var floor = Rect("Background", field, Vector2.zero, field.sizeDelta).gameObject.AddComponent<RawImage>();
            floor.texture = art.ground.texture; floor.raycastTarget = false;
            // 씬을 새로 만들 때에도 양의 왼쪽 끝을 실제 충돌 위치에 맞춥니다.
            float sheepCenterX = game.Settings.dinosaurLeft / DinoRules.UnitsPerArtPixel + art.start.rect.width * .5f - field.sizeDelta.x * .5f;
            var runner = Panel("Sheep", field, new Vector2(sheepCenterX, -11.5f), art.start.rect.size, Color.white);
            runner.sprite = art.start;
            var flag = Panel("Finish flag", field, Vector2.zero, art.flag.rect.size, Color.white);
            flag.sprite = art.flag; flag.enabled = false;
            var track = Panel("Progress track", safe, Vector2.zero, Vector2.one, Color.clear);
            var fill = Panel("Progress fill", track.transform, Vector2.zero, Vector2.zero, Green).rectTransform;
            var percentage = Label("Distance percentage", track.transform, font, "0%", Vector2.zero, Vector2.one, 16, Ink);
            track.gameObject.SetActive(false);
            var overlay = Panel("Common state overlay", safe, new Vector2(0, -28), new Vector2(720, 230), Paper);
            var title = Label("State title", overlay.transform, font, "장애물 달리기", new Vector2(0, 75), new Vector2(650, 38), 25, Ink);
            var body = Label("State instructions", overlay.transform, font, game.StartInstructions, new Vector2(0, 7), new Vector2(690, 95), 17, Ink);
            var prompt = Label("State prompt", overlay.transform, font, "R로 시작", new Vector2(0, -78), new Vector2(670, 30), 18, Green);
            var commonUI = owner.AddComponent<MiniGameTestUI>();
            commonUI.Configure(game, overlay.gameObject, title, body, prompt, game.StartInstructions);
            var uiFields = new SerializedObject(commonUI);
            uiFields.FindProperty("gameTitle").stringValue = "장애물 달리기";
            uiFields.FindProperty("progressLabel").stringValue = "거리";
            uiFields.ApplyModifiedPropertiesWithoutUndo();
            owner.AddComponent<DinoView>().Configure(game, field, runner, flag, floor, percentage, fill);
            EditorSceneManager.SaveScene(scene, ScenePath); AssetDatabase.SaveAssets();
            Debug.Log("DINO_SCENE_BUILT " + ScenePath);
        }

        // 04번 원본 스프라이트를 그대로 연결합니다. 프레임별 실루엣은 DinoFrame이 알파에서 읽습니다.
        private static DinoArt CreateArt()
        {
            string path = ArtPath + "/DinoArt.asset";
            var existing = AssetDatabase.LoadAssetAtPath<DinoArt>(path);
            if (existing != null) return existing;
            Sprite Load(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(
                $"Assets/_Art/Sprites/04_chrome_dino/04_{name}.png");
            DinoFrame Frame(string name) => new DinoFrame { sprite = Load(name) };
            var art = ScriptableObject.CreateInstance<DinoArt>();
            art.start = Load("player_start");
            art.dinosaurRun = new[] { Frame("player_run"), Frame("player_run_2") };
            art.dinosaurJump = Frame("player_jump");
            art.dinosaurSlide = Frame("player_slide");
            art.bird = new[] { Frame("obstacle_sky") };
            art.cactus = new[] { Frame("obstacle_long") };
            art.rocks = new[] { Frame("obstacle_short") };
            art.flag = Load("finish");
            art.ground = Load("background");
            AssetDatabase.CreateAsset(art, path);
            return art;
        }
        // 씬을 다시 생성할 때도 원화에 맞춘 안내와 결과 글자를 포함합니다.
        private static TMP_FontAsset CreateFont()
        {
            var source = AssetDatabase.LoadAssetAtPath<Font>("Assets/TextMesh Pro/Resources/SpoqaHanSansNeo-Regular.ttf");
            var font = TMP_FontAsset.CreateFontAsset(source, 40, 5, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, false);
            string chars = "장애물 달리기 목표지점까지 도달하기 점프 일시정지 재개 낮은 새는 높은 뛰지 않고 통과 거리 현재 위치와 진행도는 유지됩니다 다시 도전 성공 실패 장애물에 부딪혔습니다 목표지점에 도착했습니다 Spacebar를 놓고 눌러 재시도 시작 대기 중 으로" + new string(Enumerable.Range(32,95).Select(i => (char)i).ToArray());
            if (!font.TryAddCharacters(new string(chars.Distinct().ToArray()), out string missing)) throw new InvalidOperationException(missing);
            font.atlasPopulationMode = AtlasPopulationMode.Static; AssetDatabase.CreateAsset(font, ArtPath + "/DinoUI SDF.asset");
            foreach (var texture in font.atlasTextures) AssetDatabase.AddObjectToAsset(texture, font);
            AssetDatabase.AddObjectToAsset(font.material, font); return font;
        }
        private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); rect.gameObject.layer = 5;
            rect.SetParent(parent, false); rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
            rect.anchoredPosition = position; rect.sizeDelta = size; return rect;
        }
        private static Image Panel(string name, Transform parent, Vector2 position, Vector2 size, Color color)
        { var image = Rect(name,parent,position,size).gameObject.AddComponent<Image>(); image.color = color; image.raycastTarget = false; return image; }
        private static TMP_Text Label(string name, Transform parent, TMP_FontAsset font, string text, Vector2 position, Vector2 size, float fontSize, Color color)
        {
            var label = Rect(name,parent,position,size).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font; label.text = text; label.fontSize = fontSize; label.color = color;
            label.alignment = TextAlignmentOptions.Center; label.raycastTarget = false; return label;
        }
    }
}
