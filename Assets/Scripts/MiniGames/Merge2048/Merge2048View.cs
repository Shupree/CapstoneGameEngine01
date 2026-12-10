using UnityEngine;
using UnityEngine.UI;

namespace GE.MiniGames.Merge2048
{
    // 빈칸은 보드 원화가 보이도록 두고 모델이 병합·생성을 마친 뒤 해당 숫자 타일을 표시합니다.
    [DefaultExecutionOrder(100)]
    public sealed class Merge2048View : MonoBehaviour
    {
        [SerializeField] private Merge2048Game game;
        [SerializeField] private Image[] tiles;
        [SerializeField] private Sprite[] values;

        public void Configure(Merge2048Game owner, Image[] cells, Sprite[] tileArt)
        {
            game = owner; tiles = cells; values = tileArt;
        }

        private void LateUpdate() => Refresh();
        public void Refresh()
        {
            var model = game.Model;
            if (model == null) return;
            for (int i = 0; i < tiles.Length; i++)
            {
                int value = model.Tiles[i];
                tiles[i].enabled = value != 0;
                if (value == 0) continue;
                // 스프라이트 배열은 2부터 128까지 두 배씩 증가하는 순서입니다.
                int index = 0;
                while (value > 2) { value /= 2; index++; }
                tiles[i].sprite = values[index];
            }
        }
    }
}
