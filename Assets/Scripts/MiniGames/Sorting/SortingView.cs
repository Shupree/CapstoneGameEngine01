using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GE.MiniGames.Sorting
{
    // FlappyView와 같은 씬 전용 표시/시작 입력 계층입니다. 결과와 메인 진행 처리는 UI에 의존하지 않습니다.
    [DefaultExecutionOrder(100)]
    public sealed class SortingView : MonoBehaviour
    {
        [SerializeField] private SortingGame game;
        [SerializeField] private Image currentItem;
        [SerializeField] private Sprite[] itemSprites;
        // 앞에서부터 차례로 보여 줄 대기열입니다. 남은 물건이 적으면 뒤쪽 슬롯부터 숨깁니다.
        [SerializeField] private GameObject[] stackCards;
        [SerializeField] private RectTransform leftButton, rightButton, discardButton;
        private Vector2 leftOrigin, rightOrigin, discardOrigin;
        [SerializeField] private TMP_Text progress, remaining, itemName, heading, description, hint;
        [SerializeField] private RectTransform progressFill;
        [SerializeField] private GameObject overlay;
        private bool previousStartKey, startKeyArmed;
        private int stateFrame;
        private Vector2 itemOrigin;
        private bool originSaved;
        // 기존 모델의 Box/Bottle/Stone/Leaf/Bolt 순서는 유지하고 씬의 새 장난감 이미지와 표시 이름만 대응합니다.
        private static readonly string[] ItemNames = { "곰 인형", "로봇", "오리", "닭", "파란 새" };

        // 참조는 저장된 씬에 직렬화합니다. 런타임에 다른 씬이나 에셋을 찾아 수정하지 않습니다.
        public void Configure(SortingGame controller, Image item, Sprite[] sprites, GameObject[] cards,
            TMP_Text count, TMP_Text left, TMP_Text name, RectTransform fill, GameObject panel,
            TMP_Text title, TMP_Text body, TMP_Text prompt)
        {
            game = controller; currentItem = item; itemSprites = sprites; stackCards = cards;
            progress = count; remaining = left; itemName = name; progressFill = fill;
            overlay = panel; heading = title; description = body; hint = prompt;
        }

        private void OnEnable()
        {
            if (game != null) game.StateChanged += OnStateChanged;
            previousStartKey = MiniGameController.IsStartKeyHeld;
            startKeyArmed = false;
            Refresh();
        }
        private void OnDisable()
        {
            if (game != null) game.StateChanged -= OnStateChanged;
            startKeyArmed = false;
        }
        private void OnStateChanged(MiniGameState state) { stateFrame = Time.frameCount; startKeyArmed = false; }
        private void Update()
        {
            ProcessStartInput(MiniGameController.IsStartKeyHeld, Time.frameCount == stateFrame);
            Refresh();
        }

        // 시작·결과 화면에서 새로 누른 R을 받습니다. 분류 입력은 게임이 시작된 뒤에 처리합니다.
        internal void ProcessStartInput(bool held, bool transitionFrame = false)
        {
            bool pressed = held && !previousStartKey;
            previousStartKey = held;
            if (game == null || !game.KeyboardInputEnabled) return;
            bool waiting = game.State == MiniGameState.Ready || game.State == MiniGameState.Failed || game.State == MiniGameState.Succeeded;
            if (!waiting) { startKeyArmed = false; return; }
            if (!held) startKeyArmed = true;
            if (!transitionFrame && startKeyArmed && pressed) { startKeyArmed = false; game.StartGame(); }
        }

        public void Refresh()
        {
            if (game == null || currentItem == null) return;
            var model = game.Model;
            // 원본 배치에서 선택 방향으로 이동합니다. 다음 물건·재시도는 같은 원위치에서 시작합니다.
            if (!originSaved)
            {
                itemOrigin = currentItem.rectTransform.anchoredPosition;
                if (leftButton != null && rightButton != null && discardButton != null)
                {
                    leftOrigin = leftButton.anchoredPosition;
                    rightOrigin = rightButton.anchoredPosition;
                    discardOrigin = discardButton.anchoredPosition;
                }
                originSaved = true;
            }
            Vector2 direction = game.MovingChoice == SortingChoice.Left ? Vector2.left
                : game.MovingChoice == SortingChoice.Right ? Vector2.right : Vector2.down;
            float motion = game.SortProgress;
            if (leftButton != null && rightButton != null && discardButton != null)
            {
                // 모델이 수락한 0.18초 분류 동작에 맞춰 버튼을 두 픽셀 눌렀다 복귀시킵니다.
                // 별도 타이머가 없어 일시정지 시 같은 위치를 유지하고 재시도 시 원위치로 돌아갑니다.
                float depth = Mathf.Round(2f * Mathf.Sin(motion * Mathf.PI));
                leftButton.anchoredPosition = leftOrigin + Vector2.down * (game.MovingChoice == SortingChoice.Left ? depth : 0);
                rightButton.anchoredPosition = rightOrigin + Vector2.down * (game.MovingChoice == SortingChoice.Right ? depth : 0);
                discardButton.anchoredPosition = discardOrigin + Vector2.down * (game.MovingChoice == SortingChoice.Discard ? depth : 0);
                currentItem.rectTransform.anchoredPosition = itemOrigin + direction * Mathf.Round(48f * motion * motion);
            }
            else currentItem.rectTransform.anchoredPosition = itemOrigin + direction * (300f * motion * motion);
            bool hasItem = model != null && model.Remaining > 0;
            currentItem.enabled = hasItem;
            itemName.text = hasItem ? ItemNames[(int)model.Current] : "완료";
            if (hasItem && itemSprites != null && itemSprites.Length == 5)
                currentItem.sprite = itemSprites[(int)model.Current];
            RefreshPreviews(model);
            progress.text = $"정답  {game.Progress:00} / {game.Target:00}";
            remaining.text = $"남은 수  {(model?.Remaining ?? 0):00}";
            progressFill.anchorMax = new Vector2((float)game.Progress / game.Target, 1);
            var state = game.State;
            // MainGame의 정지 오버레이가 있을 때만 로컬 정지 화면을 숨깁니다. 시작/결과 화면은 유지합니다.
            overlay.SetActive(state != MiniGameState.Playing && state != MiniGameState.Stopped &&
                !(state == MiniGameState.Paused && game.ExternalPauseControl));
            if (state == MiniGameState.Ready)
            { heading.text = "좌우 분류"; description.text = game.StartInstructions; hint.text = "R  시작"; }
            else if (state == MiniGameState.Paused)
            { heading.text = "일시정지"; description.text = "정답 수와 현재 오브젝트는 유지됩니다."; hint.text = "Tab으로 재개"; }
            else if (state == MiniGameState.Failed || state == MiniGameState.Succeeded)
            {
                heading.text = state == MiniGameState.Succeeded ? "성공!" : "다시 도전!";
                description.text = $"{game.ResultReason}\n정답 {game.Progress} / {game.Target}";
                hint.text = "R로 재시도";
            }
        }

        // 실제 모델 순서를 읽기만 합니다. 정답 처리 후에는 다음 물건으로 이동하고,
        // 정지·오답 때는 같은 그림을 유지하며 완료·Stop 때는 남은 미리보기를 모두 숨깁니다.
        private void RefreshPreviews(SortingModel model)
        {
            if (stackCards == null) return;
            for (int i = 0; i < stackCards.Length; i++)
            {
                var preview = stackCards[i];
                if (preview == null) continue;
                var image = preview.GetComponent<Image>();
                SortingItem next = default;
                bool visible = image != null && model != null && model.TryPeek(i + 1, out next) &&
                    itemSprites != null && itemSprites.Length == ItemNames.Length;
                preview.SetActive(visible);
                if (!visible) continue;
                image.sprite = itemSprites[(int)next];
                image.preserveAspect = true;
            }
        }
    }
}
