using UnityEngine;
using UnityEngine.InputSystem;

namespace GE.MiniGames.Baseball
{
    // 공통 시작·정지·재시도와 결과 계약을 유지하며 이 미니게임의 입력만 모델에 전달합니다.
    [DisallowMultipleComponent]
    public sealed class BaseballGame : MiniGameController
    {
        
        public BaseballModel Model { get; private set; }
        public override string GameId => "MiniGame13";
        // 게임별 PlaySfx를 직접 연결했으므로 공통 기본 소리를 끕니다.
        protected override bool UseDefaultSfx => false;
        public override int Progress => Model?.Hits ?? 0;
        public override int Target => BaseballModel.Goal;
        // 실제 모델의 조작·목표·실패 조건을 안내하며, 공통 시작 화면과 씬 전용 View가 이 문구를 사용합니다.
        public override string StartInstructions =>
            $"공 중심이 타격존 안에 오면 SPACE!\n{Target}번 연속 타격하면 성공입니다.\n공이 오기 전이나 타격존 밖에서 치면 실패합니다.\n공을 놓쳐도 실패합니다.";
        protected override void OnResetGame() { Model = new BaseballModel(); }

        protected override void Update()
        {
            // 결과 화면 뒤에서도 스윙 후속 자세는 끝까지 재생합니다.
            if (State == MiniGameState.Succeeded || State == MiniGameState.Failed) Model?.AdvanceSwing(Time.deltaTime);
            base.Update();
        }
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
            
            // 공통 컨트롤러가 전달한 새 Space 입력에만 스윙과 판정을 시작합니다.
            if ((pressed & GameButtons.Space) != 0 && Model.Result == BaseballStep.Running)
            {
                // 휘두르는 소리는 항상, 중간 타격은 딱 소리를 더합니다(마지막 타격은 공통 클리어음, 실패는 CheckResult).
                int hits = Model.Hits;
                Model.Swing();
                PlaySfx(RetroSound.BatSwing, 0.6f);
                if (Model.Hits > hits && Model.Result == BaseballStep.Running) PlaySfx(RetroSound.BatCrack);
            }
            CheckResult();
        }
        // Playing에서만 호출되므로 정지 중에는 이동·시간·생성 간격 모두 멈춥니다.
        protected override void OnGameTick(float deltaTime)
        {
            if (Model == null) return;
            bool active = Model.Active;
            Model.Step(deltaTime);
            // 투수가 공을 던지는 순간(대기 → 진행)에 짧은 신호음을 냅니다.
            if (!active && Model.Active && Model.Result == BaseballStep.Running) PlaySfx(RetroSound.BallPitch, 0.7f);
            CheckResult();
        }
        private void CheckResult()
        {
            if (Model.Result != BaseballStep.Running && Model.Result != BaseballStep.Success && State == MiniGameState.Playing) PlaySfx(RetroSound.BallMiss);
            if (Model.Result == BaseballStep.Success) Finish(MiniGameOutcome.Success, "7번 모두 타격했습니다!"); else if (Model.Result == BaseballStep.Early) Finish(MiniGameOutcome.Failure, "너무 일찍 휘둘렀습니다!"); else if (Model.Result == BaseballStep.Mistimed) Finish(MiniGameOutcome.Failure, "타이밍이 빗나갔습니다!"); else if (Model.Result == BaseballStep.Missed) Finish(MiniGameOutcome.Failure, "공을 놓쳤습니다!");
        }
        // 상태 전환 때 누른 이동 키는 해제 후 다시 눌러야 합니다. 새 눌림 차단은 공통 컨트롤러가 담당합니다.
        protected override void OnClearInput() {  }
        protected override void OnStopGame() { Model = null; }
    }
}
