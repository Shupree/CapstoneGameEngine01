using GE.MiniGames.Sorting;
using NUnit.Framework;
using UnityEngine;

namespace GE.MiniGames.Tests
{
    // 기존 공통 입력 경로를 그대로 호출해 규칙·실행당 결과·재시도의 계약을 검증합니다.
    public sealed class SortingTests
    {
        [Test]
        public void Preview_FollowsActualOrderWithoutConsuming_AndShrinksAtEnd()
        {
            var model = new SortingModel(18, 8);
            while (model.Remaining > 0)
            {
                int remaining = model.Remaining;
                var current = model.Current;
                Assert.That(model.TryPeek(0, out var peekedCurrent), Is.True);
                Assert.That(peekedCurrent, Is.EqualTo(current));
                bool hasNext = model.TryPeek(1, out var next);
                bool hasSecond = model.TryPeek(2, out var second);
                // 조회를 반복해도 추첨하거나 현재 물건을 소비하지 않는지 확인합니다.
                Assert.That(model.TryPeek(1, out var repeated), Is.EqualTo(hasNext));
                Assert.That(repeated, Is.EqualTo(next));
                Assert.That(model.Current, Is.EqualTo(current));
                Assert.That(model.Remaining, Is.EqualTo(remaining));
                Assert.That(hasNext, Is.EqualTo(remaining > 1));
                Assert.That(hasSecond, Is.EqualTo(remaining > 2));
                model.Submit(SortingModel.RequiredChoice(current));
                if (hasNext) Assert.That(model.Current, Is.EqualTo(next));
                if (hasSecond)
                {
                    Assert.That(model.TryPeek(1, out var shifted), Is.True);
                    Assert.That(shifted, Is.EqualTo(second));
                }
            }
            Assert.That(model.TryPeek(0, out _), Is.False);
            Assert.That(model.TryPeek(1, out _), Is.False);
            Assert.That(model.TryPeek(2, out _), Is.False);
        }

        [TestCase(-1)]
        [TestCase(1000)]
        [TestCase(int.MaxValue)]
        public void Preview_InvalidOffsetReturnsFalse(int offset)
        {
            // 큰 오프셋도 인덱스 덧셈 전에 거부하여 표시 코드가 잘못 조회해도 예외를 내지 않습니다.
            var model = new SortingModel(18, 8);
            Assert.That(model.TryPeek(offset, out _), Is.False);
            Assert.That(model.Correct, Is.Zero);
        }

        [Test]
        public void EighteenToysWin_DiscardOnlyAdvancesQueue()
        {
            var model = new SortingModel(18, 8);
            // 기타는 득점하지 않으며 마지막 곰·로봇 처리만 성공을 반환합니다.
            int toys = 0, discarded = 0;
            while (!model.IsFinished)
            {
                int remaining = model.Remaining;
                var choice = SortingModel.RequiredChoice(model.Current);
                if (choice == SortingChoice.Discard) discarded++; else toys++;
                Assert.That(model.Submit(choice), Is.EqualTo(toys == 18 ? SortingStep.Success : SortingStep.Correct));
                Assert.That(model.Correct, Is.EqualTo(toys));
                Assert.That(model.Remaining, Is.EqualTo(remaining - 1));
            }
            Assert.That(discarded, Is.GreaterThan(0));
            Assert.That(model.Submit(SortingChoice.Left), Is.EqualTo(SortingStep.AlreadyFinished));
            Assert.That(model.Correct, Is.EqualTo(18));
        }

        [TestCase(SortingItem.Box, SortingChoice.Left)]
        [TestCase(SortingItem.Bottle, SortingChoice.Right)]
        [TestCase(SortingItem.Stone, SortingChoice.Discard)]
        [TestCase(SortingItem.Leaf, SortingChoice.Discard)]
        [TestCase(SortingItem.Bolt, SortingChoice.Discard)]
        public void AllFiveItems_HaveDefinedKeys(SortingItem item, SortingChoice expected)
        {
            Assert.That(SortingModel.RequiredChoice(item), Is.EqualTo(expected));
        }

        [Test]
        public void GroupProbabilities_AreThirds_AndDummiesAreUniform()
        {
            // 고정 시드의 충분한 표본으로 그룹 확률과 더미 내 조건부 확률을 각각 확인합니다.
            var model = new SortingModel(90000, 123);
            var counts = new int[5];
            while (!model.IsFinished)
            {
                counts[(int)model.Current]++;
                model.Submit(SortingModel.RequiredChoice(model.Current));
            }
            Assert.That(counts[0], Is.InRange(44000, 46000));
            Assert.That(counts[1], Is.InRange(44000, 46000));
            for (int i = 2; i < 5; i++) Assert.That(counts[i], Is.InRange(14000, 16000));
        }

