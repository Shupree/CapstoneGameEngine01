using UnityEngine;

namespace GE.MiniGames.Dino
{
    // 목숨·씬 전환·정지·재시도 입력·결과 중복 방지는 기존 공통 구현을 그대로 사용합니다.
    [DisallowMultipleComponent]
    public sealed class DinoGame : MiniGameController
    {
        [SerializeField] private DinoRules rules = new DinoRules();
        [SerializeField] private DinoArt art;
        public DinoModel Model { get; private set; }
        private bool duckArmed;
        public DinoRules Settings => rules;
        public DinoArt Art => art;
        public override string GameId => "MiniGame04";
        // 게임별 PlaySfx를 직접 연결했으므로 공통 기본 소리를 끕니다.
        protected override bool UseDefaultSfx => false;
        public override int Progress => Mathf.FloorToInt(Model?.Distance ?? 0);
        // 장애물이 이동한 실제 거리를 진행 바에 반영합니다.
        public override float ProgressRatio => Model?.Progress01 ?? 0;
        // HUD와 공통 결과 집계도 1.5배로 늘어난 실제 목표 거리를 사용합니다.
        public override int Target => Mathf.CeilToInt(Model?.Rules.GoalDistance ?? rules.GoalDistance);
        // 실제 모델의 조작·목표·실패 조건을 안내하며, 공통 시작 화면과 씬 전용 View가 이 문구를 사용합니다.
        public override string StartInstructions =>
            $"SPACE 점프 / S 누르는 동안 숙이기\n장애물을 피해 목표 깃발까지 달리세요.\n낮은 새는 점프, 중간 새는 점프 또는 숙이기, 높은 새는 그대로 통과하세요.\n장애물에 닿으면 실패합니다.";

        public void Configure(DinoRules settings, DinoArt appearance) { rules = settings; art = appearance; }
        protected override void OnResetGame()
        {
            Model?.Dispose(); Model = null;
            // 에디터의 씬 제작 단계에서는 물리 씬을 생성하지 않습니다.
            if (Application.isPlaying && art != null) Model = new DinoModel(rules, art);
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
            // 숙이기는 유지 입력, 점프는 새 눌림으로 받습니다. 정지 시 숙이기를 해제합니다.
            bool held = KeyboardInputEnabled && UnityEngine.InputSystem.Keyboard.current?.sKey.isPressed == true;
            if (!held) duckArmed = true;
            bool wasDucking = Model != null && Model.Ducking;
            Model?.SetDuck(held && duckArmed);
            // 숙이기 시작한 순간에만 스윽 소리를 냅니다(유지 중 반복 없음).
            if (Model != null && !wasDucking && Model.Ducking) PlaySfx(RetroSound.DinoDuck, 0.7f);
            if ((pressed & GameButtons.Space) != 0 && Model != null)
            {
                // 땅에 있을 때만 실제로 뛰므로 그때만 점프음을 냅니다.
                bool couldJump = Model.Grounded;
                Model.Jump();
                if (couldJump && (!Model.Grounded || Model.Velocity > 0f)) PlaySfx(RetroSound.DinoJump, 0.7f);
            }
        }
        protected override void OnGameTick(float deltaTime)
        {
            if (Model == null) return;
            bool wasAirborne = !Model.Grounded;
            var result = Model.Step(deltaTime);
            if (wasAirborne && Model.Grounded && result != DinoStep.Collision) PlaySfx(RetroSound.DinoLand, 0.6f);
            // 공통 결과 UI를 재사용하되 거리형 게임의 실패 원인을 명시합니다.
            if (result == DinoStep.Collision) { PlaySfx(RetroSound.DinoHit); Finish(MiniGameOutcome.Failure, "실패: 장애물에 부딪혔습니다."); }
            else if (result == DinoStep.Success) Finish(MiniGameOutcome.Success, "목표지점에 도착했습니다!");
            else NotifyChanged();
        }
        // 시작·정지·재시도 때 자세를 초기화하고, S를 한 번 놓은 뒤 새 숙이기를 받습니다.
        protected override void OnClearInput() { duckArmed = false; Model?.SetDuck(false); }
        protected override void OnStopGame() { Model?.Dispose(); Model = null; }
    }
}
