using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GE.MiniGames
{
    // 결과 판정에는 관여하지 않고 기존 상태를 그림으로 표시합니다. 기존 UI의 R 입력 경로는 유지합니다.
    [DefaultExecutionOrder(300)]
    public sealed class MiniGameArtworkUI : MonoBehaviour
    {
        [SerializeField] private MiniGameController game;
        [SerializeField] private Canvas canvas;
        [SerializeField] private GameObject panel;
        [SerializeField] private CanvasGroup legacy;
        [SerializeField] private RawImage artwork;
        [SerializeField] private Texture pass, fail, pause;
        [SerializeField] private Button retry;
        [SerializeField] private TMP_Text reason, hint;
        // 전체 진행도는 메인 매니저가 성공을 확정했을 때만 전달합니다. 로컬 목표 수치와 구분합니다.
        private string sessionProgress;
        public void SetSessionProgress(int completed, int total) { sessionProgress=$"CLEAR {completed} / {total}"; }
        public void Configure(MiniGameController owner, Canvas surface, GameObject root, CanvasGroup oldOverlay,
            RawImage image, Texture success, Texture failure, Texture paused, Button retryButton, TMP_Text detail, TMP_Text prompt)
        {
            game=owner; canvas=surface; panel=root; legacy=oldOverlay; artwork=image;
            pass=success; fail=failure; pause=paused; retry=retryButton; reason=detail; hint=prompt;
        }
        private void OnEnable() { if(retry!=null) retry.onClick.AddListener(Retry); }
        private void OnDisable()
        {
            if(retry!=null) retry.onClick.RemoveListener(Retry);
            if(legacy!=null) { legacy.alpha=1; legacy.blocksRaycasts=true; }
        }
        // 버튼 클릭도 기존 R 재시도와 같은 컨트롤러 진입점을 사용합니다. 숨김·전환 중 입력은 받지 않습니다.
        private void Retry()
        {
            if(game!=null && canvas.enabled && game.KeyboardInputEnabled &&
                (game.State==MiniGameState.Failed || game.State==MiniGameState.Succeeded)) game.StartGame();
        }
        private void LateUpdate() { Refresh(); }
        public void Refresh()
        {
            if(game==null || panel==null) return;
            var state=game.State;
            bool result=state==MiniGameState.Failed || state==MiniGameState.Succeeded;
            bool localPause=state==MiniGameState.Paused && !game.ExternalPauseControl;
            bool visible=result || localPause;
            panel.SetActive(visible);
            if(legacy!=null) { legacy.alpha=visible?0:1; legacy.blocksRaycasts=!visible; }
            if(!visible) return;
            artwork.texture=state==MiniGameState.Succeeded?pass:state==MiniGameState.Failed?fail:pause;
            // PASS는 100×75 기준의 원화 배율로 확대하고, 결과 문구와 재시도 버튼을 그 아래로 내립니다.
            bool success = state == MiniGameState.Succeeded;
            var texture = artwork.texture;
            if (texture != null)
            {
                float scale = 280f / texture.width;
                Rect viewport = canvas.pixelRect;
                if (success && viewport.width > 0 && viewport.height > 0)
                {
                    float zoom = MiniGameScreenUI.PixelZoom(viewport, new Vector2(100,75));
                    scale = zoom * ((RectTransform)canvas.transform).rect.width / viewport.width;
                }
                artwork.rectTransform.sizeDelta = new Vector2(texture.width, texture.height) * scale;
            }
            reason.rectTransform.anchoredPosition = Vector2.down * (success ? 130 : 45);
            ((RectTransform)retry.transform).anchoredPosition = Vector2.down * (success ? 210 : 145);
            // 단독 실행에서도 정지 그림의 하단과 TAB 상단을 12만큼 띄우고 결과 전환 시 원래 위치로 복원합니다.
            var stamp = artwork.rectTransform;
            stamp.anchoredPosition = Vector2.up * (localPause ? 28 : 95);
            hint.rectTransform.anchoredPosition = localPause
                ? Vector2.up * (stamp.anchoredPosition.y + stamp.rect.yMin - 12 - hint.rectTransform.rect.yMax)
                : Vector2.down * (success ? 275 : 210);
            reason.text=result?game.ResultReason:"";
            if(state==MiniGameState.Succeeded && !string.IsNullOrEmpty(sessionProgress)) reason.text=sessionProgress;
            if(state!=MiniGameState.Succeeded) sessionProgress=null;
            bool canRetry=result && game.KeyboardInputEnabled;
            retry.gameObject.SetActive(canRetry); retry.interactable=canRetry;
            hint.text=localPause?"TAB":canRetry?"R / CLICK":"";
        }
    }
}
