using System.Collections.Generic;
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
        private readonly List<Image> insects = new List<Image>();
        private const float GhostDelay = .10f, GhostDuration = 1.8f, GhostRise = 24f;

        public void Configure(FlyGame owner, Image liveFly, Image tool, Image toolShadow, Sprite openWings,
            Sprite closedWings, Image[] bodies, Image[] spirits, TMP_Text label)
        {
            game=owner; fly=liveFly; swatter=tool; shadow=toolShadow; wingUp=openWings; wingDown=closedWings;
            fallen=bodies; ghosts=spirits; score=label;
        }

        private void LateUpdate() => Refresh();

        // 씬의 첫 파리를 원본으로 재사용하고 추가 개체도 파리채 바로 뒤에 그립니다.
        private void DrawFlies(FlyModel model)
        {
            if (insects.Count == 0) insects.Add(fly);
            while (insects.Count < model.Flies.Count)
            {
                var image = Instantiate(fly, fly.transform.parent);
                image.transform.SetSiblingIndex(swatter.transform.GetSiblingIndex());
                insects.Add(image);
            }
            for (int i = 0; i < insects.Count; i++)
            {
                var image = insects[i];
                image.enabled = i < model.Flies.Count;
                if (!image.enabled) continue;
                var insect = model.Flies[i];
                image.rectTransform.anchoredPosition = ToCanvas(insect.Position);
                double age = model.Elapsed - insect.SpawnedAt;
                image.sprite = insect.Sitting || (int)(age * 14) % 2 == 0 ? wingUp : wingDown;
            }
        }

        public void Refresh()
        {
            var model=game.Model;
            if (model==null) return;
            DrawFlies(model);
            // 모델의 원화 좌표는 아래가 +Y이므로 UI에서만 세로 방향을 뒤집습니다.
            Vector2 offset = (shadow.sprite.rect.size * .5f - FlyModel.HeadInSprite) * FlyModel.ArtScale;
            offset.y = -offset.y;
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
