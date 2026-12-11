using System.Linq;
using GE.MiniGames;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

// 화면 바깥에 안전 여백만 더합니다. 원본 이미지 크기·게임 좌표·CRT 셰이더는 수정하지 않습니다.
public static class MiniGamePresentationFixer
{
    [MenuItem("Tools/Mini Games/Apply safe frame and result fixes")]
    public static void Apply()
    {
        for(int n=1;n<=18;n++)
        {
            var scene=EditorSceneManager.OpenScene($"Assets/Scenes/MiniGame{n:00}.unity");
            var ui=Object.FindFirstObjectByType<MiniGameScreenUI>();
            var safe=ui.surface.Find("Safe frame") as RectTransform;
            if(safe==null)
            {
                // 내부 컨테이너를 만들고 아래 공통 앵커 설정으로 실제 게임기 표시 영역에 맞춥니다.
                safe=new GameObject("Safe frame",typeof(RectTransform)).GetComponent<RectTransform>(); safe.gameObject.layer=5;
                safe.SetParent(ui.surface,false); safe.anchorMin=safe.anchorMax=safe.pivot=Vector2.one*.5f; safe.sizeDelta=new Vector2(960,720);
                var strip=ui.surface.Find("Instruction strip"); ui.playArea.SetParent(safe,false); strip.SetParent(safe,false);
            }
            // 4:3 기준 화면을 유지하고 실제 게임기 안에서 가로·세로를 같은 배율로 확대합니다.
            safe.anchorMin=safe.anchorMax=safe.pivot=Vector2.one*.5f; safe.anchoredPosition=Vector2.zero; safe.sizeDelta=new Vector2(960,720);
            ConfigureStart(ui,n);
            ui.surface.GetComponent<CanvasScaler>().referenceResolution=new Vector2(1040,780);
            var background=ui.surface.GetComponent<Image>(); if(background==null) background=ui.surface.gameObject.AddComponent<Image>();
            background.color=new Color(.025f,.05f,.05f,1); background.raycastTarget=false;
            foreach(var heart in ui.hearts) heart.gameObject.SetActive(false);
            var artwork=ui.game.GetComponent<MiniGameArtworkUI>(); var binding=new SerializedObject(artwork);
            var canvas=(Canvas)binding.FindProperty("canvas").objectReferenceValue;
            canvas.GetComponent<CanvasScaler>().referenceResolution=new Vector2(1040,780);
            // 픽셀 필드가 설치된 좌우 분류 씬은 저장된 원본 크기와 버튼 배치를 유지합니다.
            if(n==3 && !ui.usePixelField) RestoreSorting(ui);
            Canvas.ForceUpdateCanvases(); ui.Refresh(); EditorSceneManager.SaveScene(scene);
        }
        var main=EditorSceneManager.OpenScene("Assets/Scenes/MainGame.unity");
        var hud=Object.FindFirstObjectByType<MainGameArtworkHUD>(); var data=new SerializedObject(hud);
        var life=(GameObject)data.FindProperty("lifeRoot").objectReferenceValue;
        life.GetComponentInParent<CanvasScaler>().referenceResolution=new Vector2(1040,780);
        foreach(var text in life.GetComponentsInChildren<TMP_Text>(true)) text.gameObject.SetActive(false);
        var manager=new SerializedObject(hud.GetComponent<MiniGameManager>());
        var gameOver=(GameObject)manager.FindProperty("gameOverOverlay").objectReferenceValue;
        var fail=gameOver.transform.Find("FAIL artwork"); if(fail!=null) fail.gameObject.SetActive(false);
        // FAIL은 각 미니게임 실패에만 사용하고, 전체 종료는 별도의 GAME OVER 표제로 구분합니다.
        var title=gameOver.transform.Find("Session game over");
        if(title==null)
        {
            var rect=new GameObject("Session game over",typeof(RectTransform)).GetComponent<RectTransform>(); rect.SetParent(gameOver.transform,false);
            rect.gameObject.layer=5; rect.anchorMin=rect.anchorMax=Vector2.one*.5f; rect.anchoredPosition=new Vector2(0,100); rect.sizeDelta=new Vector2(600,90);
            var label=rect.gameObject.AddComponent<TextMeshProUGUI>(); label.font=((TMP_Text)data.FindProperty("gameOverReason").objectReferenceValue).font;
            label.text="GAME OVER"; label.fontSize=48; label.alignment=TextAlignmentOptions.Center; label.raycastTarget=false;
        }
        EditorSceneManager.SaveScene(main); AssetDatabase.SaveAssets(); Debug.Log("PRESENTATION_FIXES_APPLIED");
    }
    // 목표 숫자는 모델 Target과 공유하고 강풍 조작은 A/D로 안내합니다. 분류 대상과 회피 횟수를 시작 화면에도 명시합니다.
    static void ConfigureStart(MiniGameScreenUI ui,int number)
    {
        // 다시 설치해도 씬과 같은 원화 이름과 목표가 보이도록 실제 플레이 대상을 사용합니다.
        string[] titles={"","스네이크","물고기 헤엄치기","좌우 분류","장애물 달리기","길 건너기","날치 잡기","BOMB","DANCE","128 만들기","중심잡기","낚시","안전지대","야구","박스 쌓기","토마토 받기","강풍 버티기","파리잡기","밝은 칸 찾기"};
        string[] goals={"","사과 {0}개 먹기","해초 {0}쌍 통과","곰 인형과 로봇 {0}개 분류","바위와 새를 피해 깃발까지 달리기","달팽이를 피해 {0}칸 건너기","갈매기로 날치 {0}마리 잡기","순서대로 전선 {0}개 절단","{0}라운드 완료","{0} 타일 만들기",$"물건 {{0}}개가 올라오면 {GE.MiniGames.Rope.RopeModel.HoldSeconds}초 더 버티기","물고기 포획 {0}% 달성","우주선으로 광선 {0}회 피하기","공 {0}번 연속 타격","박스 {0}개 쌓기","돌을 피해 토마토 {0}개 받기","벽에 닿지 않고 {0}초 버티기","파리 {0}마리 잡기","18초 안에 더 밝은 칸 {0}번 찾기"};
        // 강풍은 키를 새로 누를 때마다 이동하는 조작을 안내합니다.
        string[] controls={"","WASD 방향 전환","SPACE 헤엄","A 곰 / D 로봇 / SPACE 새 제외","SPACE 점프 / S 숙이기","WASD 이동, SPACE 전진","A/D 갈매기 이동, SPACE 연사","A/D 선택, SPACE 절단","WASD 표시 순서대로 입력","WASD 타일 밀기","A/D 균형 조절","SPACE 연타로 상승 · 중력 하강","WASD 이동","SPACE 타격","WASD 또는 SPACE 쌓기","A/D 이동","A/D 연타로 좌우 이동, STOP 시 바람 0","WASD 이동, SPACE 내려찍기","WASD 선택, SPACE 확인"};
        ui.startTitle=titles[number]; ui.startGoal=goals[number]; ui.startControls=controls[number];
        if(ui.startPanel==null)
        {
            var rect=new GameObject("Start explanation panel",typeof(RectTransform)).GetComponent<RectTransform>(); rect.SetParent(ui.playArea,false);
            rect.gameObject.layer=5; rect.anchorMin=new Vector2(.05f,.5f); rect.anchorMax=new Vector2(.95f,.5f); rect.sizeDelta=new Vector2(0,190);
            var image=rect.gameObject.AddComponent<Image>(); image.color=new Color(0,0,0,.78f); image.raycastTarget=false;
            ui.startPanel=rect.gameObject; ui.ready.rectTransform.SetParent(rect,false);
        }
        var label=ui.ready; label.rectTransform.anchorMin=Vector2.zero; label.rectTransform.anchorMax=Vector2.one;
        label.rectTransform.offsetMin=new Vector2(20,15); label.rectTransform.offsetMax=new Vector2(-20,-15);
        label.fontSizeMax=32; label.fontSizeMin=18; label.enableAutoSizing=true; label.textWrappingMode=TextWrappingModes.NoWrap; label.lineSpacing=20;
        // 정적 HUD 폰트를 수정하지 않고 시작 설명 전용 글꼴을 원본 TTF에서 한 번 생성합니다.
        const string path="Assets/MiniGames/Fonts/Start UI SDF.asset";
        var font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        if(font==null)
        {
            font=TMP_FontAsset.CreateFontAsset(AssetDatabase.LoadAssetAtPath<Font>("Assets/MiniGames/Fonts/Galmuri/Galmuri11.ttf"));
            font.name="Start UI SDF";
            font.TryAddCharacters(string.Concat(titles)+string.Concat(goals)+string.Concat(controls)+"목표: 조작: · R 시작0123456789",out var missing);
            if(!string.IsNullOrEmpty(missing)) throw new System.InvalidOperationException("Missing start glyphs: "+missing);
            font.atlasPopulationMode=AtlasPopulationMode.Static; AssetDatabase.CreateAsset(font,path);
            foreach(var texture in font.atlasTextures) AssetDatabase.AddObjectToAsset(texture,font);
            AssetDatabase.AddObjectToAsset(font.material,font);
        }
        label.font=font;
    }
    static void RestoreSorting(MiniGameScreenUI ui)
    {
        var view=ui.game.GetComponent<GE.MiniGames.Sorting.SortingView>();
        var binding=new SerializedObject(view);
        var current=(Image)binding.FindProperty("currentItem").objectReferenceValue;
        var previews=binding.FindProperty("stackCards");
        // HEAD의 원래 Content 좌표를 Playfield 로컬 좌표로 환산합니다.
        // 원래 배경은 (0,-70), 배율 1.8이고 인형 중심은 -70/-12.4/45.2였습니다.
        // 이름 검색 대신 View의 실제 참조를 옮겨 대기 인형이 숨긴 옛 Canvas에 남지 않게 합니다.
        for(int i=previews.arraySize-1;i>=0;i--)
        {
            var item=(GameObject)previews.GetArrayElementAtIndex(i).objectReferenceValue;
            var rect=(RectTransform)item.transform; rect.SetParent(ui.field,false);
            rect.anchorMin=rect.anchorMax=Vector2.one*.5f; rect.anchoredPosition=new Vector2(0,32*(i+1));
            rect.sizeDelta=new Vector2(92,92); rect.localScale=Vector3.one;
            item.SetActive(true); rect.SetSiblingIndex(0);
        }
        var card=(RectTransform)current.transform.parent;
        card.SetParent(ui.field,false); card.localScale=Vector3.one/1.8f;
        card.anchoredPosition=new Vector2(0,-20f/1.8f); current.rectTransform.anchoredPosition=new Vector2(0,20);
        current.rectTransform.sizeDelta=new Vector2(92,92); current.rectTransform.localScale=Vector3.one*1.8f;
        // 배경 Image는 부모에 그려지고, 뒤 인형→앞 인형→현재 인형 순서로 겹칩니다.
        ((GameObject)previews.GetArrayElementAtIndex(1).objectReferenceValue).transform.SetAsFirstSibling();
        card.SetAsLastSibling();
        var legend=ui.field.GetComponentsInChildren<RectTransform>(true).First(x=>x.name=="Classification legend");
        legend.gameObject.SetActive(true); var group=legend.GetComponent<CanvasGroup>(); if(group!=null) group.alpha=1;
        // 버튼도 이전 Content에서의 크기와 상대 위치를 복구하며 사물 이름 텍스트는 숨깁니다.
        legend.localScale=Vector3.one/1.8f; legend.anchoredPosition=new Vector2(0,-198f/1.8f); legend.sizeDelta=new Vector2(720,144);
        legend.GetComponent<Image>().color=Color.clear;
        string[] names={"Left box","Dummy 1","Right bottle"};
        for(int i=0;i<names.Length;i++)
        {
            var icon=legend.GetComponentsInChildren<RectTransform>(true).First(x=>x.name==names[i]);
            icon.gameObject.SetActive(true); icon.anchoredPosition=new Vector2((i-1)*230,20); icon.localScale=Vector3.one*1.8f;
        }
        foreach(var label in ui.field.GetComponentsInChildren<TMP_Text>(true)) label.enabled=false;
    }
}
