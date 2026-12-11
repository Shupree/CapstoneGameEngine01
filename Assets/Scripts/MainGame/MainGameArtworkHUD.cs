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
    [Tooltip("게임기 리그(Base/Main Camera/HandheldConsoleRig)입니다. 하트가 게임기 내림·떨림을 따라가게 합니다. 비우면 실행 중 찾습니다.")]
    [SerializeField] private HandheldConsoleView console;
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
        // 전환과 올클리어는 기존 카메라를 빌려 쓰지만 검은 화면 위에 하트를 겹치지 않습니다.
        bool showLives=!manager.IsGameFinished && !manager.IsShowingClearProgress && !manager.IsMiniGameHidden && (manager.IsMiniGameActive || manager.IsGameOver);
        lifeRoot.SetActive(showLives);
        if(hearts!=null && hearts.Length>0)
        {
            // 난이도별 시작 목숨(보통 4·어려움 3·하드코어 1) 칸만 보이고, 그 안에서 남은 목숨을 채운 하트로 표시합니다.
            for(int i=0;i<hearts.Length;i++)
            {
                hearts[i].gameObject.SetActive(i<manager.StartingLives);
                hearts[i].texture=i<manager.CurrentLives?heartFull:heartEmpty;
            }
            if(activeScreen==null) activeScreen=Object.FindFirstObjectByType<MiniGameScreenUI>();
            // 게임 화면 UI가 없는 시작 안내(MiniGame00)에서는 게임기 밖에 떠 보이지 않도록 하트를 표시하지 않습니다.
            if(activeScreen==null) lifeRoot.SetActive(false);
            else
            {
                // 하트는 미니게임 화면 효과(청록 틴트) 뒤인 MainGame 오버레이에 그려 원래 색을 유지하고,
                // 게임기 화면 위 위치는 게임기 리그의 내림·떨림을 따라 매 프레임 옮겨 게임기와 함께 움직이게 합니다.
                // 고정 viewport 비율 대신 실제 게임 영역 좌표를 HUD 좌표로 변환합니다.
                // 실제 필드 왼쪽 경계에서 40px 안으로 옮겨 CRT의 둥근 모서리에도 하트가 걸리지 않게 합니다.
                var play=activeScreen.playArea;
                var camera=activeScreen.surface.GetComponent<Canvas>().worldCamera;
                // 정사각 보드처럼 필드가 더 좁은 게임도 실제 그림 왼쪽 안에 하트가 들어오도록 합니다.
                var field=activeScreen.field;
                var fieldTopLeft=play.InverseTransformPoint(field.TransformPoint(new Vector3(field.rect.xMin,field.rect.yMax,0)));
                var origin=fieldTopLeft+new Vector3(40,-28,0);
                // 미니게임 카메라가 게임기 화면 텍스처로 옮겨 그리는 동안에도 텍스처가 화면과 같은 크기라 든 자세 기준 좌표가 같습니다.
                Vector2 point=RectTransformUtility.WorldToScreenPoint(camera,play.TransformPoint(origin));
                Vector2 next=RectTransformUtility.WorldToScreenPoint(camera,play.TransformPoint(origin+Vector3.right));
                if(console==null) console=Object.FindFirstObjectByType<HandheldConsoleView>();
                if(console!=null) { point=console.RestToCurrentScreenPoint(point); next=console.RestToCurrentScreenPoint(next); }
                // 게임기를 끝까지 내려 감춘 동안(발각·목숨 소진 연출의 강제 내림)에는 하트도 함께 감춥니다.
                if(console!=null && console.LoweredAmount>=1f) lifeRoot.SetActive(false);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(area,point,null,out var local);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(area,next,null,out var localNext);
                // 게임기가 기울면 하트 줄도 같은 각도로 돌리고, 멀어지면 같은 비율로 줄입니다.
                Vector2 axis=localNext-local;
                lifeRoot.transform.localScale=Vector3.one*axis.magnitude;
                lifeRoot.transform.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(axis.y,axis.x)*Mathf.Rad2Deg);
                ((RectTransform)lifeRoot.transform).anchoredPosition=local-new Vector2(area.rect.xMin,area.rect.yMax);
                activeScreen.SetExternalLives(true);
            }
        }
        // 사망 원인은 발각·목숨 소진·잠듦으로만 구분합니다(어떤 엄마 이벤트였는지는 표시하지 않음). 글꼴은 한글이 있는 Galmuri11 SDF입니다.
        if(manager.IsGameOver) gameOverReason.text=manager.GameOverReason==EGameOverReason.LivesDepleted?"사망 원인 · 목숨 소진":
            manager.GameOverReason==EGameOverReason.FellAsleep?"사망 원인 · 잠들어 버림":"사망 원인 · 엄마에게 발각";
    }
}
