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
        private static readonly Vector2 ShadowOffset = new Vector2(2,-2);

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
            // 파리채가 축소되어도 머리와 그림자 사이 간격은 타격 중심을 기준으로 유지합니다.
            Vector2 tool=ToCanvas(model.Swatter)+SwatterCenterOffset*FlyModel.ArtScale;
            swatter.rectTransform.anchoredPosition=tool;
            shadow.rectTransform.anchoredPosition=tool+ShadowOffset*FlyModel.ArtScale;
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
