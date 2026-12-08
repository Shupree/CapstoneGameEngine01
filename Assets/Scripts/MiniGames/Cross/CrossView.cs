using UnityEngine;
using UnityEngine.UI;

namespace GE.MiniGames.Cross
{
    // 입력과 결과는 공통 컨트롤러가 처리하고, 이 뷰는 모델과 같은 원본 픽셀 격자에서 코스만 스크롤합니다.
    [DefaultExecutionOrder(100)]
    public sealed class CrossView : MonoBehaviour
    {
        [SerializeField] private CrossGame game;
        [SerializeField] private RectTransform courseRoot;
        [SerializeField] private Image player;
        [SerializeField] private Image[] cars;
        [SerializeField] private Sprite[] snails;
        private const float StepDuration = .1f;
        private CrossModel shownModel;
        private Vector2 shownPosition, stepStart, stepTarget;
        private float stepElapsed;

        // 씬 빌더가 배치한 풀숲과 표시 슬롯을 재사용해 재시도 때 계층을 다시 만들지 않습니다.
        public void Configure(CrossGame controller, RectTransform course, Image character, Image[] vehicles, Sprite[] variants)
        {
            game = controller;
            courseRoot = course;
            player = character;
            cars = vehicles;
            snails = variants;
        }

        private void LateUpdate() => Refresh(Time.deltaTime);

        // 캡처와 씬 저장을 위한 재표시는 이동 시간을 추가로 소비하지 않습니다.
        public void Refresh() => Refresh(0f);

        private void Refresh(float deltaTime)
        {
            var model = game.Model;
            if (model == null) return;
            var target = new Vector2(model.PlayerX, model.PlayerY);
            if (model != shownModel || game.State != MiniGameState.Playing && game.State != MiniGameState.Paused)
            {
                // 새 판과 결과 화면에서는 판정이 확정된 칸에 맞춥니다.
                shownModel = model;
                stepStart = stepTarget = shownPosition = target;
                stepElapsed = StepDuration;
            }
            else if (game.State == MiniGameState.Playing)
            {
                // 연속 입력은 현재 보이는 위치에서 이어가고, 일시정지 중에는 보간 시간도 멈춥니다.
                if (target != stepTarget)
                {
                    stepStart = shownPosition;
                    stepTarget = target;
                    stepElapsed = 0f;
                }
                stepElapsed = Mathf.Min(stepElapsed + deltaTime, StepDuration);
                shownPosition = Vector2.Lerp(stepStart, stepTarget, Mathf.SmoothStep(0f, 1f, stepElapsed / StepDuration));
            }
            var pixel = Vector2Int.RoundToInt(shownPosition);
            int top = Mathf.Clamp(Mathf.RoundToInt(pixel.y + CrossModel.PlayerSize * .5f - CrossModel.ViewportHeight * .65f),
                0, CrossModel.Height - CrossModel.ViewportHeight);
            courseRoot.anchoredPosition = new Vector2(0, top + (CrossModel.ViewportHeight - CrossModel.Height) * .5f);
            Place(player, pixel.x, pixel.y);
            for (int i = 0; i < cars.Length; i++)
            {
                var image = cars[i];
                bool active = i < model.Cars.Count;
                if (image.gameObject.activeSelf != active) image.gameObject.SetActive(active);
                if (!active) continue;
                var snail = model.Cars[i];
                image.sprite = snails[i % snails.Length];
                // 원화는 왼쪽을 향합니다. 오른쪽 이동 시 중심을 축으로 그림과 판정을 함께 뒤집습니다.
                image.rectTransform.localScale = new Vector3(-snail.Direction, 1, 1);
                Place(image, CrossModel.PixelX(snail.X), CrossModel.ActorTop(snail.Row));
            }
        }

        // 원본 좌상단 좌표를 Canvas 중심 좌표로 옮겨 홀수 높이의 필드에서도 픽셀 경계를 보존합니다.
        private static void Place(Image image, int left, int top)
        {
            var rect = image.rectTransform;
            rect.anchoredPosition = new Vector2(left + (rect.sizeDelta.x - CrossModel.Width) * .5f,
                (CrossModel.Height - rect.sizeDelta.y) * .5f - top);
        }
    }
}
