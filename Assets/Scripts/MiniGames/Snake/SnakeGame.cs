using UnityEngine;

namespace GE.MiniGames.Snake
{
    [DisallowMultipleComponent]
    public sealed class SnakeGame : MiniGameController
    {
        [Header("Snake rules")]
        // 모델과 씬 생성기가 같은 규격을 사용해야 격자선과 벽 판정이 일치합니다.
        public const int BoardWidth = 10;
        public const int BoardHeight = 7;
        [SerializeField, Min(0.05f)] private float moveInterval = 0.2f; // 초당 5칸, 30/60fps에서 각각 6/12프레임 간격입니다.
        // 사과 목표는 18개로 통일하며 생성 위치와 뱀 이동 규칙은 유지합니다.
        private const int TargetApples = 18;
        [SerializeField, Min(1)] private int initialLength = 3; // 머리 포함 세 칸으로 시작하고 재시도 시에도 복원합니다.
        [Tooltip("-1: random each attempt; 0 or more: repeatable testing seed.")]
        [SerializeField] private int randomSeed = -1;

        private float elapsed;
        public SnakeModel Model { get; private set; }
        public override string GameId => "MiniGame01";
        // 게임별 PlaySfx를 직접 연결했으므로 공통 기본 소리를 끕니다.
        protected override bool UseDefaultSfx => false;
        public override int Progress => Model?.ApplesEaten ?? 0;
        public override int Target => Model?.TargetApples ?? TargetApples;
        public float MoveInterval => moveInterval;
        // 실제 모델의 조작·목표·실패 조건을 안내하며, 공통 시작 화면과 씬 전용 View가 이 문구를 사용합니다.
        public override string StartInstructions =>
            $"W A S D  방향 전환\n사과 {Target}개를 먹으면 성공!\n벽이나 자신의 몸에 닿으면 실패합니다.";

        // 시작/재시도 시 모델을 새로 만들어 몸·사과·점수를 초기화하고, 이전 이동 타이머도 제거합니다.
        protected override void OnResetGame()
        {
            initialLength = Mathf.Clamp(initialLength, 1, BoardWidth - 1);
            moveInterval = Mathf.Max(0.05f, moveInterval);
            Model = new SnakeModel(BoardWidth, BoardHeight, TargetApples, initialLength,
                randomSeed < 0 ? (int?)null : randomSeed);
            elapsed = 0f;
        }

        internal override void OnGameInput(GameButtons pressed)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // DEV_CLEAR_CHEAT: 개발용 Z+X+C 성공 스킵. 출시 시 이 #if~#endif 블록만 삭제하면 됩니다.
            // 공통 성공 이벤트를 사용하며, 새 눌림만 받아 다음 게임의 연속 스킵을 막습니다.
            var keys = UnityEngine.InputSystem.Keyboard.current;
            if (KeyboardInputEnabled && keys != null && keys.zKey.isPressed && keys.xKey.isPressed && keys.cKey.isPressed
                && (keys.zKey.wasPressedThisFrame || keys.xKey.wasPressedThisFrame || keys.cKey.wasPressedThisFrame))
            {
                Finish(MiniGameOutcome.Success, "DEV CLEAR (ZXC)");
                return;
            }
#endif
            // 같은 프레임에 여러 방향을 누르면 W→A→S→D 우선순위로 한 방향만 예약합니다.
            if ((pressed & GameButtons.W) != 0) Model.QueueDirection(Vector2Int.up);
            else if ((pressed & GameButtons.A) != 0) Model.QueueDirection(Vector2Int.left);
            else if ((pressed & GameButtons.S) != 0) Model.QueueDirection(Vector2Int.down);
            else if ((pressed & GameButtons.D) != 0) Model.QueueDirection(Vector2Int.right);
        }

        protected override void OnGameTick(float deltaTime)
        {
            elapsed += deltaTime;
            if (elapsed + 0.000001f < moveInterval) return;
            // 프레임당 최대 한 칸만 이동해 일시적인 지연 뒤 여러 칸이 한꺼번에 진행되지 않게 합니다.
            elapsed = Mathf.Min(elapsed - moveInterval, moveInterval);
            Vector2Int previousDirection = Model.Direction;
            SnakeStepResult result = Model.Step();
            // 입력 예약과 실제 회전 사이의 시차를 없애고, 충돌한 칸에서는 충돌음만 냅니다.
            if (Model.Direction != previousDirection && result != SnakeStepResult.HitWall && result != SnakeStepResult.HitBody)
                PlaySfx(RetroSound.SnakeTurn, 0.6f);
            // 실패 Finish는 Completed를 통해 MainGame의 MiniGameManager.OnMiniGameFailed로 연결되어 목숨을 차감합니다.
            // 목숨이 남으면 결과 화면에서 R 재시도를 받고, 성공 후 다음 씬 전환은 매니저가 담당합니다.
            if (result == SnakeStepResult.Won) Finish(MiniGameOutcome.Success, "사과 목표를 달성했습니다!");
            else if (result == SnakeStepResult.HitWall) { PlaySfx(RetroSound.SnakeHitWall); Finish(MiniGameOutcome.Failure, "벽에 부딪혔습니다."); }
            else if (result == SnakeStepResult.HitBody) { PlaySfx(RetroSound.SnakeHitBody); Finish(MiniGameOutcome.Failure, "몸에 부딪혔습니다."); }
            else
            {
                // 마지막 사과(성공)는 메인의 공통 클리어음이 맡으므로 중간 사과만 먹는 소리를 냅니다. 먹을수록 한 음씩 높아집니다.
                if (result == SnakeStepResult.AteApple) PlaySfx(RetroSound.SnakeEat, 1f, Mathf.Min(Model.ApplesEaten - 1, 12));
                NotifyChanged();
            }
        }

        protected override void OnClearInput() { Model?.ClearPendingInput(); }
        protected override void OnStopGame() { elapsed = 0f; Model = null; }
    }
}
