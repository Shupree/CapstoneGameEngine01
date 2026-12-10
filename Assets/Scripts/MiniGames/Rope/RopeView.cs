using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GE.MiniGames.Rope
{
    public sealed class RopeView : MonoBehaviour
    {
        [SerializeField] private RopeGame game;
        [SerializeField] private RectTransform field, pivot;
        [SerializeField] private Sprite[] blockArt;
        [SerializeField] private TMP_Text timer;
        private readonly List<Image> blocks = new List<Image>();

        // 씬의 스프라이트 순서는 모델의 박스 번호 1~8과 같습니다.
        public void Configure(RopeGame owner, RectTransform playfield, RectTransform board, Sprite[] sprites, TMP_Text clock)
        { game=owner; field=playfield; pivot=board; blockArt=sprites; timer=clock; }

        private void LateUpdate() => Refresh();
        public void Refresh()
        {
            if (game.Model == null) return;
            var model = game.Model;
            pivot.localRotation = Quaternion.Euler(0,0,-(float)model.Angle);
            int index = 0;
            // 자유 낙하는 화면 좌표, 적재는 판 좌표를 써서 양쪽 모두 판정과 같은 중심을 그립니다.
            foreach (var b in model.FallingBlocks)
            {
                var pos = new Vector2(pivot.anchoredPosition.x + (float)(b.X/RopeModel.UnitsPerPixel),
                    pivot.anchoredPosition.y + (float)((RopeModel.PivotY-b.Y)/RopeModel.UnitsPerPixel));
                Draw(index++,field,b,pos,b.Dropped ? b.DropAngle : model.Angle);
            }
            foreach (var b in model.AttachedBlocks)
            {
                var pos = new Vector2((float)(b.X/RopeModel.UnitsPerPixel),
                    (float)((RopeModel.HalfBoardHeight+b.StackY+b.Height/2)/RopeModel.UnitsPerPixel));
                Draw(index++,pivot,b,pos,0);
            }
            for(int i=index;i<blocks.Count;i++) blocks[i].gameObject.SetActive(false);
            timer.text = $"{model.TimeLeft:F1}";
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
