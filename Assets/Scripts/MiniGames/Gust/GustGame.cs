using UnityEngine;
using UnityEngine.InputSystem;

namespace GE.MiniGames.Gust
{
    // 공통 시작·정지·재시도와 결과 계약을 유지하며 이 미니게임의 입력만 모델에 전달합니다.
    [DisallowMultipleComponent]
    public sealed class GustGame : MiniGameController
    {
        
        private int moveDirection;
        private double moveLeft;
        public GustModel Model { get; private set; }
        public override string GameId => "MiniGame16";
        // 게임별 PlaySfx를 직접 연결했으므로 공통 기본 소리를 끕니다.
        protected override bool UseDefaultSfx => false;
        public override int Progress => Mathf.FloorToInt((float)(GustModel.Duration - (Model?.TimeLeft ?? GustModel.Duration)));
        // 초 사이에도 모델 틱에 맞춰 생존 진행 바가 차오릅니다.
        public override float ProgressRatio => 1f - (float)(Model?.TimeLeft ?? GustModel.Duration) / GustModel.Duration;
        public override int Target => GustModel.Duration; // 시간과 공통 진행도는 모델의 18초 목표를 사용합니다.
        // 실제 모델의 조작·목표·실패 조건을 안내하며, 공통 시작 화면과 씬 전용 View가 이 문구를 사용합니다.
        public override string StartInstructions =>
            $"바람이 왼쪽으로 밀어냅니다.\nA / D를 연타해 좌우로 이동하세요.\nSTOP 후 33%는 역풍이 불지 않습니다. 실제 바람을 보고 {Target}초 버티세요.\n어느 쪽이든 벽에 닿으면 실패합니다.";
        protected override void OnResetGame() { Model = new GustModel(); moveLeft = 0; }
        internal override void OnGameInput(GameButtons pressed)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // DEV_CLEAR_CHEAT: 기존 게임과 동일한 ZXC 성공 스킵. 출시 시 이 #if~#endif 블록만 삭제합니다.
            var keys = Keyboard.current;
            if (KeyboardInputEnabled && keys != null && keys.zKey.isPressed && keys.xKey.isPressed && keys.cKey.isPressed
                && (keys.zKey.wasPressedThisFrame || keys.xKey.wasPressedThisFrame || keys.cKey.wasPressedThisFrame))
            { Finish(MiniGameOutcome.Success, "DEV CLEAR (ZXC)"); return; }
#endif
            if (Model == null) return;
            
            // 공통 입력의 새 눌림마다 0.12초만 이동합니다. 반대 키는 남은 이동을 즉시 전환합니다.
            int direction = ((pressed & GameButtons.D) != 0 ? 1 : 0) - ((pressed & GameButtons.A) != 0 ? 1 : 0);
            if (direction == 0) return;
            moveLeft = (moveDirection == direction ? moveLeft : 0) + .12;
            moveDirection = direction;
        }
        // Playing에서만 호출되므로 정지 중에는 이동·시간·생성 간격 모두 멈춥니다.
        protected override void OnGameTick(float deltaTime)
        {
            if (Model == null) return;
            bool warning = Model.Warning, stop = Model.StopActive;
            // 입력이 끝난 프레임의 남은 시간에는 바람만 적용합니다.
            double movement = System.Math.Min(moveLeft, deltaTime);
            Model.Step(movement, moveDirection);
            moveLeft -= movement;
            Model.Step(deltaTime - movement);
            // 바람 경고가 켜질 때 삐삐, 실제 역풍으로 바뀔 때 바람 소리를 냅니다.
            if (Model.Result == GustStep.Running)
            {
                if (!warning && Model.Warning) PlaySfx(RetroSound.GustWarn, 0.7f);
                if (!stop && Model.StopActive && Model.WindDirection > 0) PlaySfx(RetroSound.GustBlow);
            }
            CheckResult();
        }
        private void CheckResult()
        {
            if (Model.Result == GustStep.Success) Finish(MiniGameOutcome.Success, $"{Target}초 동안 버텼습니다!");
            else if (Model.Result == GustStep.WallHit && State == MiniGameState.Playing) { PlaySfx(RetroSound.GustWall); Finish(MiniGameOutcome.Failure, "벽에 부딪혔습니다!"); }
        }
        // 정지 전 남은 이동을 비웁니다. 재개 시 누르고 있는 키는 공통 컨트롤러가 해제까지 차단합니다.
        protected override void OnClearInput() { moveLeft = 0; }
        protected override void OnStopGame() { Model = null; }
    }
}
