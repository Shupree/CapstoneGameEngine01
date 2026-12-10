using UnityEngine;

namespace GE.MiniGames.Bomb
{
    // 기존 공통 컨트롤러가 시작·정지·재개·재시도와 결과 1회 통지를 처리합니다. 메인 목숨/씬 전환은 호출하지 않습니다.
    [DisallowMultipleComponent]
    public sealed class BombGame : MiniGameController
    {
        [Tooltip("-1: 재시도마다 무작위 / 0 이상: 검증용 고정 배치")]
        [SerializeField] private int randomSeed = -1;
        public BombModel Model { get; private set; }
        public override string GameId => "MiniGame07";
        // 게임별 PlaySfx를 직접 연결했으므로 공통 기본 소리를 끕니다.
        protected override bool UseDefaultSfx => false;
        public override int Progress => Model?.CutCount ?? 0;
        public override int Target => BombModel.WireCount;
        // 실제 모델의 조작·목표·실패 조건을 안내하며, 공통 시작 화면과 씬 전용 View가 이 문구를 사용합니다.
        public override string StartInstructions =>
            $"A / D  전선 선택    SPACE  절단\n4.7초 안에 전선 {Target}개를 절단하세요.\n화면에 표시된 색상 순서를 따르세요.\n순서가 틀리거나 시간이 끝나면 실패합니다.";

        protected override void OnResetGame() { Model = new BombModel(randomSeed < 0 ? (int?)null : randomSeed); }
        internal override void OnGameInput(GameButtons pressed)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // DEV_CLEAR_CHEAT: 기존 게임과 같은 ZXC 성공 스킵. 출시 시 이 #if~#endif 블록만 삭제합니다.
            var keys = UnityEngine.InputSystem.Keyboard.current;
            if (KeyboardInputEnabled && keys != null && keys.zKey.isPressed && keys.xKey.isPressed && keys.cKey.isPressed
                && (keys.zKey.wasPressedThisFrame || keys.xKey.wasPressedThisFrame || keys.cKey.wasPressedThisFrame))
            { Finish(MiniGameOutcome.Success, "DEV CLEAR (ZXC)"); return; }
#endif
            if (Model == null) return;
            // 동시 좌우 입력은 A 우선, 이동과 절단이 겹치면 이동 후 절단합니다. 길게 누르기는 공통 API가 걸러냅니다.
            int selected = Model.SelectedIndex, cutCount = Model.CutCount;
            if ((pressed & GameButtons.A) != 0) Model.Move(-1);
            else if ((pressed & GameButtons.D) != 0) Model.Move(1);
            if (Model.SelectedIndex != selected) PlaySfx(RetroSound.BombSelect, 0.7f);
            if ((pressed & GameButtons.Space) != 0) Model.Cut();
            // 중간의 올바른 절단만 싹둑 소리를 냅니다(마지막 절단은 공통 클리어음, 오답은 PublishResult).
            if (Model.CutCount > cutCount && Model.Result == BombStep.Running) PlaySfx(RetroSound.BombSnip);
            PublishResult();
        }

        protected override void OnGameTick(float deltaTime)
        {
            if (Model == null) return;
            double before = Model.TimeLeft;
            Model.Step(deltaTime);
            // 남은 3초부터 1초마다 째깍 경고음을 내며, 시간이 줄수록 3반음씩 높여 다급하게 합니다.
            if (Model.Result == BombStep.Running && Model.TimeLeft <= 3.0 && System.Math.Ceiling(Model.TimeLeft) < System.Math.Ceiling(before))
                PlaySfx(RetroSound.BombTick, 1f, (3 - (int)System.Math.Ceiling(Model.TimeLeft)) * 3);
            PublishResult();
        }

        // HTML의 성공·순서 오류·시간 초과를 기존 Completed 계약으로 연결합니다.
        private void PublishResult()
        {
            if (Model.Result == BombStep.Success) Finish(MiniGameOutcome.Success, "폭탄 해체 성공!");
            else if (Model.Result == BombStep.WrongWire && State == MiniGameState.Playing) { PlaySfx(RetroSound.BombBoom); Finish(MiniGameOutcome.Failure, "순서가 틀렸습니다."); }
            else if (Model.Result == BombStep.Timeout && State == MiniGameState.Playing) { PlaySfx(RetroSound.BombBoom); Finish(MiniGameOutcome.Failure, "시간 초과!"); }
            else NotifyChanged();
        }

        // 시작 시 이미 누르고 있던 절단 키는 공통 키 해제 차단이 처리합니다.
        protected override void OnClearInput() { }
        protected override void OnStopGame() { Model = null; }
    }
}
