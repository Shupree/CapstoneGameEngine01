using UnityEngine;
using UnityEngine.InputSystem;

namespace GE.MiniGames.SafeZone
{
    // 기존 미니게임의 공통 상태·결과 계약을 사용하고, 누르고 있는 이동 입력만 로컬에서 관리합니다.
    [DisallowMultipleComponent]
    public sealed class SafeZoneGame : MiniGameController
    {
        private GameButtons held, blocked;
        public SafeZoneModel Model { get; private set; }
        public override string GameId => "MiniGame12";
        // 게임별 PlaySfx를 직접 연결했으므로 공통 기본 소리를 끕니다.
        protected override bool UseDefaultSfx => false;
        public override int Progress => Model?.Dodged ?? 0;
        public override int Target => SafeZoneModel.Goal; // 공통 숫자 UI에는 생존 시간 대신 회피한 공격 묶음 수를 전달합니다.
        // 실제 모델의 조작·목표·실패 조건을 안내하며, 공통 시작 화면과 씬 전용 View가 이 문구를 사용합니다.
        public override string StartInstructions =>
            $"W A S D로 우주선을 움직이세요.\n한 줄기 또는 두 줄기 경고 영역이 1초 뒤 공격으로 바뀝니다.\n광선을 {Target}번 피하면 성공!\n공격 중인 영역에 닿으면 실패합니다.";
        protected override void OnResetGame() { Model = new SafeZoneModel(); }

        protected override void Update()
        {
            // 마지막 광선도 결과 화면 뒤에서 후광만 1초간 이어집니다.
            if (State == MiniGameState.Succeeded) Model?.AdvanceBacklights(Time.deltaTime);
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
            
        }
        // 공통 Playing 상태에서만 진행하므로 정지 중 플레이어·공격 영역·회피 횟수가 모두 유지됩니다.
        protected override void OnGameTick(float deltaTime)
        {
            if (Model == null) return;
            int horizontal = ((held & GameButtons.D) != 0 ? 1 : 0) - ((held & GameButtons.A) != 0 ? 1 : 0);
            int vertical = ((held & GameButtons.S) != 0 ? 1 : 0) - ((held & GameButtons.W) != 0 ? 1 : 0);
            // 공격 목록의 변화로 경고 등장·타격 시작·회피 성공을 알아내 효과음을 냅니다.
            int attacks = Model.Attacks.Count, striking = CountStriking(), dodged = Model.Dodged;
            Model.Step(deltaTime, horizontal, vertical);
            if (Model.Result == SafeZoneStep.Running)
            {
                if (attacks == 0 && Model.Attacks.Count > 0) PlaySfx(RetroSound.ZoneWarn, 0.7f);
                if (CountStriking() > striking) PlaySfx(RetroSound.ZoneStrike, 0.7f);
                if (Model.Dodged > dodged) PlaySfx(RetroSound.ZoneDodge, 0.6f);
            }
            if (Model.Result == SafeZoneStep.Success) Finish(MiniGameOutcome.Success, $"광선을 {Target}번 피했습니다!");
            else if (Model.Result == SafeZoneStep.Hit) { PlaySfx(RetroSound.ZoneZapped); Finish(MiniGameOutcome.Failure, "광선에 맞았습니다."); }
        }

        private int CountStriking()
        {
            int count = 0;
            foreach (var attack in Model.Attacks) if (attack.Striking) count++;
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
