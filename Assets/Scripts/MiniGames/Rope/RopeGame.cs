using UnityEngine;
using UnityEngine.InputSystem;

namespace GE.MiniGames.Rope
{
    // 기존 미니게임의 공통 상태·결과 계약을 사용하고, 누르고 있는 이동 입력만 로컬에서 관리합니다.
    [DisallowMultipleComponent]
    public sealed class RopeGame : MiniGameController
    {
        private GameButtons held, blocked;
        public RopeModel Model { get; private set; }
        public override string GameId => "MiniGame10";
        // 게임별 PlaySfx를 직접 연결했으므로 공통 기본 소리를 끕니다.
        protected override bool UseDefaultSfx => false;
        public override int Progress => Mathf.FloorToInt((float)(RopeModel.Duration - (Model?.TimeLeft ?? RopeModel.Duration)));
        public override int Target => RopeModel.Duration; // 모델과 안내·진행도가 같은 18초 목표를 공유합니다.
        // 실제 모델의 조작·목표·실패 조건을 안내하며, 공통 시작 화면과 씬 전용 View가 이 문구를 사용합니다.
        public override string StartInstructions =>
            $"A / D를 눌러 판의 균형을 조절하세요.\n떨어지는 물건을 판 위에 올린 채 {Target}초 버티면 성공!\n물건이 떨어지거나 판이 46도 이상 기울면 실패합니다.";
        protected override void OnResetGame() { Model = new RopeModel(); }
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
            
        }
        // 공통 Playing 상태에서만 진행하므로 정지 중 물건 이동·판의 관성·타이머가 모두 유지됩니다.
        protected override void OnGameTick(float deltaTime)
        {
            if (Model == null) return;
            int horizontal = ((held & GameButtons.D) != 0 ? 1 : 0) - ((held & GameButtons.A) != 0 ? 1 : 0);
            // 모델에는 이벤트가 없으므로 상자 목록의 개수 변화로 등장·착지·미끄러짐을 알아내 효과음을 냅니다.
            int attached = Model.AttachedBlocks.Count, total = attached + Model.FallingBlocks.Count, dropped = CountDropped();
            Model.Step(deltaTime, horizontal);
            if (Model.Result == RopeStep.Running)
            {
                int nowAttached = Model.AttachedBlocks.Count;
                if (nowAttached + Model.FallingBlocks.Count > total) PlaySfx(RetroSound.RopeSpawn, 0.6f);
                if (nowAttached > attached) PlaySfx(RetroSound.RopeLand, 0.8f);
                if (CountDropped() > dropped) PlaySfx(RetroSound.RopeSlide);
            }
            if (Model.Result == RopeStep.Success) Finish(MiniGameOutcome.Success, $"{Target}초 동안 균형을 지켰습니다!");
            else if (Model.Result == RopeStep.Tilted) { PlaySfx(RetroSound.RopeTiltFail); Finish(MiniGameOutcome.Failure, "판이 너무 기울었습니다."); }
            else if (Model.Result == RopeStep.BallDropped) { PlaySfx(RetroSound.RopeDropFail); Finish(MiniGameOutcome.Failure, "물건이 떨어졌습니다."); }
        }

        private int CountDropped()
        {
            int count = 0;
            foreach (var block in Model.FallingBlocks) if (block.Dropped) count++;
            return count;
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