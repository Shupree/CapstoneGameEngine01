using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GE.MiniGames.Rope
{
    public sealed class RopeView : MonoBehaviour
    {
        [SerializeField] private RopeGame game;
        [SerializeField] private RectTransform field, pivot;
        [SerializeField] private Sprite[] blockArt;
        [SerializeField] private Sprite indicatorArt;
        private readonly List<Image> indicators = new List<Image>();
        private RawImage countdown;
        private Texture[] numbers;
        private readonly List<Image> blocks = new List<Image>();

        // 씬의 스프라이트 순서는 모델의 박스 번호 1~8과 같습니다.
        public void Configure(RopeGame owner, RectTransform playfield, RectTransform board, Sprite[] sprites, Sprite indicator)
        { game=owner; field=playfield; pivot=board; blockArt=sprites; indicatorArt=indicator; }

        private void LateUpdate() => Refresh();
        public void Refresh()
        {
            if (game.Model == null) return;
            var model = game.Model;
            pivot.localRotation = Quaternion.Euler(0,0,-(float)model.Angle);
            int index = 0, paths = 0;
            // 자유 낙하는 화면 좌표, 적재는 판 좌표를 써서 양쪽 모두 판정과 같은 중심을 그립니다.
            foreach (var b in model.FallingBlocks)
            {
                var pos = new Vector2(pivot.anchoredPosition.x + (float)(b.X/RopeModel.UnitsPerPixel),
                    pivot.anchoredPosition.y + (float)((RopeModel.PivotY-b.Y)/RopeModel.UnitsPerPixel));
                // 새 상자는 수직으로 내려오고 판에서 미끄러진 상자만 이탈 각도를 유지합니다.
                if (!b.Dropped) DrawIndicator(paths++,pos.x,(float)(b.Width/RopeModel.UnitsPerPixel));
                Draw(index++,field,b,pos,b.Dropped ? b.DropAngle : 0);
            }
            for(int i=paths;i<indicators.Count;i++) indicators[i].gameObject.SetActive(false);
            foreach (var b in model.AttachedBlocks)
            {
                var pos = new Vector2((float)(b.X/RopeModel.UnitsPerPixel),
                    (float)((RopeModel.HalfBoardHeight+b.StackY+b.Height/2)/RopeModel.UnitsPerPixel));
                Draw(index++,pivot,b,pos,0);
            }
            for(int i=index;i<blocks.Count;i++) blocks[i].gameObject.SetActive(false);
            DrawCountdown(model);
        }

        // 마지막 상자가 나온 뒤 매초 공통 숫자 원화를 화면 가운데에 그대로 표시합니다.
        private void DrawCountdown(RopeModel model)
        {
            if (model.HoldTimeLeft <= 0 || model.Result != RopeStep.Running)
            {
                if (countdown != null) countdown.gameObject.SetActive(false);
                return;
            }

            if (countdown == null)
            {
                numbers = game.GetComponent<MiniGameScreenUI>().numbers;
                var digit = new GameObject("Balance countdown", typeof(RectTransform), typeof(RawImage));
                digit.layer = field.gameObject.layer;
                digit.transform.SetParent(field, false);
                countdown = digit.GetComponent<RawImage>();
                countdown.raycastTarget = false;
                countdown.rectTransform.anchoredPosition = Vector2.zero;
            }

            int seconds = Mathf.CeilToInt((float)model.HoldTimeLeft);
            var texture = numbers[seconds];
            if (countdown.texture != texture)
            {
                countdown.texture = texture;
                countdown.rectTransform.sizeDelta = new Vector2(texture.width, texture.height) * 3;
            }
            countdown.gameObject.SetActive(true);
            countdown.transform.SetAsLastSibling();
        }

        // 좌우 1픽셀 점선은 슬라이스로 보호하고, 원본 높이는 필드 마스크로 잘라냅니다.
        private void DrawIndicator(int index, float x, float width)
        {
            if (index == indicators.Count)
            {
                var image = new GameObject("Box indicator",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image)).GetComponent<Image>();
                image.gameObject.layer = field.gameObject.layer;
                image.transform.SetParent(field,false);
                image.transform.SetAsFirstSibling();
                image.raycastTarget = false;
                image.sprite = indicatorArt;
                image.type = Image.Type.Sliced;
                indicators.Add(image);
            }
            var path = indicators[index];
            path.gameObject.SetActive(true);
            path.rectTransform.sizeDelta = new Vector2(width,indicatorArt.rect.height);
            path.rectTransform.anchoredPosition = new Vector2(x,0);
        }

        private void Draw(int index, RectTransform parent, RopeBlock block, Vector2 position, double angle)
        {
            if(index==blocks.Count)
            {
                var image = new GameObject("Balance block",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image)).GetComponent<Image>();
                image.gameObject.layer=field.gameObject.layer; image.raycastTarget=false;
                blocks.Add(image);
            }
            var item=blocks[index];
            if(item.transform.parent!=parent) item.transform.SetParent(parent,false);
            item.gameObject.SetActive(true); item.sprite=blockArt[block.Variant];
            // 판과 받침은 원본 배율, 상자는 접촉 판정과 같은 70% 배율로 그립니다.
            item.rectTransform.sizeDelta=item.sprite.rect.size*(float)RopeBlock.ArtScale;
            item.rectTransform.anchoredPosition=position;
            item.rectTransform.localRotation=Quaternion.Euler(0,0,-(float)angle);
        }
    }
}