        [Test]
        public void HeldAndSimultaneousKeys_DoNotConsumeExtraObjects()
        {
            var owner = new GameObject("Sorting input test");
            try
            {
                var game = owner.AddComponent<SortingGame>();
                game.StartGame(); game.ProcessFrame(0, GameButtons.None);
                game.ProcessFrame(0, GameButtons.A | GameButtons.D | GameButtons.Space);
                Assert.That(game.Progress, Is.Zero);
                game.ProcessFrame(0, GameButtons.None);
                var current = game.Model.Current;
                var key = KeyFor(current);
                game.ProcessFrame(0, key);
                for (int i = 0; i < 60; i++) game.ProcessFrame(0.1f, key);
                Assert.That(game.Progress, Is.EqualTo(SortingModel.RequiredChoice(current) == SortingChoice.Discard ? 0 : 1));
                Assert.That(game.State, Is.EqualTo(MiniGameState.Playing));
            }
            finally { Object.DestroyImmediate(owner); }
        }

        [Test]
        public void PauseResume_BlocksQueuedInput_AndKeepsCurrentObject()
        {
            var owner = new GameObject("Sorting pause test");
            try
            {
                var game = owner.AddComponent<SortingGame>();
                game.StartGame(); game.ProcessFrame(0, GameButtons.None);
                var current = game.Model.Current;
                var key = KeyFor(current);
                game.ProcessFrame(0, GameButtons.Tab);
                game.ProcessFrame(1, GameButtons.Tab | key);
                Assert.That(game.State, Is.EqualTo(MiniGameState.Paused));
                game.ProcessFrame(0, key);
                game.ProcessFrame(0, GameButtons.Tab | key);
                game.ProcessFrame(1, key);
                game.ProcessFrame(1, key);
                Assert.That(game.Progress, Is.Zero);
                Assert.That(game.Model.Current, Is.EqualTo(current));
                game.ProcessFrame(0, GameButtons.None);
                game.ProcessFrame(0, key); FinishMotion(game);
                Assert.That(game.Progress, Is.EqualTo(SortingModel.RequiredChoice(current) == SortingChoice.Discard ? 0 : 1));
            }
            finally { Object.DestroyImmediate(owner); }
        }

        [Test]
        public void FailureAndRetry_ResetEighteen_ThenSuccessNotifiesOnce_AndStopCleansModel()
        {
            var owner = new GameObject("Sorting lifecycle test");
            try
            {
                var game = owner.AddComponent<SortingGame>();
                int results = 0;
                game.Completed += result => results++;
                game.StartGame(); game.ProcessFrame(0, GameButtons.None);
                for (int i = 0; i < 4; i++)
                { game.ProcessFrame(0, KeyFor(game.Model.Current)); FinishMotion(game); game.ProcessFrame(0, GameButtons.None); }
                var wrong = KeyFor(game.Model.Current) == GameButtons.A ? GameButtons.D : GameButtons.A;
                game.ProcessFrame(0, wrong); FinishMotion(game);
                Assert.That(game.State, Is.EqualTo(MiniGameState.Failed));
                for (int i = 0; i < 5; i++) game.ProcessFrame(0, wrong);
                Assert.That(results, Is.EqualTo(1));
                game.StartGame(); game.ProcessFrame(0, GameButtons.None);
                Assert.That(game.Progress, Is.Zero);
                Assert.That(game.Target, Is.EqualTo(18));
                Assert.That(game.RunId, Is.EqualTo(2));
                while (!game.Model.IsFinished)
                { game.ProcessFrame(0, KeyFor(game.Model.Current)); FinishMotion(game); game.ProcessFrame(0, GameButtons.None); }
                Assert.That(game.State, Is.EqualTo(MiniGameState.Succeeded));
                Assert.That(results, Is.EqualTo(2));
                game.StopGame();
                Assert.That(game.Model, Is.Null);
                Assert.That(results, Is.EqualTo(2));
            }
            finally { Object.DestroyImmediate(owner); }
        }

        // 모델 판정은 0.18초 이동 후 이루어집니다. 같은 키 유지로 다음 물건이 소비되지 않아야 합니다.
        private static void FinishMotion(SortingGame game) { game.ProcessFrame(.1f, GameButtons.None); game.ProcessFrame(.1f, GameButtons.None); }

        private static GameButtons KeyFor(SortingItem item)
        {
            var choice = SortingModel.RequiredChoice(item);
            return choice == SortingChoice.Left ? GameButtons.A : choice == SortingChoice.Right ? GameButtons.D : GameButtons.Space;
        }
    }
}
