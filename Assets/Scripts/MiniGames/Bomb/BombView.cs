using System;
using UnityEngine;
using UnityEngine.UI;

namespace GE.MiniGames.Bomb
{
    // 모델의 셔플 결과와 남은 시간으로만 화면을 갱신해 재시도와 정지 상태를 함께 반영합니다.
    [DefaultExecutionOrder(100)]
    public sealed class BombView : MonoBehaviour
    {
        [SerializeField] private BombGame game;
        [SerializeField] private Image[] targets, wires, segments;
        [SerializeField] private Sprite[] letters, intact, cut;
        [SerializeField] private Image cutter;
        [SerializeField] private Sprite open, closed;
        private BombModel lastModel;
        private int previousCuts, confirmedIndex;
        private double confirmUntil;
        // 위, 오른쪽 위·아래, 아래, 왼쪽 아래·위, 가운데 순서의 7세그먼트 숫자입니다.
        private static readonly int[] DigitMasks = {63,6,91,79,102,109,125,7,127,111};

        public void Configure(BombGame owner, Image[] markers, Image[] cables, Image[] display, Sprite[] symbols,
            Sprite[] whole, Sprite[] clipped, Image tool, Sprite idle, Sprite snip)
        {
            game=owner; targets=markers; wires=cables; segments=display; letters=symbols;
            intact=whole; cut=clipped; cutter=tool; open=idle; closed=snip;
        }
        private void LateUpdate() => Refresh();

        public void Refresh()
        {
            var model = game.Model;
            if (model == null) return;
            if (lastModel != model) { lastModel=model; previousCuts=0; confirmUntil=double.PositiveInfinity; }
            if (previousCuts != model.CutCount)
            {
                previousCuts=model.CutCount; confirmedIndex=model.SelectedIndex;
                confirmUntil=model.TimeLeft-.14;
            }
            for (int i=0;i<BombModel.WireCount;i++)
            {
                targets[i].sprite=letters[(int)model.Sequence[i]];
                targets[i].enabled=i>=model.CutCount;
                wires[i].sprite=(model.CutWires[i] ? cut : intact)[(int)model.Wires[i]];
            }
            // 선택 이동은 즉시 반영하고, 실제 절단 직후에만 닫힌 니퍼를 잠시 표시합니다.
            bool snipping=model.SelectedIndex==confirmedIndex && model.TimeLeft>confirmUntil;
            cutter.sprite=snipping ? closed : open;
            cutter.rectTransform.sizeDelta=cutter.sprite.rect.size;
            cutter.rectTransform.anchoredPosition=new Vector2(-22.5f+15*model.SelectedIndex,-24);
            int value=(int)Math.Ceiling(model.TimeLeft*100);
            for(int digit=3;digit>=0;digit--)
            {
                int mask=DigitMasks[value%10]; value/=10;
                for(int i=0;i<7;i++) segments[digit*7+i].enabled=(mask & (1<<i))!=0;
            }
        }
    }
}
