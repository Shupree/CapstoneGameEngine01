using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GE.MiniGames.Stack
{
    // 박스 원화를 한 픽셀 배율로 보여주고, 탑이 높아지면 현재 층을 따라 세로로 이동합니다.
    public sealed class StackView : MonoBehaviour
    {
        [SerializeField] private StackGame game;
        [SerializeField] private RectTransform tower;
        [SerializeField] private RawImage[] blocks;
        [SerializeField] private RawImage current;
        [SerializeField] private Texture2D[] blockArt;
        [SerializeField] private TMP_Text score;

        public void Configure(StackGame owner, RectTransform world, RawImage[] stackImages,
            RawImage movingImage, Texture2D[] art, TMP_Text label)
        {
            game = owner; tower = world; blocks = stackImages; current = movingImage;
            blockArt = art; score = label;
        }

        private void LateUpdate() => Refresh();

        public void Refresh()
        {
            var model = game.Model;
            if (model == null) return;
            score.text = $"{model.Count}/{game.Target}";
            for (int i = 0; i < blocks.Length; i++)
            {
                bool active = i < model.Blocks.Count;
                blocks[i].enabled = active;
                if (active) Place(blocks[i], model.Blocks[i]);
            }
            current.enabled = model.Result == StackStep.Running;
            Place(current, model.Current);
            // 현재 층이 프레임 상단 11픽셀 위로 올라가면 그 차이만큼 올려 7층 모두 조작할 수 있게 합니다.
            tower.anchoredPosition = new Vector2(0, Mathf.Min(0, model.Current.Y / StackModel.UnitsPerPixel - 11));
        }

        private void Place(RawImage image, StackBlock block)
        {
            float width = block.Width / StackModel.UnitsPerPixel;
            float height = StackModel.BlockHeight / StackModel.UnitsPerPixel;
            Texture2D texture = blockArt[block.Variant];
            image.texture = texture;
            // 폭이 줄면 스프라이트의 해당 부분만 표시해 무늬까지 눌리지 않게 합니다.
            float sourceWidth = StackModel.ArtWidth(block.Variant);
            image.uvRect = new Rect(block.ArtOffset / sourceWidth, 0, block.Width / sourceWidth, 1);
            image.rectTransform.anchoredPosition = new Vector2(block.X / StackModel.UnitsPerPixel + width / 2 - 50,
                37.5f - block.Y / StackModel.UnitsPerPixel - height / 2);
            image.rectTransform.sizeDelta = new Vector2(width, height);
        }
    }
}
