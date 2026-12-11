using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GE.MiniGames.Gust
{
    public sealed class GustView : MonoBehaviour
    {
        [SerializeField] private GustGame game;
        [SerializeField] private RectTransform player;
        [SerializeField] private Image directionArrow;
        [SerializeField] private Image[] windImages;
        [SerializeField] private Sprite leftArrow, rightArrow, longStreak, curledStreak;
        [SerializeField] private TMP_Text timer, warning;
        private readonly System.Random effectsRandom = new System.Random();
        private WindStreak[] streaks;
        private GustModel shownModel;
        private int flow;
        private double previousTime, flowStart, nextStreak;

        private struct WindStreak
        {
            public bool Active;
            public float X, Speed, Opacity;
        }

        public void Configure(GustGame owner, RectTransform plane, Image arrow, Image[] windSlots,
            Sprite left, Sprite right, Sprite longLine, Sprite curledLine, TMP_Text timeLabel, TMP_Text warningLabel)
        {
            game=owner; player=plane; directionArrow=arrow; windImages=windSlots;
            leftArrow=left; rightArrow=right; longStreak=longLine; curledStreak=curledLine; timer=timeLabel; warning=warningLabel;
        }

        private void LateUpdate() => Refresh();

        public void Refresh()
        {
            var model = game.Model;
            if (model == null) return;
            // 예고 구간에도 약한 바람이 남아 있으므로 실제 이동에 쓰이는 바람 값으로 표시를 결정합니다.
            int direction = Math.Sign(model.WindForce);
            // 게임 시간으로 높이만 바꿔 STOP 중에도 떠 있고, 일시정지와 재시작은 모델을 따릅니다.
            double elapsed = GustModel.Duration - model.TimeLeft;
            float playerX = (float)(model.PlayerX / GustModel.UnitsPerPixel) - 50;
            player.anchoredPosition = new Vector2(playerX, PlaneHeight((float)elapsed));
            // 원화가 바라보는 오른쪽으로 기수를 고정하고 풍향은 화살표와 바람 결로 표시합니다.
            player.localScale = Vector3.one;
            timer.text = $"{model.TimeLeft:F1}";
            directionArrow.enabled = direction != 0;
            directionArrow.sprite = direction > 0 ? rightArrow : leftArrow;
            directionArrow.rectTransform.sizeDelta = directionArrow.sprite.rect.size;
            directionArrow.rectTransform.anchoredPosition = new Vector2(-44 + directionArrow.sprite.rect.width / 2, -29);
            // 좌측 하단의 한 자리에 화살표와 STOP을 번갈아 표시합니다.
            warning.rectTransform.anchoredPosition = directionArrow.rectTransform.anchoredPosition;
            warning.text = direction == 0 ? "STOP" : string.Empty;
            UpdateStreaks(model, direction, elapsed);
        }

        // 원래 높이 7을 중심으로 천천히 오르내리며, 진폭을 더 긴 주기로 바꿔 반복감을 줄입니다.
        private static float PlaneHeight(float seconds)
        {
            const float cycle = 2.2f;
            float amplitude = 1.6f + .3f * Mathf.Sin(2 * Mathf.PI * seconds / 5.6f);
            return 7f + amplitude * Mathf.Sin(2 * Mathf.PI * seconds / cycle);
        }

        private void UpdateStreaks(GustModel model, int direction, double now)
        {
            if (streaks == null) streaks = new WindStreak[windImages.Length];
            // STOP에 진입하는 프레임에 잔상을 지웁니다. 해제 시 바뀐 풍향으로 새 흐름을 시작합니다.
            if (direction == 0)
            {
                foreach (var wind in windImages) wind.enabled = false;
                flow = 0;
                return;
            }
            // 실제 풍향이 바뀔 때 양 방향의 선이 뒤섞이지 않게 새 흐름으로 교체합니다.
            if (model != shownModel || direction != flow)
            {
                shownModel=model; flow=direction; flowStart=previousTime=now;
                Array.Clear(streaks,0,streaks.Length);
                for(int i=0;i<3;i++) Spawn(i,Range(-35,35),28-i*23+Range(-4,4));
                nextStreak=now+Range(.14f,.27f);
            }

            // 모델 시간으로 위치를 적분해 화면 Refresh를 여러 번 호출하거나 일시정지해도 움직이지 않습니다.
            float delta=(float)(now-previousTime);
            previousTime=now;
            for(int i=0;i<streaks.Length;i++)
            {
                ref var streak=ref streaks[i];
                if(!streak.Active) continue;
                streak.X += streak.Speed*direction*delta;
                streak.Active = direction*streak.X < 72;
            }
            if(now>=nextStreak)
            {
                int slot=Array.FindIndex(streaks,streak=>!streak.Active);
                if(slot>=0) Spawn(slot,-72*direction,Range(-31,31));
                nextStreak=now+Range(.14f,.27f);
            }

            float settle=Mathf.Lerp(.35f,1,Mathf.Clamp01((float)(now-flowStart)/.14f));
            for(int i=0;i<streaks.Length;i++)
            {
                var streak=streaks[i];
                var image=windImages[i];
                image.enabled=streak.Active;
                if (!streak.Active) continue;
                var position=image.rectTransform.anchoredPosition;
                image.rectTransform.anchoredPosition=new Vector2(streak.X,position.y);
                float fade=Mathf.Clamp01((72-Mathf.Abs(streak.X))/25);
                image.color=new Color(1,1,1,streak.Opacity*settle*fade);
            }
        }

        // 원본 두 종류의 바람 결을 같은 배율로 쓰고, 모델의 역풍 난수와 별개로 표시값만 추첨합니다.
        private void Spawn(int index,float x,float y)
        {
            var image=windImages[index];
            image.sprite=effectsRandom.Next(2)==0 ? longStreak : curledStreak;
            image.rectTransform.sizeDelta=image.sprite.rect.size;
            image.rectTransform.anchoredPosition=new Vector2(x,y);
            image.rectTransform.localScale=new Vector3(flow,1,1);
            streaks[index]=new WindStreak {Active=true,X=x,Speed=Range(72,112),Opacity=Range(.42f,.85f)};
        }

        private float Range(float low,float high) => Mathf.Lerp(low,high,(float)effectsRandom.NextDouble());
    }
}
