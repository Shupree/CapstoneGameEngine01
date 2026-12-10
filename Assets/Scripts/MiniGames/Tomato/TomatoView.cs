using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GE.MiniGames.Tomato
{
    // 바구니와 낙하물만 모델에서 움직이며, 그림자는 땅 위에 표시하는 시각 효과입니다.
    public sealed class TomatoView : MonoBehaviour
    {
        [SerializeField] private TomatoGame game;
        [SerializeField] private RectTransform basket;
        [SerializeField] private Image[] items, shadows;
        [SerializeField] private Sprite tomato, rock;
        [SerializeField] private TMP_Text score;

        public void Configure(TomatoGame owner, RectTransform basketImage, Image[] itemImages, Image[] groundShadows,
            Sprite fruit, Sprite stone, TMP_Text label)
        {
            game = owner; basket = basketImage; items = itemImages; shadows = groundShadows;
            tomato = fruit; rock = stone; score = label;
        }

        private void LateUpdate() => Refresh();

        public void Refresh()
        {
            var model = game.Model;
            if (model == null) return;
            basket.anchoredPosition = Place(model.BasketX + TomatoModel.BasketWidth / 2,
                TomatoModel.BasketTop + TomatoModel.BasketHeight / 2);
            score.text = $"{model.Catches}/{game.Target}";
            for (int i = 0; i < items.Length; i++)
            {
                bool active = i < model.Items.Count;
                items[i].enabled = shadows[i].enabled = active;
                if (!active) continue;
                var item = model.Items[i];
                items[i].rectTransform.anchoredPosition = Place(item.X, item.Y);
                items[i].sprite = item.Rock ? rock : tomato;
                // 그림자의 아래 끝을 모델의 착지선에 붙여 그림과 판정의 기준을 공유합니다.
                var shadow = shadows[i].rectTransform;
                shadow.anchoredPosition = Place(item.X, TomatoModel.GroundY) - new Vector2(0, shadow.rect.yMin);
            }
        }

        // 모델의 좌상단 좌표를 필드 중심으로 옮겨 입구 판정과 그림의 위치를 일치시킵니다.
        private static Vector2 Place(double x, double y) =>
            new Vector2((float)(x / TomatoModel.UnitsPerPixel) - 50, 37.5f - (float)(y / TomatoModel.UnitsPerPixel));
    }
}
