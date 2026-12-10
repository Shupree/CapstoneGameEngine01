using UnityEngine;

namespace GE.MiniGames.Merge2048
{
    // 기존 공통 상태·목숨 결과 계약을 재사용합니다. 이 게임은 제한 시간과 별도 물리를 사용하지 않습니다.
    [DisallowMultipleComponent]
    public sealed class Merge2048Game : MiniGameController
    {
        [Tooltip("-1: 재시도마다 무작위 / 0 이상: 검증용 고정 배치")]
        [SerializeField] private int randomSeed = -1;
        public Merge2048Model Model { get; private set; }
        public override string GameId => "MiniGame09";
        // 게임별 PlaySfx를 직접 연결했으므로 공통 기본 소리를 끕니다.
        protected override bool UseDefaultSfx => false;
        public override int Progress => Model?.HighestTile ?? 0;
        public override int Target => Merge2048Model.Goal;
        // 실제 모델의 조작·목표·실패 조건을 안내하며, 공통 시작 화면과 씬 전용 View가 이 문구를 사용합니다.
        public override string StartInstructions =>
            $"W A S D  타일 밀기\n같은 숫자끼리 합쳐 {Target} 타일을 만드세요.\n더 이상 이동하거나 합칠 수 없으면 실패합니다.";

        protected override void OnResetGame() { Model = new Merge2048Model(randomSeed < 0 ? (int?)null : randomSeed); }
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
            // 기존 스네이크처럼 새 눌림당 한 방향만 처리하며 동시 입력은 W→A→S→D 우선입니다. Space는 플레이 중 무시합니다.
            int tilesBefore = CountTiles();
            bool moved;
            if ((pressed & GameButtons.W) != 0) moved = Model.Move(MergeDirection.Up);
            else if ((pressed & GameButtons.A) != 0) moved = Model.Move(MergeDirection.Left);
            else if ((pressed & GameButtons.S) != 0) moved = Model.Move(MergeDirection.Down);
            else if ((pressed & GameButtons.D) != 0) moved = Model.Move(MergeDirection.Right);
            else return;
            // 움직이면 새 타일이 하나 생기므로, 타일 수가 (이전 + 1)보다 적으면 합쳐진 것입니다. 못 움직이면 막힌 소리를 냅니다.
            if (Model.Result == MergeStep.Running)
            {
                if (!moved) PlaySfx(RetroSound.TileBlocked, 0.7f);
                else if (CountTiles() < tilesBefore + 1) PlaySfx(RetroSound.TileMerge, 0.8f, MergePitch());
                else PlaySfx(RetroSound.TileSlide, 0.6f);
            }
            if (Model.Result == MergeStep.Success) Finish(MiniGameOutcome.Success, "128 타일을 만들었습니다!");
            else if (Model.Result == MergeStep.NoMoves) { PlaySfx(RetroSound.TileLose); Finish(MiniGameOutcome.Failure, "더 이상 움직일 수 없습니다."); }
            else NotifyChanged();
        }

        // 입력이 없는 동안 보드를 바꾸지 않습니다. 정지·재개·재시도 키 차단은 공통 컨트롤러가 담당합니다.
        protected override void OnGameTick(float deltaTime) { }

        // 가장 큰 타일이 4→8→…→64로 커질수록 합치는 소리를 2반음씩 높입니다(128은 성공이라 공통 클리어음).
        private int MergePitch()
        {
            int highest = 2;
            foreach (int tile in Model.Tiles) highest = Mathf.Max(highest, tile);
            return Mathf.Clamp((Mathf.RoundToInt(Mathf.Log(highest, 2f)) - 2) * 2, 0, 12);
        }

        private int CountTiles()
        {
            int count = 0;
            foreach (int tile in Model.Tiles) if (tile != 0) count++;
            return count;
        }
        protected override void OnClearInput() { }
        protected override void OnStopGame() { Model = null; }
    }
}
