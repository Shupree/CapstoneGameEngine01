using TMPro;
using UnityEngine;

namespace GE.MiniGames.Gust
{
    // 실제 벽 판정 크기와 바람의 예고·반전 상태를 표시합니다. 정지 중에는 모델 상태를 그대로 유지합니다.
    public sealed class GustView : MonoBehaviour
    {
        [SerializeField] private GustGame game;
        [SerializeField] private RectTransform player;
        [SerializeField] private TMP_Text timer, wind;
        public void Configure(GustGame owner, RectTransform playerImage, TMP_Text timeLabel, TMP_Text windLabel)
        { game = owner; player = playerImage; timer = timeLabel; wind = windLabel; }
        private void LateUpdate() { Refresh(); }
        public void Refresh()
        {
            if (game == null || game.Model == null) return;
            player.anchoredPosition = new Vector2((float)game.Model.PlayerX - 200, -20);
            timer.text = $"남은 시간 {game.Model.TimeLeft:F1}초";
            // 공통 진행 숫자와 별개로 남은 시간을 바람 안내 위에 표시합니다.
            var group=timer.GetComponent<CanvasGroup>();if(group!=null)group.alpha=1;
            timer.rectTransform.anchoredPosition=new Vector2(0,100);timer.rectTransform.sizeDelta=new Vector2(180,25);
            // STOP은 반전 가능성을 알리는 신호입니다. 같은 신호에서도 실제 바람 방향을 화살표로 구분합니다.
            wind.gameObject.SetActive(true);wind.enabled=true;
            wind.rectTransform.anchoredPosition=new Vector2(0,74);
            string arrows=game.Model.WindDirection>0?">>>":"<<<";
            wind.text=game.Model.Warning?"! STOP ? !":game.Model.StopActive?$"{arrows} STOP! {arrows}":"<<< A / D <<<";
            wind.color=game.Model.Warning?Color.yellow:game.Model.StopActive?Color.red:Color.white;
            player.sizeDelta=Vector2.one*28;
            player.localRotation=Quaternion.Euler(0,0,-game.Model.WindDirection*10);
            foreach(string name in new[]{"Left danger","Right danger"})
            {
                var wall=player.parent.Find(name) as RectTransform;
                if(wall!=null){wall.sizeDelta=new Vector2(35,300);wall.anchoredPosition=new Vector2(name=="Left danger"?-182.5f:182.5f,0);}
            }
        }
    }
}
