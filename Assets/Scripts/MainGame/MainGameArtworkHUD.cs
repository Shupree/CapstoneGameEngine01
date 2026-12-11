using TMPro;
using UnityEngine;
using UnityEngine.UI;
using GE.MiniGames;
using GE.Rendering;

// 목숨은 매니저의 실제 값을 읽기만 합니다. 차감·게임오버·재시작 책임은 기존 매니저에 남깁니다.
[DefaultExecutionOrder(450)]
public sealed class MainGameArtworkHUD : MonoBehaviour
{
    [SerializeField] private MiniGameManager manager;
    [SerializeField] private RectTransform area;
    [SerializeField] private GameObject lifeRoot;
    [SerializeField] private RawImage[] digits;
    [SerializeField] private Texture[] numbers;
    // 엔딩 시계도 HUD에 연결된 Common 원본을 사용해 마지막 미니게임의 종류에 의존하지 않습니다.
    public System.Collections.Generic.IReadOnlyList<Texture> CommonNumbers => numbers;
    [SerializeField] private TMP_Text gameOverReason;
    [SerializeField] private RawImage[] hearts;
    [SerializeField] private Texture heartFull, heartEmpty;
    [Tooltip("게임기 리그(Base/Main Camera/HandheldConsoleRig)입니다. 하트가 게임기 내림·떨림을 따라가게 합니다. 비우면 실행 중 찾습니다.")]
    [SerializeField] private HandheldConsoleView console;
    private MiniGameScreenUI activeScreen;
    private const float FourHeartInset = 32f;
    private const float FourHeartStride = 72f;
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
            // 난이도별 시작 목숨(쉬움 4·보통 3·어려움 1) 칸만 보이고, 그 안에서 남은 목숨을 채운 하트로 표시합니다.
            for(int i=0;i<hearts.Length;i++)
            {
                hearts[i].gameObject.SetActive(i<manager.StartingLives);
                hearts[i].texture=i<manager.CurrentLives?heartFull:heartEmpty;
            }
            if (activeScreen == null)
            {
                activeScreen = Object.FindFirstObjectByType<MiniGameScreenUI>();
                // 새 미니게임에 연결할 때 한 번만 배치합니다. 목숨을 잃어 빈 하트가 생겨도 줄이 움직이지 않습니다.
                if (activeScreen != null && manager.StartingLives == 4) ArrangeFourHearts(activeScreen);
            }
            // 게임 화면 UI가 없는 시작 안내(MiniGame00)에서는 게임기 밖에 떠 보이지 않도록 하트를 표시하지 않습니다.
            if(activeScreen==null) lifeRoot.SetActive(false);
            else
            {
                // 하트는 미니게임 화면 효과(청록 틴트) 뒤인 MainGame 오버레이에 그려 원래 색을 유지하고,
                // 게임기 화면 위 위치는 게임기 리그의 내림·떨림을 따라 매 프레임 옮겨 게임기와 함께 움직이게 합니다.
                // 고정 viewport 비율 대신 실제 게임 영역 좌표를 HUD 좌표로 변환합니다.
                var play=activeScreen.playArea;
                var camera=activeScreen.surface.GetComponent<Canvas>().worldCamera;
                // 정사각 보드처럼 필드가 더 좁은 게임도 실제 그림 왼쪽 안에 하트가 들어오도록 합니다.
                var field=activeScreen.field;
                var fieldTopLeft=play.InverseTransformPoint(field.TransformPoint(new Vector3(field.rect.xMin,field.rect.yMax,0)));
                // 공통 진행도가 없는 게임은 기존 위쪽 여백을 유지하고, 네 칸일 때만 왼쪽 여백을 줄입니다.
                var origin=fieldTopLeft+new Vector3(manager.StartingLives == 4 ? FourHeartInset : 40f,-21f,0);
                // 미니게임 카메라가 게임기 화면 텍스처로 옮겨 그리는 동안에도 텍스처가 화면과 같은 크기라 든 자세 기준 좌표가 같습니다.
                Vector2 point=RectTransformUtility.WorldToScreenPoint(camera,play.TransformPoint(origin));
                Vector2 next=RectTransformUtility.WorldToScreenPoint(camera,play.TransformPoint(origin+Vector3.right));
                // 게임기 내림·떨림을 적용하기 전에 하트의 좌상단 기준점을 진행도 중심선에 맞춥니다.
                if (TryGetProgressCenterY(activeScreen, camera, out float centerY))
                {
                    float halfHeight = hearts[0].rectTransform.rect.height * .5f * (next - point).magnitude;
                    point.y = next.y = centerY + halfHeight;
                }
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
        // 실패 유형만 제목에 표시하고, 미니게임 실패를 들킨 경우 등 상세 설명은 GameOverCauseScreen이 맡습니다.
        if (manager.IsGameOver)
        {
            string reason = manager.GameOverReason switch
            {
                EGameOverReason.LivesDepleted => "목숨 소진",
                EGameOverReason.FellAsleep => "잠들어 버림",
                _ => "엄마에게 발각"
            };
            gameOverReason.text = "실패 원인 · " + reason;
        }
    }

