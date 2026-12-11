using System;
using System.Linq;
using GE.MiniGames;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

// 프로젝트의 4:3(960×720) 디자인에 맞춰 기존 필드와 View 참조를 유지하고 표시 배치를 통일합니다. 게임 규칙/목록은 변경하지 않습니다.
public static class MiniGameScreenInstaller
{
    // 공통 HUD와 중심잡기 카운트다운이 같은 숫자 텍스처를 사용합니다.
    const string Art="Assets/_Art/Sprites/Common/ui_2d_";
    static Texture Tex(string name)=>AssetDatabase.LoadAssetAtPath<Texture>(Art+name+".png");
    static RectTransform Rect(string name,Transform parent,Vector2 size)
    {
        var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(parent,false);
        r.gameObject.layer=5; r.anchorMin=r.anchorMax=r.pivot=Vector2.one*.5f; r.sizeDelta=size; return r;
    }
    static RawImage Image(string name,Transform parent,Texture texture,Vector2 anchor,Vector2 position,float height)
    {
        var r=Rect(name,parent,new Vector2(height*texture.width/texture.height,height)); r.anchorMin=r.anchorMax=anchor;
        r.pivot=anchor; r.anchoredPosition=position; var image=r.gameObject.AddComponent<RawImage>(); image.texture=texture; image.raycastTarget=false; return image;
    }
    static TMP_Text Label(string name,Transform parent,TMP_FontAsset font,string text,Vector2 size)
    {
        var label=Rect(name,parent,size).gameObject.AddComponent<TextMeshProUGUI>(); label.font=font; label.text=text;
        label.fontSize=20; label.alignment=TextAlignmentOptions.Center; label.raycastTarget=false;
        label.enableAutoSizing=true; label.fontSizeMin=12; label.fontSizeMax=20; label.textWrappingMode=TextWrappingModes.NoWrap; return label;
    }
    static void Hide(GameObject go)
    {
        var g=go.GetComponent<CanvasGroup>(); if(g==null) g=go.AddComponent<CanvasGroup>();
        g.alpha=0; g.blocksRaycasts=false; g.interactable=false;
    }
    // 한 줄 설명은 모델 목표값과 현재 입력(A/D 연타 이동)을 사용합니다. 분류는 곰·로봇만, 안전지대는 회피 횟수로 안내합니다.
    static string Instructions(int n,int target)
    {
        // 초기 레이아웃에서도 최종 설명 패널과 동일한 게임 대상을 안내합니다.
        string[] lines={"",$"WASD 방향 전환 · 사과 {target}개 먹기",$"SPACE 헤엄 · 해초 {target}쌍 통과",$"A 곰 / D 로봇 / SPACE 새 제외 · 곰·로봇 {target}개",
            $"SPACE 점프 / S 숙이기 · 깃발까지 달리기",$"WASD 이동 · 달팽이를 피해 {target}칸 건너기",$"A/D 갈매기 이동 · SPACE 연사 · 날치 {target}마리 잡기",
            $"A/D 선택 · SPACE 절단 · 순서대로 전선 {target}개 자르기",$"WASD 순서대로 입력 · {target}라운드 완료",$"WASD 합치기 · {target} 타일 만들기",
            $"A/D 균형 조절 · 물건 {target}개 · {GE.MiniGames.Rope.RopeModel.HoldSeconds}초 버티기",$"SPACE 연타로 상승 · 중력 하강 · 물고기 포획 {target}%",$"WASD 이동 · 우주선으로 광선 {target}회 피하기",
            $"SPACE 타격 · 타격존에 맞춰 {target}번 치기",$"WASD 또는 SPACE 쌓기 · 박스 {target}개 쌓기",$"A/D 이동 · 돌을 피해 토마토 {target}개 받기",
            $"A/D 연타 · STOP 시 바람 0 · {target}초 생존",$"WASD 이동 · SPACE 잡기 · 파리 {target}마리 잡기",$"WASD 선택 · SPACE 확인 · 밝은 칸 {target}번 찾기"};
        return lines[n];
    }
    [MenuItem("Tools/Mini Games/Unify screen layout")]
    public static void Install()
    {
        foreach(string name in new[]{"heart_full","heart_empty","slash"})
        {
            var importer=AssetImporter.GetAtPath(Art+name+".png") as TextureImporter;
            if(importer==null) throw new InvalidOperationException("Missing artwork: "+name);
            importer.mipmapEnabled=false; importer.filterMode=FilterMode.Point; importer.textureCompression=TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency=true; importer.SaveAndReimport();
        }
        for(int n=1;n<=18;n++) InstallMini(n);
        InstallMain(); MiniGamePresentationFixer.Apply(); AssetDatabase.SaveAssets(); Debug.Log("UNIFIED_SCREEN_INSTALLED");
    }
    static void InstallMini(int number)
    {
        var scene=EditorSceneManager.OpenScene($"Assets/Scenes/MiniGame{number:00}.unity");
        var objects=scene.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<Transform>(true)).ToArray();
        var game=objects.Select(x=>x.GetComponent<MiniGameController>()).First(x=>x!=null);
        if(game.GetComponent<MiniGameScreenUI>()!=null) return;
        var field=(RectTransform)objects.First(x=>x.name==(number==1?"Board":"Playfield") || (number!=1 && x.name.StartsWith("Playfield ")));
        var oldCanvas=field.GetComponentInParent<Canvas>(); var camera=oldCanvas.worldCamera;
        var art=game.GetComponent<MiniGameArtworkUI>(); var binding=new SerializedObject(art);
        var legacy=(CanvasGroup)binding.FindProperty("legacy").objectReferenceValue;
        var font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/MiniGames/Fonts/Screen UI SDF.asset");
        if(font==null)
        {
            // 공용 원본 글꼴에서 이번 안내에 필요한 글자만 별도 생성하여 기존 폰트 에셋은 변경하지 않습니다.
            font=TMP_FontAsset.CreateFontAsset(AssetDatabase.LoadAssetAtPath<Font>("Assets/MiniGames/Fonts/Galmuri/Galmuri11.ttf"));
            font.name="Screen UI SDF";
            font.TryAddCharacters(string.Concat(Enumerable.Range(1,18).Select(i=>Instructions(i,1234567890)))+"R 시작남은 시간.초%",out var missing);
            if(!string.IsNullOrEmpty(missing)) throw new InvalidOperationException("Missing glyphs: "+missing);
            font.atlasPopulationMode=AtlasPopulationMode.Static;
            AssetDatabase.CreateAsset(font,"Assets/MiniGames/Fonts/Screen UI SDF.asset");
            foreach(var texture in font.atlasTextures) AssetDatabase.AddObjectToAsset(texture,font);
            AssetDatabase.AddObjectToAsset(font.material,font);
        }
        // 좌우 분류의 게임 물체는 배경의 형제이므로 함께 옮겨 실제 게임이 숨겨지지 않게 합니다.
        if(number==3)
        {
            foreach(string name in new[]{"Current card","Stack back 1","Stack back 2","Classification legend"})
            {
                var item=objects.FirstOrDefault(x=>x.name==name) as RectTransform;
                if(item!=null && !item.IsChildOf(field)) { var p=item.anchoredPosition-field.anchoredPosition; item.SetParent(field,false); item.anchoredPosition=p; }
            }
        }
        Hide(oldCanvas.gameObject);
        var root=Rect("Unified screen",game.transform,new Vector2(960,720));
        var canvas=root.gameObject.AddComponent<Canvas>(); canvas.renderMode=RenderMode.ScreenSpaceCamera; canvas.worldCamera=camera;
        canvas.planeDistance=5; canvas.sortingOrder=10;
        var scaler=root.gameObject.AddComponent<CanvasScaler>(); scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution=new Vector2(960,720); scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
        var area=Rect("Game area",root,Vector2.zero); area.anchorMin=new Vector2(0,48f/720); area.anchorMax=Vector2.one; area.offsetMin=area.offsetMax=Vector2.zero;
        field.SetParent(area,false); field.anchorMin=field.anchorMax=field.pivot=Vector2.one*.5f; field.anchoredPosition=Vector2.zero;
        field.localScale=new Vector3(960/field.rect.width,672/field.rect.height,1);
        if(field.GetComponent<RectMask2D>()==null) field.gameObject.AddComponent<RectMask2D>();
        // 필드 안에 있던 제목/중복 진행도만 숨깁니다. 타이머, 방향 키, 전선 기호 등 플레이 정보는 보존합니다.
        foreach(var t in field.GetComponentsInChildren<Transform>(true))
            if(new[]{"Index","Title","Progress track","Distance percentage","Lives","Progress","Status","Round","Mission","Capture percent","Classification legend"}.Contains(t.name)) Hide(t.gameObject);
        // 내부 상태 패널은 계속 입력을 처리하되 기존 제목/번호 화면은 표시하지 않습니다.
        if(legacy.transform.IsChildOf(field)) { var wrapper=Rect("Hidden legacy state",oldCanvas.transform,Vector2.zero); legacy.transform.SetParent(wrapper,false); }
        var ui=game.gameObject.AddComponent<MiniGameScreenUI>(); ui.game=game; ui.surface=root; ui.field=field; ui.playArea=area;
        ui.numbers=Enumerable.Range(0,10).Select(i=>Tex(i.ToString())).ToArray(); ui.slash=Tex("slash"); ui.heartFull=Tex("heart_full"); ui.heartEmpty=Tex("heart_empty");
        // 밝은 배경에서도 흰 숫자가 읽히도록 레퍼런스와 같은 반투명 바탕을 둡니다.
        ui.progressBackground=Rect("Progress background",area,new Vector2(300,72));
        ui.progressBackground.anchorMin=ui.progressBackground.anchorMax=ui.progressBackground.pivot=Vector2.one;
        ui.progressBackground.anchoredPosition=new Vector2(-10,-10);
        ui.progressBackground.gameObject.AddComponent<Image>().color=new Color(0,0,0,.65f);
        ui.progressDigits=Enumerable.Range(0,16).Select(i=>Image("Progress digit "+i,area,Tex("0"),Vector2.one,new Vector2(-18-i*25,-18),28)).ToArray();
        ui.hearts=new[]{Image("Standalone heart",area,Tex("heart_full"),new Vector2(0,1),new Vector2(18,-18),64)};
        var strip=Rect("Instruction strip",root,Vector2.zero); strip.anchorMin=Vector2.zero; strip.anchorMax=new Vector2(1,48f/720); strip.offsetMin=strip.offsetMax=Vector2.zero;
        strip.gameObject.AddComponent<Image>().color=new Color(.025f,.05f,.05f,1);
        var help=Label("Controls and objective",strip,font,Instructions(number,game.Target),new Vector2(920,30));
        // 화면 하단의 CRT/프레임 잘림을 피하도록 안내 줄 아래에 12px 안전 여백을 둡니다.
        help.rectTransform.anchorMin=Vector2.zero; help.rectTransform.anchorMax=Vector2.one; help.rectTransform.offsetMin=new Vector2(16,12); help.rectTransform.offsetMax=new Vector2(-16,-4);
        ui.timer=Label("Remaining time",area,font,"",new Vector2(400,40));
        ui.timer.rectTransform.anchorMin=ui.timer.rectTransform.anchorMax=new Vector2(.5f,1); ui.timer.rectTransform.anchoredPosition=new Vector2(0,-36);
        // DANCE의 제한 시간은 새 진행 숫자와 겹치지 않도록 중앙 HUD로 옮깁니다.
        if(number==8)
        {
            var clock=field.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(x=>x.name=="Timer");
            if(clock!=null) { clock.rectTransform.SetParent(area,false); clock.rectTransform.localScale=Vector3.one;
                clock.rectTransform.anchorMin=clock.rectTransform.anchorMax=new Vector2(.5f,1);
                clock.rectTransform.anchoredPosition=new Vector2(0,-36); clock.rectTransform.sizeDelta=new Vector2(220,44); clock.fontSize=24; }
        }
        ui.ready=Label("Start hint",area,font,"R 시작",new Vector2(300,70)); ui.ready.fontSizeMax=36;
        // 결과 화면도 동일한 캔버스 비율을 사용하고 뒤의 실제 게임 화면이 보이게 합니다.
        var resultCanvas=(Canvas)binding.FindProperty("canvas").objectReferenceValue;
        resultCanvas.GetComponent<CanvasScaler>().referenceResolution=new Vector2(960,720);
        var panel=(GameObject)binding.FindProperty("panel").objectReferenceValue;
        panel.GetComponent<Image>().color=new Color(0,0,0,.35f);
        Canvas.ForceUpdateCanvases(); ui.Refresh();
        EditorSceneManager.SaveScene(scene);
    }
    static void InstallMain()
    {
        var scene=EditorSceneManager.OpenScene("Assets/Scenes/MainGame.unity");
        var hud=Object.FindFirstObjectByType<MainGameArtworkHUD>(); var binding=new SerializedObject(hud);
        var life=(GameObject)binding.FindProperty("lifeRoot").objectReferenceValue;
        foreach(Transform child in life.transform) child.gameObject.SetActive(false);
        var manager=hud.GetComponent<MiniGameManager>(); var data=new SerializedObject(manager);
        // 일시정지에서도 게임 화면이 비쳐 보이도록 기존 패널의 배경 농도만 조정합니다.
        var pause=(RectTransform)data.FindProperty("miniGamePauseOverlay").objectReferenceValue;
        var tint=pause.GetComponent<Image>(); if(tint!=null) tint.color=new Color(0,0,0,.35f);
        // 난이도별 시작 목숨(보통·어려움·하드코어) 중 가장 많은 수만큼 하트를 둡니다. 실행 중에는 HUD가 그 난이도 칸만 보입니다.
        int count=Mathf.Max(data.FindProperty("startingLives").intValue,Mathf.Max(data.FindProperty("hardStartingLives").intValue,data.FindProperty("hardcoreStartingLives").intValue));
        var rect=(RectTransform)life.transform; rect.anchoredPosition=new Vector2(18,-18); rect.sizeDelta=new Vector2(count*76,64);
        var hearts=Enumerable.Range(0,count).Select(i=>Image("Heart "+i,life.transform,Tex("heart_full"),new Vector2(0,1),new Vector2(i*76,0),64)).ToArray();
        hud.ConfigureHearts(hearts,Tex("heart_full"),Tex("heart_empty"));
        var canvas=life.GetComponentInParent<Canvas>(); canvas.GetComponent<CanvasScaler>().referenceResolution=new Vector2(960,720);
        EditorSceneManager.SaveScene(scene);
    }
}




