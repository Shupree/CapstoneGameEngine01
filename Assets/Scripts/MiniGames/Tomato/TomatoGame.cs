using UnityEngine;
using UnityEngine.InputSystem;

namespace GE.MiniGames.Tomato
{
    // 공통 시작·정지·재시도와 결과 계약을 유지하며 이 미니게임의 입력만 모델에 전달합니다.
    [DisallowMultipleComponent]
    public sealed class TomatoGame : MiniGameController
    {
        private GameButtons held, blocked;
        public TomatoModel Model { get; private set; }
        public override string GameId => "MiniGame15";
        // 게임별 PlaySfx를 직접 연결했으므로 공통 기본 소리를 끕니다.
        protected override bool UseDefaultSfx => false;
        public override int Progress => Model?.Catches ?? 0;
        public override int Target => TomatoModel.Goal; // 모델과 공통 목표 UI가 같은 개수를 사용합니다.
        // 실제 모델의 조작·목표·실패 조건을 안내하며, 공통 시작 화면과 씬 전용 View가 이 문구를 사용합니다.
        public override string StartInstructions =>
            $"A / D를 눌러 바구니를 좌우로 옮기세요.\n돌을 피해 토마토 {Target}개를 받으면 성공!\n토마토를 놓치거나 돌을 받으면 실패합니다.";
        protected override void OnResetGame() { Model = new TomatoModel(); }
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
            held = KeyboardInputEnabled ? ReadButtons() : GameButtons.None; blocked &= held; held &= ~blocked;
            // 새 눌림만 공격·선택으로 사용합니다. 방향 동시 입력은 기존 게임처럼 W→A→S→D 우선입니다.
            
            CheckResult();
        }
        // Playing에서만 호출되므로 정지 중에는 이동·시간·생성 간격 모두 멈춥니다.
        protected override void OnGameTick(float deltaTime)
        {
            if (Model == null) return;
            int horizontal = ((held & GameButtons.D) != 0 ? 1 : 0) - ((held & GameButtons.A) != 0 ? 1 : 0);
            int catches = Model.Catches;
            Model.Step(deltaTime, horizontal);
            // 바닥에 떨어진 돌에만 중심잡기의 짧은 착지음을 사용하고, 바구니 충돌은 기존 실패음으로 구분합니다.
            if (Model.RockLanded) PlaySfx(RetroSound.RopeLand, 0.8f);
            // 받은 수가 늘어난 틱에 퐁 소리를 내며, 받을수록 한 음씩(최대 12반음) 높입니다(마지막은 공통 클리어음).
            if (Model.Catches > catches && Model.Result == TomatoStep.Running) PlaySfx(RetroSound.TomatoCatch, 0.8f, Mathf.Min(Model.Catches - 1, 12));
            CheckResult();
        }
        private void CheckResult()
        {
            if (State == MiniGameState.Playing)
            {
                if (Model.Result == TomatoStep.RockCaught) PlaySfx(RetroSound.TomatoRock);
                else if (Model.Result == TomatoStep.Missed) PlaySfx(RetroSound.TomatoSplat);
            }
            if (Model.Result == TomatoStep.Success) Finish(MiniGameOutcome.Success, $"토마토 {Target}개를 모두 받았습니다!"); else if (Model.Result == TomatoStep.RockCaught) Finish(MiniGameOutcome.Failure, "돌을 받았습니다!"); else if (Model.Result == TomatoStep.Missed) Finish(MiniGameOutcome.Failure, "토마토를 놓쳤습니다!");
        }
        // 상태 전환 때 누른 이동 키는 해제 후 다시 눌러야 합니다. 새 눌림 차단은 공통 컨트롤러가 담당합니다.
        protected override void OnClearInput() { blocked |= held; if (isActiveAndEnabled && Keyboard.current != null) blocked |= ReadButtons(); held = GameButtons.None; }
        protected override void OnStopGame() { Model = null; }
    }
}