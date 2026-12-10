using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GE.MiniGames.Fishing
{
    // 포획 판정은 모델이 맡고 이 뷰는 낚싯줄과 세로 게이지에 같은 상태를 표시합니다.
    public sealed class FishingView : MonoBehaviour
    {
        [SerializeField] private FishingGame game;
        [SerializeField] private Image capture, marker, progress, waterFish, line, wave, floatShadow;
        [SerializeField] private Sprite lineRelease, lineStress, waveSmall, waveLarge, underwater, caught;
        [SerializeField] private TMP_Text timer;
        private const float TrackCenter = -1;
        private const float IndicatorCenter = 21.5f;

        public void Configure(FishingGame owner, Image area, Image fishMarker, Image fill, Image fish,
            Image floatLine, Image ripple, Image shadow, Sprite release, Sprite stress, Sprite small, Sprite large,
            Sprite fishIdle, Sprite fishCaught, TMP_Text clock)
        {
            game=owner; capture=area; marker=fishMarker; progress=fill; waterFish=fish; line=floatLine; wave=ripple; floatShadow=shadow;
            lineRelease=release; lineStress=stress; waveSmall=small; waveLarge=large;
            underwater=fishIdle; caught=fishCaught; timer=clock;
        }

        private void LateUpdate() => Refresh();
        public void Refresh()
        {
            var model=game.Model;
            if(model==null) return;
            // 초록 막대의 위아래 테두리의 중심 사이 높이가 실제 포획 범위입니다.
            float unitsToPixels=(capture.sprite.rect.height-1)/(2*(float)FishingModel.CaptureHalfHeight);
            capture.rectTransform.anchoredPosition=new Vector2(IndicatorCenter, TrackCenter+(150-(float)model.CaptureY)*unitsToPixels);
            marker.rectTransform.anchoredPosition=new Vector2(IndicatorCenter, TrackCenter+(150-(float)model.FishY)*unitsToPixels);
            progress.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,Mathf.Round((float)model.Progress*.53f));

            bool success=model.Result==FishingStep.Success;
            bool tension=(game.State==MiniGameState.Playing || game.State==MiniGameState.Paused) && model.Captured;
            line.sprite=tension || success ? lineStress : lineRelease;
            wave.sprite=(int)(model.Elapsed*4)%2==0 ? waveSmall : waveLarge;
            wave.gameObject.SetActive(!success);
            // 찌 앞의 수면 그림자는 낚아 올리는 순간 물결과 함께 숨깁니다.
            floatShadow.gameObject.SetActive(!success);
            waterFish.sprite=success ? caught : underwater;
            waterFish.rectTransform.sizeDelta=waterFish.sprite.rect.size;
            // 잡힌 물고기의 윗부분을 찌 아래에 걸고, 겹치는 부분은 물고기가 앞에 오도록 그립니다.
            // 재시도하면 물고기를 다시 물결 뒤로 배치합니다.
            int fishOrder=waterFish.transform.GetSiblingIndex();
            int lineOrder=line.transform.GetSiblingIndex();
            if(success && fishOrder<lineOrder)
                waterFish.transform.SetSiblingIndex(lineOrder);
            else if(!success && fishOrder>lineOrder)
                waterFish.transform.SetSiblingIndex(wave.transform.GetSiblingIndex());
            // 공통 보간값으로 찌와 물고기를 함께 당겨 입과 찌 끝이 분리되지 않게 합니다.
            float lift = Mathf.SmoothStep(0, 23, game.ReelProgress);
            float fishDepth=success ? 46f-lift : Mathf.Round(52+(float)(model.FishY-150)*.036f)-.5f;
            waterFish.rectTransform.anchoredPosition=new Vector2(success ? -12f : -17f,37.5f-fishDepth);
            // 잡힌 원화의 입 위쪽 픽셀(11,0)에 찌 끝 픽셀(13,41)을 걸고, 재시도 때 수면 위치로 복귀시킵니다.
            var mouth = waterFish.rectTransform.anchoredPosition + new Vector2(3.5f,10.5f);
            line.rectTransform.anchoredPosition = success ? mouth - new Vector2(4,-20.5f) : new Vector2(-17.5f,15.5f);
            timer.text=$"{model.TimeLeft:F1}";
        }
    }
}
