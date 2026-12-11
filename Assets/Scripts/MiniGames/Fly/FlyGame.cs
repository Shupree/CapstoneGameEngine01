using UnityEngine;
using UnityEngine.InputSystem;

namespace GE.MiniGames.Fly
{
    // 기존 미니게임의 공통 상태·결과 계약을 사용하고, 누르고 있는 이동 입력만 로컬에서 관리합니다.
    [DisallowMultipleComponent]
    public sealed class FlyGame : MiniGameController
    {
        private GameButtons held, blocked;
        public FlyModel Model { get; private set; }
        public override string GameId => "MiniGame17";
        // 게임별 PlaySfx를 직접 연결했으므로 공통 기본 소리를 끕니다.
        protected override bool UseDefaultSfx => false;
        public override int Progress => Model?.Hits ?? 0;
        public override int Target => FlyModel.Goal;
        // 실제 모델의 조작·목표·실패 조건을 안내하며, 공통 시작 화면과 씬 전용 View가 이 문구를 사용합니다.
        public override string StartInstructions =>
            $"W A S D  파리채 이동    SPACE  내려찍기\n그림자를 파리에 맞춰 {Target}마리를 잡으세요.\n내려찍으면 {FlyModel.WindupSeconds + FlyModel.RecoverySeconds:0.00}초 동안 움직일 수 없습니다.\n가까이 오래 머물면 파리가 도망갑니다.";
        protected override void OnResetGame() { Model = new FlyModel(); }

        protected override void Update()
        {
            if (State == MiniGameState.Succeeded) Model?.AdvanceAnimation(Time.deltaTime);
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
            held = KeyboardInputEnabled ? ReadButtons() : GameButtons.None;
            blocked &= held; held &= ~blocked;
            // 입력은 내려찍기만 시작합니다. 선딜과 복귀 중에 누른 키는 예약하지 않습니다.
            if ((pressed & GameButtons.Space) != 0) Model?.Swing();
        }
        // 공통 Playing 상태에서만 진행하므로 정지 중 물리·타이머·파리 이동이 모두 유지됩니다.
        protected override void OnGameTick(float deltaTime)
        {
            if (Model == null) return;
            int horizontal = ((held & GameButtons.D) != 0 ? 1 : 0) - ((held & GameButtons.A) != 0 ? 1 : 0);
            int vertical = ((held & GameButtons.S) != 0 ? 1 : 0) - ((held & GameButtons.W) != 0 ? 1 : 0);
            // 착지 상태는 파리마다 다르므로 이번 프레임에 이륙한 개체가 있을 때만 한 번 재생합니다.
            bool tookOff = Model.Step(deltaTime, horizontal, vertical);
            // 마지막 타격은 공통 클리어음에 맡기고 나머지 점수·효과음은 착지 프레임에 동기화합니다.
            if (Model.Success)
            {
                Finish(MiniGameOutcome.Success, "파리 5마리를 모두 잡았습니다!");
                return;
            }
            if (tookOff) PlaySfx(RetroSound.FlyBuzz, 0.5f);
            if (Model.Impact == FlyImpact.Hit)
            {
                PlaySfx(RetroSound.FlySwat);
                NotifyChanged();
            }
            else if (Model.Impact == FlyImpact.Miss) PlaySfx(RetroSound.FlyWhiff, 0.6f);
        }
        // 시작·정지·재개 때 누른 이동 키는 놓은 뒤 다시 눌러야 합니다. 기존 Invaders 입력 처리와 같습니다.
        protected override void OnClearInput()
        {
            blocked |= held;
            if (isActiveAndEnabled && Keyboard.current != null) blocked |= ReadButtons();
            held = GameButtons.None;
        }
        protected override void OnStopGame() { Model = null; }
    }
}
