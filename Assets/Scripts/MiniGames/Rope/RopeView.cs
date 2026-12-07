using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace GE.MiniGames.Rope
{
    // 기존 씬 참조를 유지하고 공 대신 HTML의 낙하 물건과 적재 높이를 표시합니다.
    public sealed class RopeView : MonoBehaviour
    {
        [SerializeField] private RopeGame game;
        [SerializeField] private RectTransform pivot,ball;
        [SerializeField] private TMP_Text timer;
        [SerializeField] private Image warning;
        private readonly List<Image> blocks=new List<Image>();
        public void Configure(RopeGame owner,RectTransform boardPivot,RectTransform ballImage,TMP_Text timeLabel,Image border)
        {game=owner;pivot=boardPivot;ball=ballImage;timer=timeLabel;warning=border;}
        private void LateUpdate(){Refresh();}
        public void Refresh()
        {
            if(game==null||game.Model==null)return;
            var model=game.Model;var field=(RectTransform)pivot.parent;
            ball.gameObject.SetActive(false);
            pivot.anchoredPosition=new Vector2(0,-78);pivot.localRotation=Quaternion.Euler(0,0,-(float)model.Angle);
            var board=(RectTransform)pivot.Find("Board - replaceable sprite");board.anchoredPosition=Vector2.zero;board.sizeDelta=new Vector2(250,10);
            var support=field.Find("Support") as RectTransform;if(support!=null){support.anchoredPosition=new Vector2(0,-105);support.sizeDelta=new Vector2(30,40);}
            var rope=field.Find("Rope");if(rope!=null)rope.gameObject.SetActive(false);
            int index=0;float rad=(float)model.Angle*Mathf.Deg2Rad;
            // 판에서 이탈한 상자의 X는 월드 좌표입니다. 자유 낙하 중 판이 돌아도 상자가 따라 움직이지 않습니다.
            foreach(var b in model.FallingBlocks) Draw(index++,field,new Vector2((float)b.X*(b.Dropped?1:Mathf.Cos(rad)),150-(float)b.Y),b,0);
            foreach(var b in model.AttachedBlocks)
            {
                // HTML의 시계방향 판 회전을 Unity의 위쪽 양수 좌표로 변환합니다.
                float x=(float)b.X,y=(float)(5+b.StackY+b.Size/2);
                Draw(index++,field,new Vector2(Mathf.Cos(rad)*x+Mathf.Sin(rad)*y,-78-Mathf.Sin(rad)*x+Mathf.Cos(rad)*y),b,-(float)model.Angle);
            }
            for(int i=index;i<blocks.Count;i++)blocks[i].gameObject.SetActive(false);
            timer.text=$"남은 시간 {model.TimeLeft:F1}초";
            // 숨겨진 옛 진행도 자리 대신 판 위에 제한 시간을 표시합니다.
            var group=timer.GetComponent<CanvasGroup>();if(group!=null)group.alpha=1;
            timer.rectTransform.anchoredPosition=new Vector2(0,100);timer.rectTransform.sizeDelta=new Vector2(180,25);
            board.GetComponent<Image>().color=Mathf.Abs((float)model.Angle)>46*.65f?Color.red:new Color32(127,140,141,255);
            warning.color=Mathf.Abs((float)model.Angle)>46*.65f?Color.red:new Color32(52,73,94,255);
        }
        // 셀을 재사용해 재시도 때 오브젝트가 계속 늘어나지 않게 합니다.
        private void Draw(int i,RectTransform field,Vector2 position,RopeBlock block,float angle)
        {
            if(i==blocks.Count)
            {
                var image=new GameObject("Balance block",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image)).GetComponent<Image>();
                image.transform.SetParent(field,false);image.gameObject.layer=field.gameObject.layer;image.raycastTarget=false;blocks.Add(image);
            }
            var item=blocks[i];item.gameObject.SetActive(true);item.rectTransform.anchorMin=item.rectTransform.anchorMax=item.rectTransform.pivot=Vector2.one*.5f;
            item.rectTransform.anchoredPosition=position;item.rectTransform.sizeDelta=Vector2.one*(float)block.Size;item.rectTransform.localRotation=Quaternion.Euler(0,0,angle);
            item.color=block.Weight>2?new Color32(231,76,60,255):block.Weight>1.5?new Color32(230,126,34,255):new Color32(241,196,15,255);
        }
    }
}
