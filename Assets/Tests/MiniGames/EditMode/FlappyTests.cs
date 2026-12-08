using GE.MiniGames.FlappyBird;
using NUnit.Framework;
using UnityEngine;

namespace GE.MiniGames.Tests
{
    // 전체 진행 시스템을 생성하지 않고 실제 플래피 모델과 공통 입력 경로만 검증합니다.
    public sealed class FlappyTests
    {
        [Test]
        public void HeldSpace_OnlyFlapsOnPressEdge()
        {
            var owner = new GameObject("Flappy input test");
            try
            {
                var game = owner.AddComponent<FlappyGame>();
                game.StartGame(); game.ProcessFrame(0, GameButtons.None);
                game.ProcessFrame(0.1f, GameButtons.Space);
                float firstVelocity = game.Model.Velocity;
                game.ProcessFrame(0.1f, GameButtons.Space);
                Assert.That(game.Model.Velocity, Is.LessThan(firstVelocity));
                game.ProcessFrame(0f, GameButtons.None);
                game.ProcessFrame(0f, GameButtons.Space);
                Assert.That(game.Model.Velocity, Is.EqualTo(game.Model.Rules.FlapSpeed));
            }
            finally { Object.DestroyImmediate(owner); }
        }

        [Test]
        public void PauseAndDisable_PreserveProgressAndIgnoreHeldInput()
        {
            var owner = new GameObject("Flappy pause test");
            try
            {
                var game = owner.AddComponent<FlappyGame>();
                game.StartGame(); game.ProcessFrame(0, GameButtons.None);
                game.ProcessFrame(0.1f, GameButtons.Space);
                game.PauseGame(); float y = game.Model.BirdY;
                game.ProcessFrame(1f, GameButtons.Space);
                Assert.That(game.Model.BirdY, Is.EqualTo(y));
                owner.SetActive(false); owner.SetActive(true);
                game.ResumeGame(); game.ProcessFrame(0, GameButtons.Space);
                float velocity = game.Model.Velocity;
                game.ProcessFrame(0.1f, GameButtons.Space);
                Assert.That(game.Model.Velocity, Is.LessThan(velocity));
                game.ResetGame(); Assert.That(game.Progress, Is.Zero);
                Assert.That(game.State, Is.EqualTo(MiniGameState.Ready));
                game.StopGame(); Assert.That(game.Model, Is.Null);
            }
            finally { Object.DestroyImmediate(owner); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void BothScreenBoundaries_Fail(bool flap)
        {
            var model = new FlappyModel(new FlappyRules { randomSeed = 2 });
            for (int i = 0; i < 1000 && model.Result == FlappyStep.Running; i++)
            { if (flap) model.Flap(); model.Step(0.01f); }
            Assert.That(model.Result, Is.EqualTo(FlappyStep.BoundaryCollision));
            Assert.That(model.Passed, Is.Zero);
        }

        [TestCase(-2.8f)]
        [TestCase(2.8f)]
        public void EitherPipe_FailsWithoutAwardingPoint(float gap)
        {
            var model = new FlappyModel(new FlappyRules());
            model.Pipes[0].X = FlappyRules.BirdX;
            model.Pipes[0].GapY = gap;
            model.Step(0.01f);
            Assert.That(model.Result, Is.EqualTo(FlappyStep.PipeCollision));
            Assert.That(model.Passed, Is.Zero);
        }

        [Test]
        // 현재 보정된 물고기 판정 폭을 기준으로 통과 시점과 중복 집계를 검사합니다.
        public void TrailingEdge_MustClearEntireBird_AndScoresOnlyOnce()
        {
            var model = new FlappyModel(new FlappyRules());
            model.Pipes[0].X = FlappyRules.BirdX - model.BirdHalfSize.x - model.Rules.pipeWidth / 2f + 0.05f;
            model.Step(0.001f); Assert.That(model.Passed, Is.Zero);
            model.Step(0.03f); Assert.That(model.Passed, Is.EqualTo(1));
            model.Step(0.1f); Assert.That(model.Passed, Is.EqualTo(1));
            Assert.That(model.Pipes[0].Counted, Is.True);
        }

        [Test]
        public void LongFrame_CannotTunnelThroughPipe()
        {
            var model = new FlappyModel(new FlappyRules { pipeSpeed = 6 });
            model.Pipes[0].X = FlappyRules.BirdX + 1f;
            model.Pipes[0].GapY = -2.8f;
            Assert.That(model.Step(0.4f), Is.EqualTo(FlappyStep.PipeCollision));
        }

        [Test]
        public void EighteenthPair_SendsSuccessExactlyOnce()
        {
            var owner = new GameObject("Flappy success test");
            try
            {
                var game = owner.AddComponent<FlappyGame>();
                int completions = 0;
                game.Completed += result => { completions++; Assert.That(result.Outcome, Is.EqualTo(MiniGameOutcome.Success)); };
                game.StartGame(); game.ProcessFrame(0, GameButtons.None);
                for (int i = 0; i < FlappyRules.Goal; i++)
                {
                    game.Model.Pipes[i].X = -5f;
                    game.ProcessFrame(0.001f, GameButtons.None);
                    Assert.That(game.Progress, Is.EqualTo(i + 1));
                    Assert.That(game.State, Is.EqualTo(i == FlappyRules.Goal - 1 ? MiniGameState.Succeeded : MiniGameState.Playing));
                }
                game.ProcessFrame(1f, GameButtons.Space);
                Assert.That(completions, Is.EqualTo(1));
                Assert.That(game.Progress, Is.EqualTo(18));
            }
            finally { Object.DestroyImmediate(owner); }
        }

        [Test]
        public void Failure_SendsOnceAndRetryRequiresRelease()
        {
            var owner = new GameObject("Flappy failure test");
            try
            {
                var game = owner.AddComponent<FlappyGame>();
                var view = owner.AddComponent<FlappyView>();
                view.Configure(game, null, null, null, null, null, null, null, null, null, null);
                int completions = 0;
                game.Completed += result => { completions++; Assert.That(result.Outcome, Is.EqualTo(MiniGameOutcome.Failure)); };
                view.ProcessStartInput(false); view.ProcessStartInput(true);
                game.ProcessFrame(0, GameButtons.None);
                for (int i = 0; i < 50; i++) game.ProcessFrame(0.1f, GameButtons.None);
                Assert.That(game.State, Is.EqualTo(MiniGameState.Failed));
                Assert.That(completions, Is.EqualTo(1));
                view.ProcessStartInput(true); Assert.That(game.State, Is.EqualTo(MiniGameState.Failed));
                view.ProcessStartInput(false); view.ProcessStartInput(true);
                Assert.That(game.State, Is.EqualTo(MiniGameState.Playing));
                Assert.That(game.Progress, Is.Zero);
                Assert.That(game.RunId, Is.EqualTo(2));
            }
            finally { Object.DestroyImmediate(owner); }
        }

        [TestCase(0)]
        [TestCase(17)]
        [TestCase(42)]
        public void DefaultBalance_AllEighteenPairsAreReachable(int seed)
        {
            var model = new FlappyModel(new FlappyRules { randomSeed = seed });
            // 간단한 자동 조작으로 모든 기본 배치의 도달 가능성을 검사합니다. 실제 난이도 평가는 별도입니다.
            for (int frame = 0; frame < 6000 && model.Result == FlappyStep.Running; frame++)
            {
                float goal = 0;
                foreach (var pipe in model.Pipes)
                    if (!pipe.Counted) { goal = pipe.GapY; break; }
                if (model.BirdY < goal - 0.25f && model.Velocity <= 0) model.Flap();
                model.Step(1f / 60f);
            }
            Assert.That(model.Result, Is.EqualTo(FlappyStep.Success));
            Assert.That(model.Passed, Is.EqualTo(18));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TransparentContactPassesUntilOpaquePixelsOverlap(bool upper)
        {
            // 두 2×2 영역을 겹치고 서로 다른 열에 픽셀을 둡니다. 천장 해초는 위아래가 뒤집힙니다.
            var model = new FlappyModel(new FlappyRules { gapHeight = 4 });
            model.BirdHalfSize = Vector2.one / FlappyRules.PixelsPerUnit;
            model.BirdMask = new bool[2, 2];
            model.BirdMask[0, 0] = true;
            var pipe = model.Pipes[0];
            pipe.X = FlappyRules.BirdX;
            pipe.GapY = upper ? -2.06f : 2.18f;
            var mask = new bool[2, 2];
            int row = upper ? 1 : 0;
            mask[1, row] = true;
            if (upper) pipe.UpperMask = mask; else pipe.LowerMask = mask;
            Assert.That(model.Step(0.001f), Is.EqualTo(FlappyStep.Running));
            mask[0, row] = true;
            Assert.That(model.Step(0.001f), Is.EqualTo(FlappyStep.PipeCollision));
        }

        // 이미지가 없는 모델도 위·아래 해초별 판정 폭을 사용합니다.
        [TestCase(false)]
        [TestCase(true)]
        public void NativeSizeCollision_UsesEachSeaweedWidth(bool upper)
        {
            var model = new FlappyModel(new FlappyRules { gapHeight = 4.5f });
            model.BirdHalfSize = new Vector2(1.32f, 0.96f);
            var pipe = model.Pipes[0];
            pipe.LowerWidth = upper ? 0.5f : 1.68f;
            pipe.UpperWidth = upper ? 1.68f : 0.5f;
            pipe.GapY = upper ? -1.6f : 1.6f;
            pipe.X = FlappyRules.BirdX + 2f;
            Assert.That(model.Step(0.001f), Is.EqualTo(FlappyStep.PipeCollision));
            Assert.That(model.Passed, Is.Zero);
        }

        [Test]
        public void NativeSizeScore_WaitsForFishAndWiderSeaweedToClear()
        {
            var model = new FlappyModel(new FlappyRules { gapHeight = 4.5f });
            model.BirdHalfSize = new Vector2(1.32f, 0.96f);
            var pipe = model.Pipes[0];
            pipe.LowerWidth = 1.32f; pipe.UpperWidth = 1.68f;
            pipe.X = FlappyRules.BirdX - 1.32f - 1.68f / 2 + 0.05f;
            model.Step(0.001f);
            Assert.That(model.Passed, Is.Zero);
            model.Step(0.03f);
            Assert.That(model.Passed, Is.EqualTo(1));
        }
    }
}
