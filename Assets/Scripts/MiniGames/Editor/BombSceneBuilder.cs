using System;
using System.IO;
using System.Linq;
using GE.MiniGames.Bomb;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace GE.MiniGames.Editor
{
    // 기존 미니게임처럼 최초 씬 제작만 담당하며, 이미 존재하는 씬과 공통 에셋은 덮어쓰지 않습니다.
    public static class BombSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/MiniGame07.unity";
        private const string ArtPath = "Assets/MiniGames/Bomb";
        private static readonly Color Ink = new Color32(44, 62, 80, 255);
        private static readonly Color Paper = new Color32(236, 240, 241, 255);
        private static readonly Color Orange = new Color32(230, 126, 34, 255);

        [MenuItem("Tools/Mini Games/07 Bomb/Open or Create Scene")]
        public static void OpenOrCreate()
        { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Build(); }

        public static void Build()
        {
            if (File.Exists(ScenePath)) { EditorSceneManager.OpenScene(ScenePath); return; }
            Directory.CreateDirectory(ArtPath); AssetDatabase.Refresh();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var owner = new GameObject("MiniGame07 - Bomb");
            var game = owner.AddComponent<BombGame>();
            var font = CreateFont(game.StartInstructions);
            var cameraRoot = new GameObject("Bomb Camera", typeof(Camera));
            cameraRoot.transform.SetParent(owner.transform, false);
            var camera = cameraRoot.GetComponent<Camera>(); camera.transform.position = new Vector3(0, 0, -10);
            camera.orthographic = true; camera.orthographicSize = 8; camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Ink; camera.cullingMask = 1 << 5; camera.depth = 1;
            camera.allowHDR = camera.allowMSAA = false; camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            var canvasRoot = Rect("Bomb Canvas", owner.transform, Vector2.zero, Vector2.zero);
            var canvas = canvasRoot.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 10; canvas.sortingOrder = 1;
            var scaler = canvasRoot.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution=new Vector2(960,720);
            scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            var safe=Rect("Safe frame",canvasRoot,Vector2.zero,new Vector2(960,720));
            var area=Rect("Game area",safe,Vector2.zero,safe.sizeDelta);
            var field=Panel("Playfield 100 x 75",area,Vector2.zero,new Vector2(100,75),Color.white).rectTransform;
            field.gameObject.AddComponent<RectMask2D>();
            var screen=owner.AddComponent<MiniGameScreenUI>();
            screen.game=game; screen.surface=canvasRoot; screen.field=field; screen.playArea=area; screen.usePixelField=true;
            var overlay = Panel("Common state overlay", safe, Vector2.zero, new Vector2(400, 300), new Color(.17f, .24f, .31f, .97f));
            var title = Label("State title", overlay.transform, font, "폭탄 해체", new Vector2(0, 85), new Vector2(370, 45), 26, Paper);
            var body = Label("State instructions", overlay.transform, font, game.StartInstructions, new Vector2(0, 0), new Vector2(380, 112), 13, Paper);
            // 공통 시작 키와 동일하게 편집기 미리보기에도 R을 안내합니다.
            var prompt = Label("State prompt", overlay.transform, font, "R로 시작", new Vector2(0, -90), new Vector2(380, 38), 16, Orange);
            var commonUI = owner.AddComponent<MiniGameTestUI>();
            commonUI.Configure(game, overlay.gameObject, title, body, prompt, game.StartInstructions);
            var fields = new SerializedObject(commonUI);
            fields.FindProperty("gameTitle").stringValue = "폭탄 해체"; fields.FindProperty("progressLabel").stringValue = "절단";
            fields.ApplyModifiedPropertiesWithoutUndo();
            BuildPixelField(game, field);
            game.ResetGame(); owner.GetComponent<BombView>().Refresh();
            Directory.CreateDirectory("Assets/Scenes"); EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("BOMB_SCENE_BUILT " + ScenePath);
        }
        // 미리보기의 좌상단 픽셀 좌표를 Canvas 중심 기준으로 옮기고 모든 스프라이트에 원본 크기를 적용합니다.
        public static void BuildPixelField(BombGame game, RectTransform field)
        {
            Sprite Load(string name) => AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Art/Sprites/07_bomb/07_"+name+".png");
            Image At(string name, Sprite sprite, int x, int y)
            {
                var size=sprite.rect.size;
                var image=Panel(name,field,new Vector2(x+size.x/2-50,37.5f-y-size.y/2),size,Color.white);
                image.sprite=sprite;
                return image;
            }
            field.name="Playfield 100 x 75"; field.anchoredPosition=Vector2.zero; field.sizeDelta=new Vector2(100,75);
            var bg=field.GetComponent<Image>(); bg.sprite=Load("background"); bg.color=Color.white;
            var timer=At("Countdown",Load("timer"),37,2);
            var segments=new Image[28];
            // 원화의 꺼진 숫자 위에 해당 획만 켜서 실제 모델의 초·백분초를 표시합니다.
            var strokes=new[]{new Rect(0,0,3,1),new Rect(2,0,1,3),new Rect(2,2,1,3),new Rect(0,4,3,1),
                new Rect(0,2,1,3),new Rect(0,0,1,3),new Rect(0,2,3,1)};
            int[] starts={4,8,16,20};
            for(int digit=0;digit<4;digit++)
                for(int i=0;i<7;i++)
                {
                    var r=strokes[i];
                    segments[digit*7+i]=Panel("Digit "+digit+" segment "+i,timer.transform,
                        new Vector2(starts[digit]+r.center.x-13.5f,5.5f-3-r.center.y),r.size,Color.white);
                }
            var targets=new Image[4]; var wires=new Image[4];
            var colors=new[]{"R","B","Y","G"};
            var letters=colors.Select(c=>Load("target_"+(c=="Y"?"y":c))).ToArray();
            var intact=colors.Select(c=>Load("defuse wire_"+(c=="R"?"r":c))).ToArray();
            var cut=colors.Select(c=>Load("defuse wire_"+c+"_cut")).ToArray();
            At("Upper rail",Load("defuse wire_base"),19,26); At("Lower rail",Load("defuse wire_base"),19,65);
            for(int i=0;i<4;i++)
            {
                At("Target socket "+i,Load("target_base"),24+14*i,14);
                targets[i]=At("Target "+i,letters[i],26+14*i,16);
                wires[i]=At("Wire "+i,intact[i],24+15*i,28);
            }
            var idle=Load("player_select");
            var cutter=At("Cutters",idle,18,48);
            var view=game.GetComponent<BombView>();
            if(view==null) view=game.gameObject.AddComponent<BombView>();
            view.Configure(game,targets,wires,segments,letters,intact,cut,cutter,idle,Load("player_select_confirm"));
        }

        // 전용 정적 한글 폰트만 생성해 공용 폰트와 다른 미니게임 에셋에 영향을 주지 않습니다.
        private static TMP_FontAsset CreateFont(string instructions)
        {
            string path = ArtPath + "/BombUI SDF.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path); if (existing != null) return existing;
            var source = AssetDatabase.LoadAssetAtPath<Font>("Assets/TextMesh Pro/Resources/SpoqaHanSansNeo-Regular.ttf");
            var font = TMP_FontAsset.CreateFontAsset(source, 64, 6, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, false);
            string chars = new string(Enumerable.Range(32, 95).Select(x => (char)x).ToArray()) + instructions +
                "폭탄 해체 성공! 순서가 틀렸습니다. 시간 초과! 절단 선택 상단 색상 순서대로 전선 배치와 순서는 매번 바뀝니다." +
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
