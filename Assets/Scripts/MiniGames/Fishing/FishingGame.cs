using UnityEngine;
using UnityEngine.InputSystem;

namespace GE.MiniGames.Fishing
{
    // 공통 시작·정지·재시도와 결과 계약을 유지하며 이 미니게임의 입력만 모델에 전달합니다.
    [DisallowMultipleComponent]
    public sealed class FishingGame : MiniGameController
    {
        public FishingModel Model { get; private set; }
        public override string GameId => "MiniGame11";
        public override int Progress => Mathf.FloorToInt((float)(Model?.Progress ?? 0));
        public override int Target => 100;
        // 실제 모델의 조작·목표·실패 조건을 안내하며, 공통 시작 화면과 씬 전용 View가 이 문구를 사용합니다.
        public override string StartInstructions =>
            $"Space를 누를 때마다 위로 힘이 가해집니다.\n연타로 높이를 조절하세요. 길게 눌러도 힘은 한 번만 적용됩니다.\n물고기가 영역 밖에 있을 때만 10초 제한시간이 줄어듭니다.\n시간이 끝나기 전에 포획률 {Target}%를 채우면 성공!";
        protected override void OnResetGame() { Model = new FishingModel(); }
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
            // 공통 컨트롤러의 새 눌림만 소비하여 길게 누르거나 정지 후 유지한 키가 연타로 처리되지 않게 합니다.
            if ((pressed & GameButtons.Space) != 0) Model.Push();
            CheckResult();
        }
        // Playing에서만 호출되므로 정지 중에는 이동·시간·생성 간격 모두 멈춥니다.
        protected override void OnGameTick(float deltaTime)
        {
            if (Model == null) return;
            Model.Step(deltaTime);
            CheckResult();
        }
        private void CheckResult()
        {
            if (Model.Result == FishingStep.Success) Finish(MiniGameOutcome.Success, "포획 성공!"); else if (Model.Result == FishingStep.Timeout) Finish(MiniGameOutcome.Failure, "시간 초과!");
        }
        // 상태 전환 때 누른 Space는 해제 후 다시 눌러야 합니다. 정지 중 모델의 속도와 위치는 보존합니다.
        protected override void OnClearInput() { }
        protected override void OnStopGame() { Model = null; }
    }
}