    // 숫자는 글자 묶음 가운데에서 실제 숫자의 높이를, 바는 채움량과 무관한 트랙의 중심을 읽습니다.
    // 18번처럼 두 종류가 함께 있으면 다른 목표형 게임과 동일하게 오른쪽 숫자를 기준으로 삼습니다.
    private static bool TryGetProgressCenterY(MiniGameScreenUI screen, Camera camera, out float centerY)
    {
        Vector2 Center(RectTransform rect) =>
            RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));

        centerY = 0f;
        Vector2 target;
        if (screen.pixelCounter != MiniGameScreenUI.PixelCounter.None)
            target = new Vector2(Center(screen.progressBackground).x, Center(screen.progressDigits[0].rectTransform).y);
        else if (screen.pixelBarFill != null)
            target = Center((RectTransform)screen.pixelBarFill.parent);
        else return false;

        centerY = target.y;
        if (camera == null || !camera.TryGetComponent<RetroScreenCamera>(out var retro)
            || !retro.TryResolve(null, out var settings) || settings.curvature <= 0f) return true;

        // RetroScreen.shader의 Curve는 출력 위치에서 원본을 찾습니다. 반대로 원본 진행도가 보일 위치를
        // 구해야 곡률을 거치지 않는 오버레이 하트와 화면 해상도에 관계없이 같은 높이가 됩니다.
        Rect view = camera.pixelRect;
        if (view.width <= 0f || view.height <= 0f) return true;
        Vector2 offset = target - view.center;
        Vector2 uv = new Vector2(2f * offset.x / view.width, 2f * offset.y / view.height);
        float k = settings.curvature;
        float radial = k * uv.sqrMagnitude;
        float scale = 1f;
        for (int i = 0; i < 3; i++)
        {
            float term = radial * scale * scale;
            scale -= (scale * (1f + term) - (1f + 2f * k)) / (1f + 3f * term);
        }
        centerY = view.center.y + offset.y * scale;
        return true;
    }

    // 하트 크기는 그대로 두고 네 칸의 간격만 좁힙니다. HUD 단위를 실제 필드 픽셀로 바꿔 바 앞에 두 픽셀을 비웁니다.
    private void ArrangeFourHearts(MiniGameScreenUI screen)
    {
        for (int i = 0; i < hearts.Length; i++)
            hearts[i].rectTransform.anchoredPosition = Vector2.right * (i * FourHeartStride);

        if (screen.pixelBarFill == null || hearts.Length < 4) return;
        var track = (RectTransform)screen.pixelBarFill.parent;
        var field = screen.field.rect;
        var last = hearts[3].rectTransform;
        float right = FourHeartInset + last.anchoredPosition.x + last.rect.xMax;
        float leftLimit = field.xMin + Mathf.Ceil(right * field.width / screen.playArea.rect.width + 2f);
        float start = track.anchoredPosition.x + track.rect.xMin;
        if (start >= leftLimit) return;

        // 18번은 오른쪽 목표 숫자도 있으므로 시간 바의 중심을 유지합니다. 나머지는 길이를 유지한 채 옮깁니다.
        if (screen.pixelCounter == MiniGameScreenUI.PixelCounter.Objective)
        {
            track.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 2f * (track.anchoredPosition.x - leftLimit));
            screen.Refresh();
        }
        else track.anchoredPosition += Vector2.right * (leftLimit - start);
    }
}
