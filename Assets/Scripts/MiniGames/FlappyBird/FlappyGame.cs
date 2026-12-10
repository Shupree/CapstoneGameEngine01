using UnityEngine;

namespace GE.MiniGames.FlappyBird
{
    // 외부 시스템은 기존 Completed 계약만 구독합니다. 씬 전환과 목숨을 직접 다루지 않습니다.
    [DisallowMultipleComponent]
    public sealed class FlappyGame : MiniGameController
    {
        [SerializeField] private FlappyRules rules = new FlappyRules();
        public FlappyModel Model { get; private set; }
        public override string GameId => "MiniGame02";
        // 게임별 PlaySfx를 직접 연결했으므로 공통 기본 소리를 끕니다.
        protected override bool UseDefaultSfx => false;
        public override int Progress => Model?.Passed ?? 0;
        public override int Target => FlappyRules.Goal;
        // 실제 모델의 조작·목표·실패 조건을 안내하며, 공통 시작 화면과 씬 전용 View가 이 문구를 사용합니다.
        public override string StartInstructions =>
            $"SPACE를 누를 때마다 물고기가 위로 헤엄칩니다.\n해초 사이를 {Target}번 통과하면 성공!\n해초나 화면 위·아래 경계에 닿으면 실패합니다.";

        // 표시 계층의 원본 배율로 판정 크기를 확정한 뒤 첫 프레임을 진행합니다.
        protected override void OnResetGame()
        {
            Model = new FlappyModel(rules);
            GetComponent<FlappyView>()?.ConfigureVisualBounds(Model);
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
            // 공통 API가 눌림 순간만 전달하므로 키 유지로 연속 날갯짓하지 않습니다.
            if ((pressed & GameButtons.Space) != 0) { Model.Flap(); PlaySfx(RetroSound.FishSwim, 0.7f); }
        }
        protected override void OnGameTick(float deltaTime)
        {
            int passedBefore = Model.Passed;
            var result = Model.Step(deltaTime);
            if (result == FlappyStep.Success) Finish(MiniGameOutcome.Success, $"해초 사이를 {Target}번 통과했습니다!");
            else if (result == FlappyStep.PipeCollision) { PlaySfx(RetroSound.FishHit); Finish(MiniGameOutcome.Failure, "해초에 부딪혔습니다."); }
            else if (result == FlappyStep.BoundaryCollision) { PlaySfx(RetroSound.FishHit); Finish(MiniGameOutcome.Failure, "화면 경계에 부딪혔습니다."); }
            else
            {
                // 통과 수가 늘어난 틱에만 득점음을 냅니다(마지막 통과는 공통 클리어음).
                if (Model.Passed > passedBefore) PlaySfx(RetroSound.FishPass, 0.8f);
                NotifyChanged();
            }
        }
        // 입력 예약과 별도 물리를 사용하지 않아 공통 정지·숨김 시 추가 진행이 없습니다.
        protected override void OnClearInput() { }
        protected override void OnStopGame() { Model = null; }
        private void OnValidate() { rules = (rules ?? new FlappyRules()).ValidatedCopy(); }
    }
}
