using System;

namespace GE.MiniGames
{
    // 00은 공통 컨트롤러와 R 입력을 재사용하지만 성공/실패 결과를 만들지 않는 안내 화면입니다.
    public sealed class MiniGameStartScreen : MiniGameController
    {
        public override string GameId => "MiniGame00";
        public override int Progress => 0;
        public override int Target => 0;
        public event Action StartRequested;
        private bool requested;

        // 버튼과 MiniGameTestUI의 R 입력 모두 StartGame을 호출하며 다음 틱에서 한 번만 전환합니다.
        protected override void OnGameTick(float deltaTime)
        {
            if (requested || StartRequested == null) return;
            requested = true;
            StartRequested.Invoke();
        }
        internal override void OnGameInput(GameButtons pressed) { }
        protected override void OnResetGame() { requested = false; }
        protected override void OnStopGame() { }
        protected override void OnClearInput() { }
    }
}
