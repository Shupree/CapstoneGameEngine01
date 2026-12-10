using GE.MiniGames.Stack;
using NUnit.Framework;
using UnityEngine;

namespace GE.MiniGames.Tests
{
    // 공통 기본 효과음(게임별 연결이 없는 미니게임)과 게임별 연결이 겹치지 않는지 확인합니다.
    // 편집 모드라 소스는 만들지 않고 컨트롤러가 요청한 마지막 소리(LastSfx)만 비교합니다.
    public sealed class MiniGameSfxTests
    {
        // 게임별 PlaySfx가 없는 새 미니게임을 흉내 냅니다. Space는 아무 일도 하지 않고, W는 진행도를 1 올리며, S는 실패합니다.
        private sealed class DefaultSfxProbe : MiniGameController
        {
            private int progress;
            public override string GameId => "SfxProbe";
            public override int Progress => progress;
            public override int Target => 5;
            internal override void OnGameInput(GameButtons pressed)
            {
                if ((pressed & GameButtons.S) != 0) Finish(MiniGameOutcome.Failure, "probe failure");
            }
            protected override void OnGameTick(float deltaTime) { if (pendingScore) { progress++; pendingScore = false; } }
            internal bool pendingScore;
            protected override void OnResetGame() { progress = 0; pendingScore = false; }
            protected override void OnStopGame() { }
            protected override void OnClearInput() { }
        }

        private GameObject owner;

        [TearDown]
        public void TearDown() { if (owner != null) Object.DestroyImmediate(owner); }

        private T Begin<T>() where T : MiniGameController
        {
            owner = new GameObject("Sfx test");
            var game = owner.AddComponent<T>();
            game.ResetGame();
            game.StartGame();
            game.ProcessFrame(0f, GameButtons.None); // 시작 직후 공통 컨트롤러가 건너뛰는 첫 틱을 소비합니다.
            return game;
        }

        [Test]
        public void DefaultSfx_InputBlip_ProgressScore_FailureWrong()
        {
            var game = Begin<DefaultSfxProbe>();
            game.ProcessFrame(0.016f, GameButtons.None);
            Assert.That(game.LastSfx, Is.Null, "입력·진행이 없는 프레임에는 소리를 내지 않습니다.");

            game.ProcessFrame(0.016f, GameButtons.Space);
            Assert.That(game.LastSfx, Is.EqualTo(RetroSound.Blip));

            game.ProcessFrame(0.016f, GameButtons.None);
            game.pendingScore = true;
            game.ProcessFrame(0.016f, GameButtons.None);
            Assert.That(game.LastSfx, Is.EqualTo(RetroSound.Score));
            Assert.That(game.Progress, Is.EqualTo(1));

            game.ProcessFrame(0.016f, GameButtons.S);
            Assert.That(game.State, Is.EqualTo(MiniGameState.Failed));
            Assert.That(game.LastSfx, Is.EqualTo(RetroSound.Wrong), "실패 입력은 삑 대신 실패음으로 끝납니다.");
        }

        [Test]
        public void DefaultSfx_TabOnlyInput_DoesNotBlip()
        {
            var game = Begin<DefaultSfxProbe>();
            game.ExternalPauseControl = true;
            game.ProcessFrame(0.016f, GameButtons.Tab);
            Assert.That(game.LastSfx, Is.Null);
        }

        [Test]
        public void EverySound_SynthesizesAudibleShortClip_AndPitchVariantsDiffer()
        {
            // 목록의 모든 소리가 비어 있지 않고 1초 안에 끝나는지, 반음 변형이 별도 클립으로 만들어지는지 확인합니다.
            foreach (RetroSound sound in System.Enum.GetValues(typeof(RetroSound)))
            {
                var clip = RetroSfx.Get(sound);
                var data = new float[clip.samples];
                clip.GetData(data, 0);
                float peak = 0f;
                foreach (float v in data) peak = Mathf.Max(peak, Mathf.Abs(v));
                Assert.That(peak, Is.GreaterThan(0.1f), sound.ToString());
                Assert.That(clip.length, Is.LessThan(1f), sound.ToString());
                Assert.That(RetroSfx.Get(sound), Is.SameAs(clip), "같은 소리는 캐시를 재사용합니다.");
            }
            Assert.That(RetroSfx.Get(RetroSound.StackPlace, 4), Is.Not.SameAs(RetroSfx.Get(RetroSound.StackPlace)));
        }

        [Test]
        public void CustomSfxGame_UsesOwnSoundsInsteadOfDefault()
        {
            // 쌓기는 게임별로 놓기 소리를 연결했으므로 공통 삑 대신 전용 StackPlace(또는 빗나간 StackMiss)가 남아야 합니다.
            var game = Begin<StackGame>();
            game.ProcessFrame(0.016f, GameButtons.Space);
            Assert.That(game.State, Is.Not.EqualTo(MiniGameState.Ready));
            Assert.That(game.LastSfx, Is.EqualTo(RetroSound.StackPlace).Or.EqualTo(RetroSound.StackMiss));
        }
    }
}
