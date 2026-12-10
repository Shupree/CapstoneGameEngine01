using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GE.MiniGames.DeadPixel
{
    // 고정된 보드 영역 안에서 3×3~6×6 칸과 커서를 함께 배치합니다. 화면 비율은 변경하지 않습니다.
    public sealed class DeadPixelView : MonoBehaviour
    {
        [SerializeField] private DeadPixelGame game;
        [SerializeField] private Image[] cells;
        [SerializeField] private RectTransform cursor;
        [SerializeField] private TMP_Text score;
        public void Configure(DeadPixelGame owner, Image[] tileImages, RectTransform selection, TMP_Text label)
        { game = owner; cells = tileImages; cursor = selection; score = label; }
        private void LateUpdate() { Refresh(); }
        public void Refresh()
        {
            if (game == null || game.Model == null) return;
            // 기존 씬의 셀 에셋을 재사용하며 최대 36칸을 한 번만 확보합니다. 재시도에는 초과 칸만 숨깁니다.
            if (cells.Length < 36)
            {
                int previous = cells.Length; System.Array.Resize(ref cells, 36);
                for(int i=previous;i<cells.Length;i++)
                {
                    cells[i] = Instantiate(cells[0], cells[0].transform.parent);
                    cells[i].name = "Cell " + i;
                    cells[i].transform.SetSiblingIndex(cells[0].transform.GetSiblingIndex());
                }
            }
            int size = game.Model.BoardSize;
            // 60픽셀은 3~6칸 모두로 나누어져 판이 확장되어도 모든 경계가 정수 픽셀에 놓입니다.
            int spacing = 60 / size;
            for (int i = 0; i < cells.Length; i++)
            {
                cells[i].gameObject.SetActive(i < size * size);
                if(i >= size * size) continue;
                cells[i].rectTransform.sizeDelta = Vector2.one * (spacing - 2);
                cells[i].rectTransform.anchoredPosition = CellPosition(i % size, i / size, size, spacing);
                cells[i].color = i == game.Model.TargetIndex ? game.Model.TargetColor : game.Model.BaseColor;
            }
            // 네 변은 부모 가장자리에 고정되어 모든 단계에서 선택선 두께가 한 픽셀입니다.
            cursor.sizeDelta = Vector2.one * spacing;
            cursor.anchoredPosition = CellPosition(game.Model.CursorX, game.Model.CursorY, size, spacing);
            // 진행도 표시는 모델 목표와 공유하고 기존 남은 시간 표시는 유지합니다.
            score.text = $"찾음 {game.Model.Score} / {game.Target}    남은 시간 {game.Model.TimeLeft:F1}초";
        }
        // 화면 위 12픽셀은 진행 표시용으로 비우고, 셀과 선택 테두리는 같은 중심에 놓습니다.
        private static Vector2 CellPosition(int x,int y,int size,float spacing)
            => new Vector2((x-(size-1)*.5f)*spacing, -4.5f+((size-1)*.5f-y)*spacing);
    }
}
