using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GE.MiniGames.Fly
{
    public sealed class FlyView : MonoBehaviour
    {
        [SerializeField] private FlyGame game;
        [SerializeField] private Image fly, swatter, shadow;
        [SerializeField] private Sprite wingUp, wingDown;
        [SerializeField] private Image[] fallen, ghosts;
        [SerializeField] private TMP_Text score;
        private const float GhostDelay = .10f, GhostDuration = 1.8f, GhostRise = 24f;

        // 이미지의 좌상단에서 파리채 머리 중심까지의 거리를 모델의 타격 중심에 맞춥니다.
        private static readonly Vector2 SwatterCenterOffset = new Vector2(4.5f,-8.5f);

        public void Configure(FlyGame owner, Image liveFly, Image tool, Image toolShadow, Sprite openWings,
            Sprite closedWings, Image[] bodies, Image[] spirits, TMP_Text label)
        {
            game=owner; fly=liveFly; swatter=tool; shadow=toolShadow; wingUp=openWings; wingDown=closedWings;
            fallen=bodies; ghosts=spirits; score=label;
        }

        private void LateUpdate() => Refresh();

        public void Refresh()
        {
            var model=game.Model;
            if (model==null) return;
            fly.enabled=!model.Success;
            fly.rectTransform.anchoredPosition=ToCanvas(model.Position);
            fly.sprite=model.Sitting || (int)(model.Elapsed*14)%2==0 ? wingUp : wingDown;
            // 같은 원화 기준점을 사용해 내려찍는 동안 파리채 머리와 그림자가 판정 위치에 겹칩니다.
            Vector2 offset = SwatterCenterOffset * FlyModel.ArtScale;
            swatter.rectTransform.anchoredPosition = ToCanvas(model.HeadCenter) + offset;
            shadow.rectTransform.anchoredPosition = ToCanvas(model.StrikeCenter) + offset;
            score.text=$"{model.Hits}/{game.Target}";

            for(int i=0;i<ghosts.Length;i++)
            {
                float age=i<model.Catches.Count ? (float)(model.Elapsed-model.Catches[i].Time) : float.PositiveInfinity;
                fallen[i].enabled=age<1.2f;
                ghosts[i].enabled=age>=GhostDelay && age<GhostDelay+GhostDuration;
                if(!fallen[i].enabled && !ghosts[i].enabled) continue;
                Vector2 origin=ToCanvas(model.Catches[i].Position);
                fallen[i].rectTransform.anchoredPosition=origin;
                fallen[i].color=new Color(1,1,1,Mathf.Clamp01((1.2f-age)/.25f));
                // 유령의 아랫부분이 잡힌 자리를 떠나 위로 이동하고, 모델 시간이 정지되면 페이드도 멈춥니다.
                float progress=Mathf.Clamp01((age-GhostDelay)/GhostDuration);
                var ghost=ghosts[i];
                ghost.rectTransform.anchoredPosition=origin+Vector2.up*(ghost.rectTransform.rect.height/2+progress*GhostRise);
                ghost.color=new Color(1,1,1,1-progress);
            }
        }

        private static Vector2 ToCanvas(Vector2 point) => new Vector2(point.x-200,150-point.y)/FlyModel.UnitsPerPixel;
    }
}
