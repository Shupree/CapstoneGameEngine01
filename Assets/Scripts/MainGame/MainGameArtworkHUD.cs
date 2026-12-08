using TMPro;
using UnityEngine;
using UnityEngine.UI;
using GE.MiniGames;

// 목숨은 매니저의 실제 값을 읽기만 합니다. 차감·게임오버·재시작 책임은 기존 매니저에 남깁니다.
[DefaultExecutionOrder(450)]
public sealed class MainGameArtworkHUD : MonoBehaviour
{
    [SerializeField] private MiniGameManager manager;
    [SerializeField] private RectTransform area;
    [SerializeField] private GameObject lifeRoot;
    [SerializeField] private RawImage[] digits;
    [SerializeField] private Texture[] numbers;
    [SerializeField] private TMP_Text gameOverReason;
    [SerializeField] private RawImage[] hearts;
    [SerializeField] private Texture heartFull, heartEmpty;
    private MiniGameScreenUI activeScreen;
    public void Configure(MiniGameManager owner, RectTransform viewport, GameObject lives, RawImage[] images, Texture[] textures, TMP_Text reason)
    { manager=owner; area=viewport; lifeRoot=lives; digits=images; numbers=textures; gameOverReason=reason; }
    // 씬 설치 시 시작 목숨 수만큼 아이콘을 연결하며 원본 하트의 비율을 유지합니다.
    public void ConfigureHearts(RawImage[] images,Texture full,Texture empty)
    { hearts=images; heartFull=full; heartEmpty=empty; }
    private void LateUpdate()
    {
        if(manager==null) return;
        var rect=manager.MiniGameContentViewportRect; area.anchorMin=rect.min; area.anchorMax=rect.max;
        area.offsetMin=area.offsetMax=Vector2.zero;
        // 기존 LIFE 글자와 숫자는 재시작 후에도 다시 보이지 않게 하고, 총 목숨 하트만 유지합니다.
        foreach(var label in lifeRoot.GetComponentsInChildren<TMP_Text>(true)) label.gameObject.SetActive(false);
        foreach(var digit in digits) digit.gameObject.SetActive(false);
        lifeRoot.SetActive(!manager.IsMiniGameHidden && (manager.IsMiniGameActive || manager.IsGameOver));
        if(hearts!=null && hearts.Length>0)
        {
            for(int i=0;i<hearts.Length;i++) hearts[i].texture=i<manager.CurrentLives?heartFull:heartEmpty;
            if(activeScreen==null) activeScreen=Object.FindFirstObjectByType<MiniGameScreenUI>();
            if(activeScreen!=null)
            {
                // 고정 viewport 비율 대신 실제 게임 영역 좌표를 HUD 좌표로 변환합니다.
                // 실제 필드 왼쪽 경계에서 40px 안으로 옮겨 CRT의 둥근 모서리에도 하트가 걸리지 않게 합니다.
                var play=activeScreen.playArea;
                var camera=activeScreen.surface.GetComponent<Canvas>().worldCamera;
                // 정사각 보드처럼 필드가 더 좁은 게임도 실제 그림 왼쪽 안에 하트가 들어오도록 합니다.
                var field=activeScreen.field;
                var fieldTopLeft=play.InverseTransformPoint(field.TransformPoint(new Vector3(field.rect.xMin,field.rect.yMax,0)));
                var origin=fieldTopLeft+new Vector3(40,-28,0);
                Vector2 point=RectTransformUtility.WorldToScreenPoint(camera,play.TransformPoint(origin));
                Vector2 next=RectTransformUtility.WorldToScreenPoint(camera,play.TransformPoint(origin+Vector3.right));
                RectTransformUtility.ScreenPointToLocalPointInRectangle(area,point,null,out var local);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(area,next,null,out var localNext);
                lifeRoot.transform.localScale=Vector3.one*Vector2.Distance(local,localNext);
                ((RectTransform)lifeRoot.transform).anchoredPosition=local-new Vector2(area.rect.xMin,area.rect.yMax);
                activeScreen.SetExternalLives(true);
            }
        }
        // 사망 원인은 발각·목숨 소진 두 가지로만 구분합니다(어떤 엄마 이벤트였는지는 표시하지 않음). 글꼴은 한글이 있는 Galmuri11 SDF입니다.
        if(manager.IsGameOver) gameOverReason.text=manager.GameOverReason==EGameOverReason.LivesDepleted?"사망 원인 · 목숨 소진":"사망 원인 · 엄마에게 발각";
    }
}
