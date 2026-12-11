using System;
using System.IO;
using System.Linq;
using GE.MiniGames.SafeZone;
using GE.MiniGames.Stack;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace GE.MiniGames.Editor
{
    // 예약된 12·14 씬만 구현합니다. 완성된 씬은 열기만 하며 메인·공통 코드와 다른 예약 씬은 건드리지 않습니다.
    public static class SafeZoneStackSceneBuilder
    {
        private static readonly Color Ink = new Color32(44, 62, 80, 255);
        private static readonly Color Paper = new Color32(189, 195, 199, 255);
        [MenuItem("Tools/Mini Games/12 SafeZone/Open or Create Scene")]
        public static void OpenSafeZone() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) BuildOne(true); }
        [MenuItem("Tools/Mini Games/14 Stack/Open or Create Scene")]
        public static void OpenStack() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) BuildOne(false); }
        public static void Build() { BuildOne(true); BuildOne(false); }
        private static void BuildOne(bool safe)
        {
            string number = safe ? "12" : "14", kind = safe ? "SafeZone" : "Stack";
            string path = "Assets/Scenes/MiniGame" + number + ".unity";
            if (File.Exists(path))
            {
                var existing = EditorSceneManager.OpenScene(path);
                var roots = existing.GetRootGameObjects();
                // 이름뿐 아니라 빈 Transform 하나만 있는지 확인해 협업자의 씬 편집을 덮어쓰지 않습니다.
                if (roots.Length != 1 || !roots[0].name.EndsWith("(구현 예정)") ||
                    roots[0].transform.childCount != 0 || roots[0].GetComponents<Component>().Length != 1) return;
            }
            string artPath = "Assets/MiniGames/" + kind;
            Directory.CreateDirectory(artPath); AssetDatabase.Refresh();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var owner = new GameObject("MiniGame" + number + " - " + kind);
            MiniGameController game = safe ? (MiniGameController)owner.AddComponent<SafeZoneGame>() : owner.AddComponent<StackGame>();
            var font = CreateFont(game.StartInstructions, artPath);
            var cameraRoot = new GameObject(kind + " Camera", typeof(Camera)); cameraRoot.transform.SetParent(owner.transform, false);
            var camera = cameraRoot.GetComponent<Camera>(); camera.transform.position = new Vector3(0, 0, -10);
            camera.orthographic = true; camera.orthographicSize = 5; camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Ink; camera.cullingMask = 1 << 5; camera.depth = 1;
            camera.allowHDR = camera.allowMSAA = false; camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            var canvasRoot = Rect(kind + " Canvas", owner.transform, Vector2.zero, Vector2.zero);
            var canvas = canvasRoot.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 10; canvas.sortingOrder = 1;
            var scaler = canvasRoot.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(720, 760);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var content = Rect("Content", canvasRoot, Vector2.zero, new Vector2(720, 760));
            string titleText = safe ? "안전지대" : "박스 쌓기";
            Label("Index", content, font, "MINI GAME / " + number, new Vector2(0, 335), new Vector2(650, 30), 17, Color.white);
            Label("Title", content, font, titleText, new Vector2(0, 284), new Vector2(650, 60), 32, Color.white);
            var border = Panel("Warning frame", content, Vector2.zero, new Vector2(652, 492), Ink);
            var field = Panel("Playfield 400 x 300", border.transform, Vector2.zero, new Vector2(400, 300), Paper).rectTransform;
            field.localScale = Vector3.one * 1.6f;
            field.gameObject.AddComponent<RectMask2D>();
            var label = Label("Status", field, font, "", new Vector2(0, 128), new Vector2(380, 32), 16, Ink);
            label.gameObject.SetActive(false);
            var safeFrame = Rect("Safe frame",canvasRoot,Vector2.zero,new Vector2(960,720));
            var area = Rect("Game area",safeFrame,Vector2.zero,safeFrame.sizeDelta);
            field.SetParent(area,false);
            content.gameObject.SetActive(false);
            var screen = owner.AddComponent<MiniGameScreenUI>();
            screen.game=game; screen.surface=canvasRoot; screen.field=field; screen.playArea=area; screen.usePixelField=true;
            if (safe) BuildSafeZoneField((SafeZoneGame)game,field,font);
            else BuildStackField((StackGame)game,field,font);
            Label("Controls", content, font, safe ? "W A S D  이동     TAB  일시정지" : "W A S D / SPACE  박스 쌓기", new Vector2(0, -275), new Vector2(680, 40), 22, Color.white);
            Label("Hint", content, font, safe ? "경고 영역을 벗어나 광선을 18번 피하세요." : "아래 박스와 겹칠 때 누르세요. 목표는 7개!", new Vector2(0, -313), new Vector2(680, 30), 19, new Color32(230, 126, 34, 255));
            // 공통 UI가 R 시작·재시도, Tab 정지, 결과 표시를 담당합니다.
            var overlay = Panel("Common state overlay", field.parent, Vector2.zero, new Vector2(400, 300), new Color(.17f, .24f, .31f, .97f));
            var title = Label("State title", overlay.transform, font, titleText, new Vector2(0, 103), new Vector2(380, 50), 26, Color.white);
            var body = Label("State instructions", overlay.transform, font, game.StartInstructions, new Vector2(0, 0), new Vector2(380, 140), 16, Color.white);
            var prompt = Label("State prompt", overlay.transform, font, "R로 시작", new Vector2(0, -108), new Vector2(380, 38), 20, new Color32(230, 126, 34, 255));
            var ui = owner.AddComponent<MiniGameTestUI>(); ui.Configure(game, overlay.gameObject, title, body, prompt, game.StartInstructions);
            var fields = new SerializedObject(ui); fields.FindProperty("gameTitle").stringValue = titleText;
            // 안전지대는 시간 대신 회피 횟수를, 박스 쌓기는 쌓은 박스 수를 표시합니다.
            fields.FindProperty("progressLabel").stringValue = safe ? "피한 광선" : "쌓은 박스"; fields.ApplyModifiedPropertiesWithoutUndo();
            game.ResetGame();
            if (safe) owner.GetComponent<SafeZoneView>().Refresh(); else owner.GetComponent<StackView>().Refresh();
            EditorSceneManager.SaveScene(scene, path); Debug.Log("SAFEZONE_STACK_SCENE_BUILT " + path);
        }
        // 100×75 필드가 세로 광선의 양 끝을 자르며, 원본 스프라이트는 가로·세로 모두 동일한 배율로 그립니다.
        public static void BuildSafeZoneField(SafeZoneGame game, RectTransform field, TMP_FontAsset font)
        {
            Sprite Load(string name) => AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Art/Sprites/12_undertale/12_"+name+".png");
            Image Layer(string name, Sprite sprite)
            {
                var image=Panel(name,field,Vector2.zero,sprite.rect.size,Color.white);
                image.sprite=sprite;
                return image;
            }

            field.name="Playfield 100 x 75"; field.sizeDelta=new Vector2(100,75); field.anchoredPosition=Vector2.zero;
            var background=field.GetComponent<Image>();
            background.sprite=Load("background"); background.color=Color.white;
            var glow=Load("attack_backlight");
            var warning=Load("attack_indicator");
            var laser=Load("attack");
            // 이전 공격의 후광, 현재 후광, 광선 순서로 배치해 교차부에서도 광선 중심이 위에 보입니다.
            var fading=new[] { Layer("Fading glow 0",glow), Layer("Fading glow 1",glow) };
            var live=new[] { Layer("Live glow 0",glow), Layer("Live glow 1",glow) };
            var beams=new[] { Layer("Beam 0",warning), Layer("Beam 1",warning) };
            var ship=Layer("Player ship",Load("player"));
            var counter=Label("Dodge count",field,font,"0/18",new Vector2(39,32.5f),new Vector2(18,8),5,Color.white);
            var view=game.GetComponent<SafeZoneView>();
            if(view==null) view=game.gameObject.AddComponent<SafeZoneView>();
            view.Configure(game,ship.rectTransform,beams,live,fading,warning,laser,counter);
        }

        // 받침대가 그려진 배경을 탑과 함께 스크롤하고, 원본과 같은 하늘색으로 스크롤 공간을 채웁니다.
        public static void BuildStackField(StackGame game, RectTransform field, TMP_FontAsset font)
        {
            const string folder="Assets/_Art/Sprites/14_stackblock/14_";
            field.name="Playfield 100 x 75"; field.sizeDelta=new Vector2(100,75); field.anchoredPosition=Vector2.zero;
            field.GetComponent<Image>().color=new Color32(72,115,186,255);
            var tower=Rect("Scrolling tower",field,Vector2.zero,field.sizeDelta);
            var background=Panel("Platform and sky",tower,Vector2.zero,field.sizeDelta,Color.white);
            background.sprite=AssetDatabase.LoadAssetAtPath<Sprite>(folder+"background.png");

            RawImage Slot(string name)
            {
                var image=Rect(name,tower,Vector2.zero,Vector2.zero).gameObject.AddComponent<RawImage>();
                image.raycastTarget=false;
                return image;
            }
            var art=new Texture2D[4];
            art[0]=AssetDatabase.LoadAssetAtPath<Texture2D>(folder+"basebox.png");
            for(int i=1;i<art.Length;i++) art[i]=AssetDatabase.LoadAssetAtPath<Texture2D>(folder+"randombox_"+i+".png");
            var blocks=new RawImage[StackModel.Goal+1];
            for(int i=0;i<blocks.Length;i++) blocks[i]=Slot("Block "+i);
            var current=Slot("Moving block");
            var counter=Label("Stack count",field,font,"0/7",new Vector2(39,32.5f),new Vector2(18,8),5,Color.white);
            var view=game.GetComponent<StackView>();
            if(view==null) view=game.gameObject.AddComponent<StackView>();
            view.Configure(game,tower,blocks,current,art,counter);
        }

        // 전용 정적 한글 폰트만 생성해 공용 폰트와 다른 미니게임 에셋에 영향을 주지 않습니다.
        private static TMP_FontAsset CreateFont(string instructions, string artPath)
        {
            string path = artPath + "/UI SDF.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path); if (existing != null) return existing;
            var source = AssetDatabase.LoadAssetAtPath<Font>("Assets/TextMesh Pro/Resources/SpoqaHanSansNeo-Regular.ttf");
            var font = TMP_FontAsset.CreateFontAsset(source, 64, 6, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, false);
            string chars = new string(Enumerable.Range(32, 95).Select(x => (char)x).ToArray()) + instructions +
                "안전지대 박스 쌓기 남은 시간 초 쌓은 박스 피한 광선 이동 일시정지 경고 영역을 벗어나 광선을 18번 피하세요. 아래 박스와 겹칠 때 누르세요 목표는 7개! 광선을 18번 피했습니다! 광선에 맞았습니다. 박스 7개를 쌓았습니다! 박스가 빗나갔습니다!" +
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
