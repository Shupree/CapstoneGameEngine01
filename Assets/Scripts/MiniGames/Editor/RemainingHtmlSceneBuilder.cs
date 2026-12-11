using System;
using System.IO;
using System.Linq;
using GE.MiniGames.Baseball;
using GE.MiniGames.Fishing;
using GE.MiniGames.Gust;
using GE.MiniGames.Tomato;
using GE.MiniGames.DeadPixel;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace GE.MiniGames.Editor
{
    // 전달받은 HTML 순서로 예약 씬만 채웁니다. 공통 시스템·메인게임·이미 완성된 씬은 수정하지 않습니다.
    public static class RemainingHtmlSceneBuilder
    {
        private static readonly Color Ink = new Color32(44, 62, 80, 255);
        private static readonly Color Paper = new Color32(189, 195, 199, 255);
        [MenuItem("Tools/Mini Games/13 Baseball/Open or Create Scene")]
        public static void OpenBaseball() { Open(13); }
        [MenuItem("Tools/Mini Games/11 Fishing/Open or Create Scene")]
        public static void OpenFishing() { Open(11); }
        [MenuItem("Tools/Mini Games/16 Gust/Open or Create Scene")]
        public static void OpenGust() { Open(16); }
        [MenuItem("Tools/Mini Games/15 Tomato/Open or Create Scene")]
        public static void OpenTomato() { Open(15); }
        [MenuItem("Tools/Mini Games/18 Dead Pixel/Open or Create Scene")]
        public static void OpenDeadPixel() { Open(18); }
        private static void Open(int number) { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) BuildOne(number); }
        public static void Build() { foreach (int number in new[] { 13, 11, 16, 15, 18 }) BuildOne(number); }
        private static void BuildOne(int number)
        {
            string path = "Assets/Scenes/MiniGame" + number + ".unity";
            if (File.Exists(path))
            {
                var existing = EditorSceneManager.OpenScene(path); var roots = existing.GetRootGameObjects();
                // 이름과 구성 모두 예약 상태인지 확인해 협업자의 작업을 덮어쓰지 않습니다.
                if (roots.Length != 1 || !roots[0].name.EndsWith("(구현 예정)") ||
                    roots[0].transform.childCount != 0 || roots[0].GetComponents<Component>().Length != 1) return;
            }
            string kind, titleText, controls, hint, progressLabel;
            switch (number)
            {
                case 13: kind = "Baseball"; titleText = "야구"; controls = "SPACE  타격     TAB  일시정지"; hint = "공 중심이 타격존 안에 있을 때 누르세요."; progressLabel = "타격"; break;
                case 11: kind = "Fishing"; titleText = "낚시"; controls = "SPACE  연타     TAB  일시정지"; hint = "영역 안에 물고기를 유지하세요."; progressLabel = "포획"; break;
                case 16: kind = "Gust"; titleText = "강풍 버티기"; controls = "A / D  연타     TAB  일시정지"; hint = "바람 방향을 보고 양쪽 벽을 피하세요."; progressLabel = "버틴 시간"; break;
                case 15: kind = "Tomato"; titleText = "토마토 받기"; controls = "A / D  이동     TAB  일시정지"; hint = "빨간 토마토는 받고 회색 돌은 피하세요."; progressLabel = "받은 토마토"; break;
                default: kind = "DeadPixel"; titleText = "밝은 칸 찾기"; controls = "W A S D  선택     SPACE  확인"; hint = "색이 밝은 한 칸을 찾아 확인하세요."; progressLabel = "찾음"; break;
            }
            string artPath = "Assets/MiniGames/" + kind; Directory.CreateDirectory(artPath); AssetDatabase.Refresh();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var owner = new GameObject("MiniGame" + number + " - " + kind);
            MiniGameController game;
            switch (number)
            {
                case 13: game = owner.AddComponent<BaseballGame>(); break;
                case 11: game = owner.AddComponent<FishingGame>(); break;
                case 16: game = owner.AddComponent<GustGame>(); break;
                case 15: game = owner.AddComponent<TomatoGame>(); break;
                default: game = owner.AddComponent<DeadPixelGame>(); break;
            }
            var font = CreateFont(game.StartInstructions, artPath);
            var cameraRoot = new GameObject(kind + " Camera", typeof(Camera)); cameraRoot.transform.SetParent(owner.transform, false);
            var camera = cameraRoot.GetComponent<Camera>(); camera.transform.position = new Vector3(0, 0, -10);
            camera.orthographic = true; camera.orthographicSize = 5; camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Ink; camera.cullingMask = 1 << 5; camera.depth = 1;
            camera.allowHDR = camera.allowMSAA = false; camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            var canvasRoot = Rect(kind + " Canvas", owner.transform, Vector2.zero, Vector2.zero);
            var canvas = canvasRoot.gameObject.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera; canvas.planeDistance = 10; canvas.sortingOrder = 1;
            var scaler = canvasRoot.gameObject.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(720, 760); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var content = Rect("Content", canvasRoot, Vector2.zero, new Vector2(720, 760));
            Label("Index", content, font, "MINI GAME / " + number, new Vector2(0, 335), new Vector2(650, 30), 17, Color.white);
            Label("Title", content, font, titleText, new Vector2(0, 284), new Vector2(650, 60), 32, Color.white);
            var border = Panel("Frame", content, Vector2.zero, new Vector2(652, 492), Ink);
            var field = Panel("Playfield 400 x 300", border.transform, Vector2.zero, new Vector2(400, 300), Paper).rectTransform;
            field.localScale = Vector3.one * 1.6f; field.gameObject.AddComponent<RectMask2D>();
            var label = Label("Status", field, font, "", new Vector2(0, 128), new Vector2(380, 32), 16, Ink);
            label.gameObject.SetActive(false);
            var safe=Rect("Safe frame",canvasRoot,Vector2.zero,new Vector2(960,720));
            var area=Rect("Game area",safe,Vector2.zero,safe.sizeDelta);
            field.SetParent(area,false);
            content.gameObject.SetActive(false);
            var screen=owner.AddComponent<MiniGameScreenUI>();
            screen.game=game; screen.surface=canvasRoot; screen.field=field; screen.playArea=area; screen.usePixelField=true;
            if(number==11) BuildFishingField((FishingGame)game,field,font);
            else if(number==13) BuildBaseballField((BaseballGame)game,field,font);
            else if(number==15) BuildTomatoField((TomatoGame)game,field,font);
            else if(number==16) BuildGustField((GustGame)game,field,font);
            else BuildDeadPixelField((DeadPixelGame)game,field,font);
            label.transform.SetAsLastSibling();
            Label("Controls", content, font, controls, new Vector2(0,-275), new Vector2(680,40), 22, Color.white);
            Label("Hint", content, font, hint, new Vector2(0,-313), new Vector2(680,30), 19, new Color32(230,126,34,255));
            // R 시작·재시도 및 결과 표시 책임은 기존 공통 UI에 둡니다.
            var overlay = Panel("Common state overlay", field.parent, Vector2.zero, new Vector2(400,300), new Color(.17f,.24f,.31f,.97f));
            var title = Label("State title", overlay.transform, font, titleText, new Vector2(0,103), new Vector2(380,50), 26, Color.white);
            var body = Label("State instructions", overlay.transform, font, game.StartInstructions, Vector2.zero, new Vector2(380,140), 16, Color.white);
            var prompt = Label("State prompt", overlay.transform, font, "R로 시작", new Vector2(0,-108), new Vector2(380,38), 20, new Color32(230,126,34,255));
            var ui = owner.AddComponent<MiniGameTestUI>(); ui.Configure(game, overlay.gameObject, title, body, prompt, game.StartInstructions);
            var fields = new SerializedObject(ui); fields.FindProperty("gameTitle").stringValue = titleText; fields.FindProperty("progressLabel").stringValue = progressLabel; fields.ApplyModifiedPropertiesWithoutUndo();
            game.ResetGame(); owner.SendMessage("Refresh", SendMessageOptions.DontRequireReceiver);
            EditorSceneManager.SaveScene(scene,path); Debug.Log("REMAINING_HTML_SCENE_BUILT " + path);
        }
        // 색 찾기는 별도 스프라이트 없이 정수 픽셀 사각형과 한 픽셀 선택선으로 구성합니다.
        public static void BuildDeadPixelField(DeadPixelGame game, RectTransform field, TMP_FontAsset font)
        {
            field.name="Playfield 100 x 75"; field.sizeDelta=new Vector2(100,75); field.anchoredPosition=Vector2.zero;
            field.GetComponent<Image>().color=new Color32(32,57,94,255);
            var cells=new Image[36];
            for(int i=0;i<cells.Length;i++) cells[i]=Panel("Cell "+i,field,Vector2.zero,Vector2.one,Color.white);
            var cursor=Rect("Selection border",field,Vector2.zero,Vector2.one);
            for(int i=0;i<4;i++)
            {
                bool vertical=i<2;
                float side=i%2;
                var edge=Panel("Edge "+i,cursor,Vector2.zero,Vector2.zero,new Color32(253,238,208,255)).rectTransform;
                edge.anchorMin=vertical ? new Vector2(side,0) : new Vector2(0,side);
                edge.anchorMax=vertical ? new Vector2(side,1) : new Vector2(1,side);
                edge.pivot=vertical ? new Vector2(side,.5f) : new Vector2(.5f,side);
                edge.sizeDelta=vertical ? Vector2.right : Vector2.up;
            }
            var view=game.GetComponent<DeadPixelView>();
            if(view==null) view=game.gameObject.AddComponent<DeadPixelView>();
            view.Configure(game,cells,cursor);
            BuildPuzzleTimer(game.GetComponent<MiniGameScreenUI>());
        }

        // CRT에서 중앙이 더 높게 보이므로 시간 바를 위에서 7픽셀에 두어 하트와 목표 숫자의 중심에 맞춥니다.
        public static void BuildPuzzleTimer(MiniGameScreenUI screen)
        {
            Sprite Load(string name) => AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Art/Sprites/08_dance/timer_"+name+".png");
            var track=Panel("Time track",screen.field,new Vector2(0,30.5f),new Vector2(40,2),Color.white);
            track.sprite=Load("track"); track.type=Image.Type.Tiled;
            var fill=Panel("Time fill",track.transform,Vector2.zero,track.rectTransform.sizeDelta,Color.white);
            fill.sprite=Load("fill"); fill.type=Image.Type.Tiled;
            var rect=fill.rectTransform;
            rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,.5f);
            rect.anchoredPosition=Vector2.zero;
            screen.pixelBarFill=rect;
            if(screen.progressDigits?.Length>0) screen.pixelCounter=MiniGameScreenUI.PixelCounter.Objective;
        }

        // 원본 타자의 세 자세는 같은 60×57 틀을 공유해 홈 플레이트에 발을 고정한 채 교체합니다.
        public static void BuildBaseballField(BaseballGame game, RectTransform field, TMP_FontAsset font)
        {
            Sprite Load(string name) => AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Art/Sprites/13_baseball/13_"+name+".png");
            Image Layer(string name, Sprite sprite, Vector2 center)
            {
                var image=Panel(name,field,center,sprite.rect.size,Color.white);
                image.sprite=sprite;
                return image;
            }
            field.name="Playfield 100 x 75"; field.sizeDelta=new Vector2(100,75); field.anchoredPosition=Vector2.zero;
            var background=field.GetComponent<Image>();
            background.sprite=Load("background"); background.color=Color.white;

            var ready=Load("player_ready");
            var player=Layer("Batter",ready,new Vector2(-20,-9));
            // 같은 Canvas에서 타자 다음에 타격존을 그리고 공을 맨 앞에 놓습니다.
            float zoneX=(float)(BaseballModel.StrikeCenterX/BaseballModel.UnitsPerPixel)-50;
            Layer("Strike zone",Load("strikezone"),new Vector2(zoneX,37.5f-BaseballView.StrikeCenterY));
            var ball=Load("ball");
            var pitch=Layer("Pitched ball",ball,Vector2.zero);
            var hitBall=Layer("Hit ball",ball,Vector2.zero);
            var counter=Label("Hit count",field,font,"0/7",new Vector2(39,32.5f),new Vector2(18,8),5,Color.white);
            var view=game.GetComponent<BaseballView>();
            if(view==null) view=game.gameObject.AddComponent<BaseballView>();
            view.Configure(game,player,pitch,hitBall,ready,Load("player_swing"),Load("player_swingafter"),counter);
        }

        // 원본 100×75 좌표에 수면 장면과 포획 트랙을 배치합니다. 별도 배율은 공통 픽셀 필드가 처리합니다.
        public static void BuildFishingField(FishingGame game, RectTransform field, TMP_FontAsset font)
        {
            Sprite Load(string name) => AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Art/Sprites/11_fishing/11_"+name+".png");
            Image At(string name, Sprite sprite, int x, int y)
            {
                var size=sprite.rect.size;
                var image=Panel(name,field,new Vector2(x+size.x/2-50,37.5f-y-size.y/2),size,Color.white);
                image.sprite=sprite;
                return image;
            }
            field.name="Playfield 100 x 75"; field.sizeDelta=new Vector2(100,75); field.anchoredPosition=Vector2.zero;
            var background=field.GetComponent<Image>();
            background.sprite=Load("background"); background.color=Color.white;
            var underwater=Load("fish_underwater");
            var waterFish=At("Underwater fish",underwater,25,41);
            var waveSmall=Load("float_wave_animation_01");
            var wave=At("Ripple",waveSmall,18,27);
            var release=Load("float_release");
            var line=At("Fishing line",release,23,1);
            // 찌의 불투명 영역 중심에 맞추고 낚싯줄보다 앞에 그립니다.
            var shadow=At("Float shadow",Load("float_shadow"),29,31);
            At("Capture track",Load("fishing_bar_track"),66,11);
            At("Progress track",Load("success_bar_track"),77,11);
            var capture=At("Capture zone",Load("fishing_player"),68,32);
            var marker=At("Fish marker",Load("fishing_fish"),67,22);
            var fill=At("Capture progress",Load("success_bar_fill"),78,37);
            // 아래쪽을 고정하고 원본 픽셀을 반복해 포획률만큼 세로로 채웁니다.
            fill.type=Image.Type.Tiled;
            fill.rectTransform.pivot=new Vector2(.5f,0);
            fill.rectTransform.anchoredPosition=new Vector2(28,-27.5f);
            var timer=Label("Fishing time",field,font,"10.0",new Vector2(38,33),new Vector2(22,7),5,Color.white);
            var view=game.GetComponent<FishingView>();
            if(view==null) view=game.gameObject.AddComponent<FishingView>();
            view.Configure(game,capture,marker,fill,waterFish,line,wave,shadow,release,Load("float_stress"),waveSmall,
                Load("float_wave_animation_02"),underwater,Load("fish_caught"),timer);
        }

        // 100×75 필드에 원본 크기로 배치합니다. 그림자를 먼저 그려 바구니와 겹칠 때 자연스럽게 가려지게 합니다.
        public static void BuildTomatoField(TomatoGame game, RectTransform field, TMP_FontAsset font)
        {
            Sprite Load(string name) => AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Art/Sprites/15_tomato/15_"+name+".png");
            Image Layer(string name, Sprite sprite)
            {
                var image=Panel(name,field,Vector2.zero,sprite.rect.size,Color.white);
                image.sprite=sprite;
                return image;
            }

            field.name="Playfield 100 x 75"; field.sizeDelta=new Vector2(100,75); field.anchoredPosition=Vector2.zero;
            var background=field.GetComponent<Image>();
            background.sprite=Load("background"); background.color=Color.white;
            var shadow=Load("shadow");
            var fruit=Load("tomato");
            var stone=Load("rock");
            // 기존 물체 슬롯 수를 유지해 낙하물과 그림자를 재사용합니다.
            var shadows=new Image[4];
            var items=new Image[shadows.Length];
            for(int i=0;i<shadows.Length;i++) shadows[i]=Layer("Ground shadow "+i,shadow);
            var basket=Layer("Basket",Load("player_basket"));
            for(int i=0;i<items.Length;i++) items[i]=Layer("Falling item "+i,fruit);
            var counter=Label("Catch count",field,font,"0/18",new Vector2(39,32.5f),new Vector2(18,8),5,Color.white);
            var view=game.GetComponent<TomatoView>();
            if(view==null) view=game.gameObject.AddComponent<TomatoView>();
            view.Configure(game,basket.rectTransform,items,shadows,fruit,stone,counter);
        }

        // 벽과 도시가 그려진 원본 배경 위에 바람, 종이비행기, 풍향 표시 순서로 그립니다.
        public static void BuildGustField(GustGame game, RectTransform field, TMP_FontAsset font)
        {
            Sprite Load(string name) => AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Art/Sprites/16_wind/16_"+name+".png");
            Image Layer(string name, Sprite sprite)
            {
                var image=Panel(name,field,Vector2.zero,sprite.rect.size,Color.white);
                image.sprite=sprite;
                return image;
            }

            field.name="Playfield 100 x 75"; field.sizeDelta=new Vector2(100,75); field.anchoredPosition=Vector2.zero;
            var background=field.GetComponent<Image>();
            background.sprite=Load("background"); background.color=Color.white;
            var longStreak=Load("wind_effect_1");
            var curledStreak=Load("wind_effect_2");
            var streaks=new Image[10];
            for(int i=0;i<streaks.Length;i++) streaks[i]=Layer("Wind streak "+i,longStreak);
            var plane=Layer("Paper plane",Load("player"));
            var left=Load("wind_left_alert");
            var right=Load("wind_right_alert");
            var arrow=Layer("Wind direction",left);
            var timer=Label("Gust time",field,font,"18.0",new Vector2(27,32.5f),new Vector2(22,8),5,Color.white);
            var warning=Label("Gust warning",field,font,"",new Vector2(-13,-29),new Vector2(26,9),6,Color.yellow);
            var view=game.GetComponent<GustView>();
            if(view==null) view=game.gameObject.AddComponent<GustView>();
            view.Configure(game,plane.rectTransform,arrow,streaks,left,right,longStreak,curledStreak,timer,warning);
        }

        // 전용 정적 한글 폰트만 생성해 공용 폰트와 다른 미니게임 에셋에 영향을 주지 않습니다.
        // 씬을 다시 생성할 때도 원화에 맞춘 안내와 결과 글자를 포함합니다.
        private static TMP_FontAsset CreateFont(string instructions, string artPath)
        {
            string path = artPath + "/UI SDF.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path); if (existing != null) return existing;
            var source = AssetDatabase.LoadAssetAtPath<Font>("Assets/TextMesh Pro/Resources/SpoqaHanSansNeo-Regular.ttf");
            var font = TMP_FontAsset.CreateFontAsset(source, 64, 6, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, false);
            string chars = new string(Enumerable.Range(32, 95).Select(x => (char)x).ToArray()) + instructions +
                "야구 낚시 강풍 버티기 토마토 받기 밝은 칸 찾기 불량 화소 타격 포획 버틴 시간 받은 찾음 남은 시간 초 왼쪽으로 부는 바람 이동 일시정지 확인 선택 연타 타이밍이 빗나갔습니다 너무 일찍 휘둘렀습니다 공을 놓쳤습니다 7번 모두 타격했습니다 포획 성공 시간 초과 6초 동안 버텼습니다 벽에 부딪혔습니다 토마토 7개를 모두 받았습니다 돌을 받았습니다 토마토를 놓쳤습니다 15개 모두 찾았습니다 틀렸습니다 공 중심이 초록 원 안에 있을 때 누르세요 영역 안에 물고기를 유지하세요 너무 많이 눌러도 오른쪽 벽에 부딪힙니다 빨간 토마토는 받고 회색 돌은 피하세요 색이 밝은 한 칸을 찾아 확인하세요" +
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
