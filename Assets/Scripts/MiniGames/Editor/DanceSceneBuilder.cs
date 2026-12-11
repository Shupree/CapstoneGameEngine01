using System;
using System.IO;
using System.Linq;
using GE.MiniGames.Dance;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace GE.MiniGames.Editor
{
    // MiniGame08 최초 제작 전용입니다. 기존 씬·공용 에셋·메인 목록은 빌더에서 변경하지 않습니다.
    public static class DanceSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/MiniGame08.unity";
        private const string ArtPath = "Assets/MiniGames/Dance";
        private static readonly Color Ink = new Color32(51, 65, 85, 255);
        private static readonly Color Paper = new Color32(248, 250, 252, 255);
        private static readonly Color Teal = new Color32(15, 118, 110, 255);

        [MenuItem("Tools/Mini Games/08 Dance/Open or Create Scene")]
        public static void OpenOrCreate()
        { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Build(); }

        public static void Build()
        {
            if (File.Exists(ScenePath)) { EditorSceneManager.OpenScene(ScenePath); return; }
            Directory.CreateDirectory(ArtPath); AssetDatabase.Refresh();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var owner = new GameObject("MiniGame08 - Dance");
            var game = owner.AddComponent<DanceGame>();
            var font = CreateFont(game.StartInstructions);
            var cameraRoot = new GameObject("Dance Camera", typeof(Camera)); cameraRoot.transform.SetParent(owner.transform, false);
            var camera = cameraRoot.GetComponent<Camera>(); camera.transform.position = new Vector3(0, 0, -10);
            camera.orthographic = true; camera.orthographicSize = 8; camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(241, 245, 249, 255); camera.cullingMask = 1 << 5; camera.depth = 1;
            camera.allowHDR = camera.allowMSAA = false; camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            var canvasRoot = Rect("Dance Canvas", owner.transform, Vector2.zero, Vector2.zero);
            var canvas = canvasRoot.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 10; canvas.sortingOrder = 1;
            var scaler = canvasRoot.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(880, 680);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var safe = Rect("Safe frame", canvasRoot, Vector2.zero, new Vector2(960,720));
            var area = Rect("Game area", safe, Vector2.zero, safe.sizeDelta);
            var field = Panel("Playfield 100 x 75", area, Vector2.zero, new Vector2(100,75), Color.white).rectTransform;
            field.gameObject.AddComponent<RectMask2D>();
            var screen = owner.AddComponent<MiniGameScreenUI>();
            screen.game=game; screen.surface=canvasRoot; screen.playArea=area; screen.field=field; screen.usePixelField=true;
            var overlay = Panel("Common state overlay", safe, Vector2.zero, new Vector2(800, 450), new Color(.886f, .91f, .94f, .97f));
            var title = Label("State title", overlay.transform, font, "DANCE", new Vector2(0, 125), new Vector2(740, 60), 38, Ink);
            var body = Label("State instructions", overlay.transform, font, game.StartInstructions, new Vector2(0, 0), new Vector2(750, 150), 23, Ink);
            var prompt = Label("State prompt", overlay.transform, font, "R로 시작", new Vector2(0, -130), new Vector2(750, 48), 24, Teal);
            var commonUI = owner.AddComponent<MiniGameTestUI>();
            commonUI.Configure(game, overlay.gameObject, title, body, prompt, game.StartInstructions);
            var fields = new SerializedObject(commonUI);
            fields.FindProperty("gameTitle").stringValue = "DANCE"; fields.FindProperty("progressLabel").stringValue = "완료 라운드";
            fields.ApplyModifiedPropertiesWithoutUndo();
            BuildPixelField(game, field);
            game.ResetGame(); owner.GetComponent<DanceView>().Refresh();
            Directory.CreateDirectory("Assets/Scenes"); EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("DANCE_SCENE_BUILT " + ScenePath);
        }

        // 방향 배열은 DanceDirection의 W/A/S/D 순서에 맞춰 연결하고 모든 이미지는 원본 픽셀 크기로 놓습니다.
        public static void BuildPixelField(DanceGame game, RectTransform field)
        {
            Sprite Load(string name) => AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Art/Sprites/08_dance/" + name + ".png");
            Image At(string name, Sprite sprite, int left, int top)
            {
                var size = sprite.rect.size;
                var item = Panel(name, field, new Vector2(left + size.x/2 - 50, 37.5f - top - size.y/2), size, Color.white);
                item.sprite = sprite;
                return item;
            }
            field.name="Playfield 100 x 75"; field.anchoredPosition=Vector2.zero; field.sizeDelta=new Vector2(100,75);
            var background=field.GetComponent<Image>();
            background.sprite=Load("08_background"); background.color=Color.white;
            var names=new[]{"up","left","down","right"};
            var directions=names.Select(n=>Load("08_"+n)).ToArray();
            var completed=names.Select(n=>Load("08_"+n+"_success")).ToArray();
            var poses=names.Select(n=>Load("08_dance_"+n)).ToArray();
            // 하트와 목표 숫자가 놓인 줄 아래에 라운드 시간 바를 둡니다.
            At("Time track", Load("timer_track"), 12, 10);
            var fill=At("Time fill", Load("timer_fill"), 12, 10);
            // 왼쪽 끝은 고정하고 원본 타일을 남은 시간만큼 잘라 표시합니다.
            fill.type=Image.Type.Tiled; fill.rectTransform.pivot=new Vector2(0,.5f);
            fill.rectTransform.anchoredPosition=new Vector2(-38,26.5f);
            var cards=new Image[DanceModel.SequenceLength(DanceModel.Goal)];
            for(int i=0;i<cards.Length;i++) cards[i]=At("Direction card "+(i+1),directions[0],0,13);
            var actor=At("Dancer",poses[0],39,43);
            var nice=At("Nice",Load("08_successful"),52,33);
            var view=game.GetComponent<DanceView>();
            if(view==null) view=game.gameObject.AddComponent<DanceView>();
            view.Configure(game,cards,directions,completed,poses,fill,actor,nice);
        }

        private static TMP_FontAsset CreateFont(string instructions)
        {
            string path = ArtPath + "/DanceUI SDF.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path); if (existing != null) return existing;
            var source = AssetDatabase.LoadAssetAtPath<Font>("Assets/TextMesh Pro/Resources/SpoqaHanSansNeo-Regular.ttf");
            var font = TMP_FontAsset.CreateFontAsset(source, 64, 6, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, false);
            // 현재 입력 제한과 화살표 안내에 쓰는 글자를 전용 폰트에 넣습니다.
            string chars = new string(Enumerable.Range(32, 95).Select(x => (char)x).ToArray()) + instructions +
                "10라운드를 모두 완료했습니다! 방향 순서가 틀렸습니다. 시간 초과! 완료 라운드 다음 준비 입력 표시된 방향을 왼쪽부터 차례대로 입력당 0.72초 →" +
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
