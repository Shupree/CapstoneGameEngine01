using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GE.MiniGames.Baseball
{
    // 타격 순간의 자세와 타구를 모델 시간에 맞춰 그립니다. 투구와 타구는 동시에 화면에 있을 수 있습니다.
    public sealed class BaseballView : MonoBehaviour
    {
        [SerializeField] private BaseballGame game;
        [SerializeField] private Image batter, pitch, hitBall;
        [SerializeField] private Sprite ready, swing, followThrough;
        [SerializeField] private TMP_Text score;
        private const float FieldHalfWidth = 50, FieldHalfHeight = 37.5f;
        public const float StrikeCenterY = 52;
        private const double SwingTime = .07, FollowThroughTime = .30, HitFlightTime = .32;

        public void Configure(BaseballGame owner, Image player, Image ball, Image battedBall,
            Sprite stance, Sprite contact, Sprite follow, TMP_Text progress)
        {
            game=owner; batter=player; pitch=ball; hitBall=battedBall;
            ready=stance; swing=contact; followThrough=follow; score=progress;
        }

        private void LateUpdate() => Refresh();

        public void Refresh()
        {
            var model=game.Model;
            if(model==null) return;
            double elapsed=model.SwingElapsed;
            batter.sprite=elapsed < SwingTime ? swing : elapsed < FollowThroughTime ? followThrough : ready;

            pitch.enabled=model.Active;
            if (pitch.enabled)
            {
                float x=(float)(model.BallX/BaseballModel.UnitsPerPixel);
                // 투구는 타격존 중심 높이를 따라 수평으로 들어옵니다.
                PlaceBall(pitch,x,StrikeCenterY);
            }

            hitBall.enabled=model.ContactX.HasValue && elapsed < HitFlightTime;
            if (hitBall.enabled)
            {
                // 타격 위치에서 위쪽 오른편으로 타구를 보내고, 스윙 입력과 공의 반응을 같은 프레임에 표시합니다.
                float t=(float)elapsed;
                float contactX=(float)(model.ContactX.Value/BaseballModel.UnitsPerPixel);
                PlaceBall(hitBall,contactX+260*t,StrikeCenterY-165*t);
            }
            score.text=$"{model.Hits}/{game.Target}";
        }

        private static void PlaceBall(Image image,float x,float y) =>
            image.rectTransform.anchoredPosition=new Vector2(x-FieldHalfWidth,FieldHalfHeight-y);
    }
}
