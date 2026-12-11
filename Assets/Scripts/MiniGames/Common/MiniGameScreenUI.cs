using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GE.MiniGames
{
    // 모델 좌표와 입력은 유지하고, 모든 씬의 표시 영역만 동일한 화면/하단 안내 비율로 맞춥니다.
    [DefaultExecutionOrder(400)]
    public sealed class MiniGameScreenUI : MonoBehaviour
    {
        public MiniGameController game;
        public RectTransform surface, field, playArea, progressBackground;
        public RawImage[] progressDigits;
        public Texture[] numbers;
        public Texture slash, heartFull, heartEmpty;
        public RawImage[] hearts;
        public TMP_Text ready, timer;
        [Header("시작 전 3줄 설명")]
        public string startTitle, startGoal, startControls;
        public GameObject startPanel;
        public bool externalLives;
        // 원본 픽셀 좌표로 제작된 씬에서만 켭니다. 시작·결과 패널은 기존 상태 이벤트를 사용합니다.
        public bool usePixelField;
        public enum PixelCounter { None, Objective, FishingClock }
        public PixelCounter pixelCounter;
        public RectTransform pixelBarFill;
        private Canvas screenCanvas;
        private int shownValue = -1, shownTarget = -1;
        private float shownUnit;

        // 메인에서 목숨 HUD를 담당할 때 로컬 하트는 중복 표시하지 않습니다.
        public void SetExternalLives(bool value) { externalLives=value; }
        private void LateUpdate() { Refresh(); }
        // 씬 저장 시에도 같은 배치를 적용해 편집 화면과 실행 화면의 HUD를 일치시킵니다.
        public void Refresh()
        {
            if(game==null) return;
            // 게임기 안에 들어가는 가장 큰 4:3 화면을 구합니다. 폭만 늘려 그림을 변형하지 않습니다.
            var safe=(RectTransform)playArea.parent;
            if (usePixelField)
            {
                FitPixelField(safe);
                RefreshPixelHud();
                RefreshStartPanel();
                return;
            }
            float frameScale=Mathf.Min((surface.rect.width-24)/960f,(surface.rect.height-24)/720f);
            safe.localScale=Vector3.one*Mathf.Max(.01f,frameScale);
            var size=field.rect.size;
            float fieldScale=Mathf.Min(playArea.rect.width/Mathf.Max(1,size.x),playArea.rect.height/Mathf.Max(1,size.y));
            field.localScale=new Vector3(fieldScale,fieldScale,1);
            string value=game.Progress+"/"+game.Target;
            // 숫자 원본마다 폭이 달라 고정 간격 대신 실제 표시 폭으로 오른쪽부터 배치합니다.
            // 원래 필드 비율 때문에 생기는 여백을 제외하고 숫자를 실제 게임 그림 안쪽에 붙입니다.
            float sideInset=(playArea.rect.width-size.x*fieldScale)*.5f;
            float topInset=(playArea.rect.height-size.y*fieldScale)*.5f;
            float right=18+sideInset;
            for(int i=value.Length-1;i>=0;i--)
            {
                var image=progressDigits[i]; image.gameObject.SetActive(true);
                image.texture=value[i]=='/'?slash:numbers[value[i]-'0'];
                float width=48f*image.texture.width/image.texture.height;
                image.rectTransform.sizeDelta=new Vector2(width,48);
                image.rectTransform.anchoredPosition=new Vector2(-right,-22-topInset);
                right+=width+6;
            }
            for(int i=value.Length;i<progressDigits.Length;i++) progressDigits[i].gameObject.SetActive(false);
            progressBackground.sizeDelta=new Vector2(right-sideInset-2,72);
            progressBackground.anchoredPosition=new Vector2(-10-sideInset,-10-topInset);
            // 목숨은 MainGame의 총 남은 목숨만 표시합니다. 독립 씬에서는 임의의 로컬 하트를 만들지 않습니다.
            foreach(var heart in hearts) heart.gameObject.SetActive(false);
            // 포획/색 찾기의 제한 시간은 목표 진행도와 별개이므로 상단 중앙에 유지합니다.
            double remaining=game is Fishing.FishingGame fishing ? fishing.Model?.TimeLeft ?? -1
                : game is DeadPixel.DeadPixelGame pixel ? pixel.Model?.TimeLeft ?? -1 : -1;
            timer.gameObject.SetActive(remaining>=0);
            if(remaining>=0) timer.text=$"남은 시간 {remaining:F1}초";
            RefreshStartPanel();
        }

        // 결과 캔버스의 PASS와 실제 플레이 필드에서 동일한 픽셀 배율을 선택합니다.
        internal static float PixelZoom(Rect viewport, Vector2 source)
        {
            float fit = Mathf.Min(viewport.width / source.x, viewport.height / source.y);
            return fit >= 1f ? Mathf.Floor(fit) : fit;
        }

        // 카메라의 실제 표시 영역에 들어가는 가장 큰 정수 배율로 화면 전체를 확대합니다.
        // 메인 게임기가 원본보다 작게 표시되는 경우에도 동일 배율로 축소해 네 변을 보존합니다.
        private void FitPixelField(RectTransform safe)
        {
            if (screenCanvas == null) screenCanvas = surface.GetComponent<Canvas>();
            Rect viewport = screenCanvas.pixelRect;
            if (viewport.width <= 0 || viewport.height <= 0) return;
            Vector2 source = field.rect.size;
            float zoom = PixelZoom(viewport, source);
            float unitsPerPixel = surface.rect.width / viewport.width;
            float frameScale = source.x * zoom * unitsPerPixel / safe.rect.width;
            safe.localScale = new Vector3(frameScale, frameScale, 1);
            field.localScale = Vector3.one * (safe.rect.width / source.x);
            // 홀수 크기 뷰포트에서도 좌하단을 물리 픽셀 경계에 맞춥니다.
            Vector2 origin = viewport.center - source * (zoom * 0.5f);
            safe.anchoredPosition = (new Vector2(Mathf.Round(origin.x), Mathf.Round(origin.y)) - origin) * unitsPerPixel;
        }

        // 숫자는 공통 원화의 폭과 높이 그대로 놓습니다. 필드와 같은 비율로 환산해 게임기 안에서도 정렬을 유지합니다.
        private void RefreshPixelHud()
        {
            if (pixelBarFill != null)
            {
                float width = ((RectTransform)pixelBarFill.parent).rect.width;
                pixelBarFill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Round(width * game.ProgressRatio));
            }
            if (pixelCounter == PixelCounter.None) return;
            bool clock = pixelCounter == PixelCounter.FishingClock;
            int value = clock ? Mathf.CeilToInt((float)(((Fishing.FishingGame)game).Model?.TimeLeft ?? 10) * 10) : game.Progress;
            int target = game.Target;
            float unit = playArea.rect.width / field.rect.width;
            if (unit <= 0 || (shownValue == value && shownTarget == target && shownUnit == unit)) return;
            shownValue = value;
            shownTarget = target;
            shownUnit = unit;
            // 현재값과 목표값 모두 두 자리를 확보해 09에서 10으로 넘어가도 숫자와 배경 폭이 같습니다.
            string display = clock ? $"{value / 10}.{value % 10}" : $"{value:D2}/{target:D2}";
            // 낚시 시계와 같은 높이에 놓이는 하트 외곽선이 게임기 상단에 닿지 않도록 두 픽셀을 비웁니다.
            int digitTop = clock ? 2 : 4;
            int right = 3;
            for (int i = display.Length - 1; i >= 0; i--)
            {
                char c = display[i];
                var image = progressDigits[i];
                // 공통 숫자에 없는 소수점은 한 픽셀로 표시해 낚시 타이머의 0.1초 정밀도를 보존합니다.
                var texture = c == '/' ? slash : c == '.' ? Texture2D.whiteTexture : numbers[c - '0'];
                int width = c == '.' ? 1 : texture.width;
                int height = c == '.' ? 1 : texture.height;
                if (c == '/') right++;
                image.texture = texture;
                image.rectTransform.sizeDelta = new Vector2(width, height) * unit;
                int top = digitTop;
                if (c == '/') top--;
                if (c == '.') top += 4;
                image.rectTransform.anchoredPosition = new Vector2(-right, -top) * unit;
                image.gameObject.SetActive(true);
                right += width + (c == '/' ? 2 : 1);
            }
            for (int i = display.Length; i < progressDigits.Length; i++) progressDigits[i].gameObject.SetActive(false);
            progressBackground.sizeDelta = new Vector2(right - 1, 8) * unit;
            progressBackground.anchoredPosition = new Vector2(-1, clock ? -1 : -2) * unit;
        }

        private void RefreshStartPanel()
        {
            if (ready == null) return;
            // 제목/목표/조작을 정확히 세 줄로 표시하고 시작 입력은 기존 R 처리에 맡깁니다.
            bool waiting=game.State==MiniGameState.Ready;
            if(startPanel!=null) startPanel.SetActive(waiting);
            ready.gameObject.SetActive(waiting);
            if(waiting && !string.IsNullOrEmpty(startTitle))
                ready.text=$"{startTitle}\n목표: {string.Format(startGoal,game.Target)}\n조작: {startControls} · R 시작";
        }
    }
}
