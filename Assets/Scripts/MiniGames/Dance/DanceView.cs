using UnityEngine;
using UnityEngine.UI;

namespace GE.MiniGames.Dance
{
    // 판정은 모델에서 읽고, 성공한 입력만 회색 화살표와 해당 방향의 춤 자세로 표시합니다.
    [DefaultExecutionOrder(100)]
    public sealed class DanceView : MonoBehaviour
    {
        [SerializeField] private DanceGame game;
        [SerializeField] private Image[] cards;
        [SerializeField] private Sprite[] directions, completed, poses;
        [SerializeField] private Image timerFill, character, nice;
        private DanceModel shownModel;
        private int shownRound, shownIndex;
        private double feedbackUntil;

        public void Configure(DanceGame controller, Image[] slots, Sprite[] icons, Sprite[] cleared,
            Sprite[] dancers, Image fill, Image actor, Image feedback)
        {
            game = controller; cards = slots; directions = icons; completed = cleared; poses = dancers;
            timerFill = fill; character = actor; nice = feedback;
        }

        private void LateUpdate() => Refresh();
        public void Refresh()
        {
            var model = game.Model;
            if (model == null) return;
            int count = model.Sequence.Count;
            // 현재 순서 길이를 기준으로 원본 화살표 한 줄을 가운데 정렬합니다.
            for (int i = 0; i < cards.Length; i++)
            {
                var card = cards[i];
                card.gameObject.SetActive(i < count);
                if (i >= count) continue;
                card.sprite = (i < model.InputIndex ? completed : directions)[(int)model.Sequence[i]];
                int left = (100 - (count * 12 - 1)) / 2 + i * 12;
                // 하트 아래의 시간 바와 방향 카드 사이에 한 픽셀을 비웁니다.
                card.rectTransform.anchoredPosition = new Vector2(left + 5.5f - 50, 19);
            }
            if (shownModel != model || shownRound != model.Round)
            {
                shownModel = model; shownRound = model.Round; shownIndex = 0;
                feedbackUntil = double.PositiveInfinity;
                character.sprite = poses[(int)DanceDirection.Up];
            }
            if (model.InputIndex > shownIndex)
            {
                shownIndex = model.InputIndex;
                character.sprite = poses[(int)model.Sequence[shownIndex - 1]];
                // 모델의 남은 시간으로 피드백을 유지하므로 일시정지 중에도 같은 화면이 보입니다.
                feedbackUntil = model.TimeLeft - .26;
            }
            nice.enabled = model.Result != DanceStep.WrongKey && model.Result != DanceStep.Timeout &&
                (model.IsTransitioning || model.TimeLeft > feedbackUntil);

            float width = Mathf.Round((float)(model.TimeLeft / model.TimeLimit) * 77);
            timerFill.rectTransform.sizeDelta = new Vector2(width, 2);
        }
    }
}
