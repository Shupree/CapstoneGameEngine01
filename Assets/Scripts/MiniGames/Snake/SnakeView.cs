using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GE.MiniGames.Snake
{
    public sealed class SnakeView : MonoBehaviour
    {
        // 100×75 화면의 한 단위가 원본 한 픽셀입니다. 7px 타일 사이에 1px 선을 남깁니다.
        private const int CellPitch = 8;
        [SerializeField] private SnakeGame game;
        [SerializeField] private RectTransform board;
        [SerializeField] private TMP_Text progressText, rulesText;
        [SerializeField] private Image progressFill;
        [SerializeField] private List<Image> pixels = new List<Image>();
        [SerializeField] private RectTransform grid;
        [SerializeField] private int columns, rows;
        [SerializeField] private Sprite lineSprite, tileSprite, bodySprite, appleSprite;
        [SerializeField] private Sprite headUpSprite, headLeftSprite, headDownSprite, headRightSprite;

        public void Configure(SnakeGame controller, RectTransform boardRect, TMP_Text progress, Image fill)
        {
            game = controller; board = boardRect; progressText = progress; progressFill = fill;
        }
        public void ConfigureRulesLabel(TMP_Text label) { rulesText = label; }
        private void OnEnable() { if (game != null) game.Changed += Refresh; Refresh(); }
        private void Start() { Refresh(); }
        private void OnDisable() { if (game != null) game.Changed -= Refresh; }

        // 저장된 씬과 재생성 경로 모두 격자선 전체를 한 번 그리고 같은 원점에 타일과 토큰을 얹습니다.
        public void BuildGrid(int width, int height)
        {
            if (grid != null)
            {
                grid.gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(grid.gameObject); else DestroyImmediate(grid.gameObject);
            }
            pixels.Clear();
            columns = width;
            rows = height;
            board.sizeDelta = lineSprite.rect.size;
            // 왼쪽 10px, 오른쪽 9px 여백을 두어 홀수 폭 격자의 외곽선도 픽셀 경계에 놓습니다.
            board.anchoredPosition = new Vector2(0.5f, 0f);
            Image lines = Pixel("Grid", board, Vector2.zero, lineSprite);
            grid = lines.rectTransform;
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < columns; x++)
                    Pixel($"Cell {x},{y}", grid, Position(x, y), tileSprite);

            // 혀가 인접 타일 뒤로 숨지 않도록 토큰은 타일 생성이 끝난 다음 배치합니다.
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < columns; x++)
                {
                    Image token = Pixel("Token", grid, Position(x, y), bodySprite);
                    token.enabled = false;
                    pixels.Add(token);
                }
        }

        // 규칙 모델의 한 칸이 충돌·섭취·표시의 공통 단위입니다. 혀의 두 픽셀은 그림에만 포함됩니다.
        public void Refresh()
        {
            if (game == null || board == null) return;
            var model = game.Model;
            if (model == null)
            {
                if (grid != null) grid.gameObject.SetActive(false);
                return;
            }
            if (grid == null || columns != model.Width || rows != model.Height)
                BuildGrid(model.Width, model.Height);
            grid.gameObject.SetActive(true);
            foreach (Image pixel in pixels) pixel.enabled = false;
            for (int i = model.Body.Count - 1; i > 0; i--)
                SetToken(model.Body[i], bodySprite, Vector2Int.zero);
            if (model.HasApple) SetToken(model.Apple, appleSprite, Vector2Int.zero);
            SetToken(model.Body[0], HeadSprite(model.Direction), model.Direction);

            if (progressText != null) progressText.text = $"사과  {model.ApplesEaten} / {model.TargetApples}";
            if (rulesText != null)
                rulesText.text = $"{model.Width} × {model.Height}    /    사과 {model.TargetApples}개를 모으세요    /    {game.MoveInterval:0.##}초마다 이동";
            if (progressFill != null)
                progressFill.rectTransform.anchorMax = new Vector2((float)model.ApplesEaten / model.TargetApples, 1);
        }

        // 조명 방향이 바뀌지 않도록 회전 대신 WASD별 원본을 선택합니다.
        private Sprite HeadSprite(Vector2Int direction)
        {
            if (direction == Vector2Int.up) return headUpSprite;
            if (direction == Vector2Int.left) return headLeftSprite;
            if (direction == Vector2Int.down) return headDownSprite;
            return headRightSprite;
        }

        private void SetToken(Vector2Int cell, Sprite sprite, Vector2Int direction)
        {
            Image image = pixels[cell.y * columns + cell.x];
            image.sprite = sprite;
            image.enabled = true;
            Vector2 size = sprite.rect.size;
            // 혀 쪽 여분만 앞으로 내밀어 네 방향 모두 머리의 몸체가 타일과 정확히 겹칩니다.
            Vector2 overhang = size - bodySprite.rect.size;
            image.rectTransform.sizeDelta = size;
            image.rectTransform.anchoredPosition = Position(cell.x, cell.y) + Vector2.Scale(direction, overhang) * 0.5f;
            if (direction != Vector2Int.zero) image.transform.SetAsLastSibling();
        }

        private Vector2 Position(int x, int y) =>
            new Vector2(x - (columns - 1) * 0.5f, y - (rows - 1) * 0.5f) * CellPitch;

        private static Image Pixel(string name, Transform parent, Vector2 position, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.layer = parent.gameObject.layer;
            Image image = go.GetComponent<Image>();
            RectTransform rect = image.rectTransform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * 0.5f;
            rect.anchoredPosition = position;
            rect.sizeDelta = sprite.rect.size;
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }
    }
}
