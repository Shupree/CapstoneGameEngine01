using UnityEngine;
using UnityEngine.InputSystem;

namespace GE.MiniGames.Invaders
{
    // MiniGame05와 같은 공통 수명·결과 계약을 사용하며, 연속 이동/발사 입력만 로컬로 확장합니다.
    [DisallowMultipleComponent]
    public sealed class InvadersGame : MiniGameController
    {
        [SerializeField] private InvadersRules rules = new InvadersRules();
        private GameButtons held, blocked;
        public InvadersModel Model { get; private set; }
        public override string GameId => "MiniGame06";
        // 게임별 PlaySfx를 직접 연결했으므로 공통 기본 소리를 끕니다.
        protected override bool UseDefaultSfx => false;
        public override int Progress => Model?.Kills ?? 0;
        public override int Target => InvadersRules.Goal;
        // 실제 모델의 조작·목표·실패 조건을 안내하며, 공통 시작 화면과 씬 전용 View가 이 문구를 사용합니다.
        // 내부 판정은 그대로 두고 갈매기와 날치 원화에 맞춰 플레이어에게 표시합니다.
        public override string StartInstructions =>
            $"A / D로 갈매기를 좌우로 움직이세요.\nSPACE를 누르고 있으면 연속으로 쏩니다.\n날치 {Target}마리를 모두 잡으면 성공!\n갈매기가 맞거나 날치가 방어선에 닿으면 실패합니다.";

        protected override void OnResetGame() { Model = new InvadersModel(rules); }
        internal override void OnGameInput(GameButtons pressed)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // DEV_CLEAR_CHEAT: 기존 게임과 동일한 ZXC 성공 스킵. 출시 시 이 #if~#endif 블록을 삭제합니다.
            var keys = Keyboard.current;
            if (KeyboardInputEnabled && keys != null && keys.zKey.isPressed && keys.xKey.isPressed && keys.cKey.isPressed
                && (keys.zKey.wasPressedThisFrame || keys.xKey.wasPressedThisFrame || keys.cKey.wasPressedThisFrame))
            { Finish(MiniGameOutcome.Success, "DEV CLEAR (ZXC)"); return; }
#endif
            held = KeyboardInputEnabled ? ReadButtons() : GameButtons.None;
            blocked &= held;
            held &= ~blocked;
        }

        protected override void OnGameTick(float deltaTime)
        {
            if (Model == null) return;
            int horizontal = ((held & GameButtons.D) != 0 ? 1 : 0) - ((held & GameButtons.A) != 0 ? 1 : 0);
            // 모델에는 이벤트가 없으므로 공개 계수의 증감으로 이번 틱에 일어난 일을 알아내 효과음을 냅니다.
            int shots = Model.PlayerShots, enemyShots = Model.EnemyShots, kills = Model.Kills, lives = Model.Lives;
            var result = Model.Step(deltaTime, horizontal, (held & GameButtons.Space) != 0);
            if (Model.PlayerShots > shots) PlaySfx(RetroSound.InvLaser, 0.5f);
            if (Model.EnemyShots > enemyShots) PlaySfx(RetroSound.InvEnemyLaser, 0.5f);
            if (Model.Kills > kills && result != InvadersStep.Success) PlaySfx(RetroSound.InvAlienPop, 0.6f);
            if (Model.Lives < lives && result == InvadersStep.Running) PlaySfx(RetroSound.InvShipHit);
            if (result == InvadersStep.Success) Finish(MiniGameOutcome.Success, "날치 18마리를 모두 잡았습니다!");
            else if (result == InvadersStep.DefenseBreached) { PlaySfx(RetroSound.InvAlarm); Finish(MiniGameOutcome.Failure, "날치가 방어선을 넘었습니다."); }
            else if (result == InvadersStep.ShotDown) { PlaySfx(RetroSound.InvShipExplode); Finish(MiniGameOutcome.Failure, "갈매기가 맞았습니다."); }
        }

        // 시작·정지·재개 시 누른 키를 해제할 때까지 차단합니다. 공통 Start/Tab/결과 입력과 중복되지 않게 합니다.
        protected override void OnClearInput()
        {
            blocked |= held;
            if (isActiveAndEnabled && Keyboard.current != null) blocked |= ReadButtons();
            held = GameButtons.None;
        }
        protected override void OnStopGame() { Model = null; }
    }
}
