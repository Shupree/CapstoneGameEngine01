using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GE.MiniGames.SafeZone
{
    // 경고·광선·후광을 별도 이미지로 그립니다. 후광은 모델의 피격 목록에 들어가지 않습니다.
    public sealed class SafeZoneView : MonoBehaviour
    {
        [SerializeField] private SafeZoneGame game;
        [SerializeField] private RectTransform player;
        [SerializeField] private Image[] beams, liveGlows, fadingGlows;
        [SerializeField] private Sprite warning, laser;
        [SerializeField] private TMP_Text counter;

        public void Configure(SafeZoneGame owner, RectTransform ship, Image[] attackImages, Image[] activeGlow,
            Image[] fadingGlow, Sprite indicator, Sprite attack, TMP_Text progress)
        {
            game = owner; player = ship; beams = attackImages; liveGlows = activeGlow; fadingGlows = fadingGlow;
            warning = indicator; laser = attack; counter = progress;
        }

        private void LateUpdate() => Refresh();

        public void Refresh()
        {
            var model = game.Model;
            if (model == null) return;
            player.anchoredPosition = ToCanvas(model.Player);
            counter.text = $"{game.Progress}/{game.Target}";

            for (int i = 0; i < beams.Length; i++)
            {
                bool present = i < model.Attacks.Count;
                beams[i].enabled = present;
                liveGlows[i].enabled = present && model.Attacks[i].Striking;
                if (present)
                {
                    var attack = model.Attacks[i];
                    beams[i].sprite = attack.Striking ? laser : warning;
                    Place(beams[i], attack.Bounds);
                    if (attack.Striking) Place(liveGlows[i], attack.Bounds);
                }

                bool fading = i < model.Backlights.Count;
                fadingGlows[i].enabled = fading;
                if (fading)
                {
                    var backlight = model.Backlights[i];
                    Place(fadingGlows[i], backlight.Bounds);
                    // 원본 알파에 남은 시간의 비율을 곱해 밝기만 선형으로 낮춥니다.
                    fadingGlows[i].color = new Color(1, 1, 1, (float)(backlight.TimeLeft / ZoneBacklight.Duration));
                }
            }
        }

        // 가로 원화는 화면 높이만큼 잘라 쓰고, 세로 광선은 90도 회전시켜 같은 배율을 유지합니다.
        private static void Place(Image image, Rect bounds)
        {
            var rect = image.rectTransform;
            rect.anchoredPosition = ToCanvas(bounds.center);
            rect.localRotation = Quaternion.Euler(0, 0, bounds.width == 400 ? 0 : 90);
        }

        private static Vector2 ToCanvas(Vector2 point) =>
            new Vector2(point.x - 200, 150 - point.y) / SafeZoneModel.UnitsPerPixel;
    }
}
