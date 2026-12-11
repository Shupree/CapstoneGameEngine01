using System;
using System.Collections.Generic;
using GE.MiniGames.Snake;
using NUnit.Framework;
using UnityEngine;

namespace GE.MiniGames.Tests
{
    public sealed class SnakeModelTests
    {
        [Test]
        public void DefaultBoardStartsCenteredFacingRightWithAnUnoccupiedApple()
        {
            var model = new SnakeModel(10, 10, 5, seed: 7);

            Assert.That(model.Body.Count, Is.EqualTo(3));
            Assert.That(model.Body[0], Is.EqualTo(new Vector2Int(5, 5)));
            Assert.That(model.Body[1], Is.EqualTo(new Vector2Int(4, 5)));
            Assert.That(model.Body[2], Is.EqualTo(new Vector2Int(3, 5)));
            Assert.That(model.Direction, Is.EqualTo(Vector2Int.right));
            Assert.That(model.ApplesEaten, Is.Zero);
            Assert.That(model.IsFinished, Is.False);
            AssertAppleIsFree(model);
        }

        [Test]
        public void InvalidConfigurationIsRejectedAndLongStartingSnakeIsClamped()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new SnakeModel(1, 10, 5));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SnakeModel(10, 1, 5));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SnakeModel(int.MaxValue, 2, 5));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SnakeModel(10, 10, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SnakeModel(10, 10, 98));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SnakeModel(10, 10, 5, 0));
            var clamped = new SnakeModel(4, 4, 5, 99, 7);
            Assert.That(clamped.Body.Count, Is.EqualTo(3));
            Assert.That(clamped.Body[0].x, Is.EqualTo(2));
        }

        [Test]
        public void TwoTurnsAreValidatedInOrderAndExecutedOnSeparateTicks()
        {
            var model = new SnakeModel(10, 10, 5, seed: 7);
            Assert.That(model.QueueDirection(Vector2Int.left), Is.False);
            Assert.That(model.QueueDirection(Vector2Int.right), Is.False);
            Assert.That(model.QueueDirection(Vector2Int.zero), Is.False);
            Assert.That(model.QueueDirection(new Vector2Int(1, 1)), Is.False);
            Assert.That(model.QueueDirection(Vector2Int.up), Is.True);
            // 오른쪽에서 위로 꺾은 다음에는 왼쪽을 예약할 수 있지만 아래쪽은 역방향입니다.
            Assert.That(model.QueueDirection(Vector2Int.up), Is.False);
            Assert.That(model.QueueDirection(Vector2Int.down), Is.False);
            Assert.That(model.QueueDirection(Vector2Int.left), Is.True);
            Assert.That(model.QueueDirection(Vector2Int.down), Is.False);

            model.Step();
            Assert.That(model.Body[0], Is.EqualTo(new Vector2Int(5, 6)));
            Assert.That(model.Direction, Is.EqualTo(Vector2Int.up));
            Assert.That(model.QueueDirection(Vector2Int.down), Is.True);
            model.Step();
            Assert.That(model.Body[0], Is.EqualTo(new Vector2Int(4, 6)));
            model.Step();
            Assert.That(model.Body[0], Is.EqualTo(new Vector2Int(4, 5)));
        }

        [Test]
        public void ClearPendingInputDiscardsAnUnexecutedTurn()
        {
            var model = new SnakeModel(10, 10, 5, seed: 7);
            model.QueueDirection(Vector2Int.up);
            model.QueueDirection(Vector2Int.left);
            model.ClearPendingInput();
            model.Step();
            Assert.That(model.Body[0], Is.EqualTo(new Vector2Int(6, 5)));
            Assert.That(model.Direction, Is.EqualTo(Vector2Int.right));
        }

        [Test]
        public void WallHitEndsImmediatelyAndFurtherStepsDoNothing()
        {
            var model = new SnakeModel(10, 10, 5, seed: 7);
            for (int i = 0; i < 4; i++)
                Assert.That(model.Step(), Is.Not.EqualTo(SnakeStepResult.HitWall));
            var before = new List<Vector2Int>(model.Body);

            Assert.That(model.Step(), Is.EqualTo(SnakeStepResult.HitWall));
            Assert.That(model.IsFinished, Is.True);
            Assert.That(model.Body, Is.EqualTo(before));
            Assert.That(model.QueueDirection(Vector2Int.up), Is.False);
            Assert.That(model.Step(), Is.EqualTo(SnakeStepResult.AlreadyFinished));
            Assert.That(model.Body, Is.EqualTo(before));
        }

        [Test]
        public void SelfCollisionEndsWithoutMovingTheBody()
        {
            var model = FindModel(5, m => m.Apple != new Vector2Int(5, 6) &&
                m.Apple != new Vector2Int(4, 6) && m.Apple != new Vector2Int(4, 5));
            TurnAndStep(model, Vector2Int.up);
            TurnAndStep(model, Vector2Int.left);
            var before = new List<Vector2Int>(model.Body);

            model.QueueDirection(Vector2Int.down);
            Assert.That(model.Step(), Is.EqualTo(SnakeStepResult.HitBody));
            Assert.That(model.IsFinished, Is.True);
            Assert.That(model.Body, Is.EqualTo(before));
        }

        [Test]
        public void VacatingTailCanBeEnteredOnANonGrowthTick()
        {
            var model = FindModel(4, m => m.Apple != new Vector2Int(5, 6) &&
                m.Apple != new Vector2Int(4, 6) && m.Apple != new Vector2Int(4, 5));
            TurnAndStep(model, Vector2Int.up);
            TurnAndStep(model, Vector2Int.left);
            Vector2Int previousTail = model.Body[model.Body.Count - 1];

            model.QueueDirection(Vector2Int.down);
            Assert.That(model.Step(), Is.EqualTo(SnakeStepResult.Moved));
            Assert.That(model.Body[0], Is.EqualTo(previousTail));
            Assert.That(model.IsFinished, Is.False);
        }

        [Test]
        public void AppleAddsOneSegmentAndExactlyOnePoint()
        {
            var model = FindModel(3, m => m.Apple == m.Body[0] + Vector2Int.down * 3);
            model.QueueDirection(Vector2Int.down); // 가장자리 한 줄을 피한 안쪽 사과로 접근합니다.
            model.Step(); model.Step(); // 머리에서 세 칸 떨어진 사과까지 접근한 뒤 성장 틱을 검사합니다.
            Vector2Int previousTail = model.Body[model.Body.Count - 1];

            Assert.That(model.Step(), Is.EqualTo(SnakeStepResult.AteApple));
            Assert.That(model.Body.Count, Is.EqualTo(4));
            Assert.That(model.Body[3], Is.EqualTo(previousTail));
            Assert.That(model.ApplesEaten, Is.EqualTo(1));
            Assert.That(model.IsFinished, Is.False);
            AssertAppleIsFree(model);
        }

        [Test]
        public void ResetClearsGrowthFinishAndPendingInputAndRecreatesSeededStart()
        {
            var model = FindModel(3, m => m.Apple == m.Body[0] + Vector2Int.down * 3);
            Vector2Int initialApple = model.Apple;
            var initialBody = new List<Vector2Int>(model.Body);
            model.QueueDirection(Vector2Int.down);
            model.Step(); model.Step(); model.Step(); // 거리 제한을 지킨 사과를 먹은 뒤 재시도합니다.
            while (!model.IsFinished)
                model.Step();
            model.Reset();
            model.QueueDirection(Vector2Int.up);
            model.Reset();

            Assert.That(model.Body, Is.EqualTo(initialBody));
            Assert.That(model.ApplesEaten, Is.Zero);
            Assert.That(model.IsFinished, Is.False);
            Assert.That(model.Direction, Is.EqualTo(Vector2Int.right));
            Assert.That(model.Apple, Is.EqualTo(initialApple));
            Assert.That(model.HasApple, Is.True);
            model.QueueDirection(Vector2Int.down);
            model.Step(); model.Step();
            Assert.That(model.Step(), Is.EqualTo(SnakeStepResult.AteApple));
            Assert.That(model.Body[0], Is.EqualTo(new Vector2Int(5, 2)));
        }

        [TestCase(5)]
        [TestCase(8)]
        public void SafeCycleReachesGoalWithDeferredSpawns(int target)
        {
            // 모든 칸을 도는 경로로 이동하며 먼 빈칸이 없어 생성이 보류되는 경우도 검사합니다.
            // 바깥 한 줄을 제외한 생성 공간이 남는 8×8 보드로 순환합니다.
            var route = new List<Vector2Int>();
            for(int x=0;x<8;x++) route.Add(new Vector2Int(x,0));
            for(int y=1;y<8;y++) for(int x=1;x<8;x++) route.Add(new Vector2Int(y%2==1?8-x:x,y));
            for(int y=7;y>0;y--) route.Add(new Vector2Int(0,y));
            var cycle=route.ToArray();

            for (int seed = 0; seed < 32; seed++)
            {
                var model = new SnakeModel(8, 8, target, 1, seed);
                int index = Array.IndexOf(cycle, model.Body[0]);
                SnakeStepResult result = SnakeStepResult.Moved;
                for (int step = 0; step < cycle.Length * target * 3 && !model.IsFinished; step++)
                {
                    if(model.HasApple) AssertAppleIsFree(model);
                    int next = (index + 1) % cycle.Length;
                    model.QueueDirection(cycle[next] - cycle[index]);
                    result = model.Step();
                    Assert.That(result, Is.Not.EqualTo(SnakeStepResult.HitWall));
                    Assert.That(result, Is.Not.EqualTo(SnakeStepResult.HitBody));
                    index = next;
                }

                Assert.That(result, Is.EqualTo(SnakeStepResult.Won), $"Seed {seed}");
                Assert.That(model.IsFinished, Is.True);
                Assert.That(model.ApplesEaten, Is.EqualTo(target));
                Assert.That(model.Body.Count, Is.EqualTo(1 + target));
                Assert.That(model.HasApple, Is.False, "A win must not spawn another apple.");
                var body = new List<Vector2Int>(model.Body);
                Assert.That(model.Step(), Is.EqualTo(SnakeStepResult.AlreadyFinished));
                Assert.That(model.Body, Is.EqualTo(body));
            }
        }

        [Test]
        public void TenBySevenBoardSpawnsOnEveryEligibleInteriorCell()
        {
            // 가장자리·몸통·인접 칸을 제외하고, 작은 보드에서는 정확히 두 칸 떨어진 자리도 사용합니다.
            var spawned = new HashSet<Vector2Int>();
            var model = new SnakeModel(10, 7, 18, 5, 0);
            var expected = new HashSet<Vector2Int>();
            for (int y = 1; y < model.Height - 1; y++)
                for (int x = 1; x < model.Width - 1; x++)
                {
                    var cell = new Vector2Int(x, y);
                    var delta = cell - model.Body[0];
                    if (Math.Abs(delta.x) + Math.Abs(delta.y) >= 2) expected.Add(cell);
                }
            expected.ExceptWith(model.Body);
            for (int seed = 0; seed < 1024; seed++)
            {
                model = new SnakeModel(10, 7, 18, 5, seed);
                Assert.That(model.HasApple, Is.True);
                spawned.Add(model.Apple);
            }
            Assert.That(spawned, Is.EquivalentTo(expected));
        }

        [Test]
        public void AppleNeverSpawnsWithinTwoCellsOfHeadOrOuterRow()
        {
            // 고정 시드 집합으로 머리 거리 제한과 가장자리 한 줄의 완전 제외를 검사합니다.
            int edges=0;
            for(int seed=0;seed<5000;seed++)
            {
                var model=new SnakeModel(10,10,5,seed:seed);
                var a=model.Apple; var h=model.Body[0];
                Assert.That(Math.Abs(a.x-h.x)+Math.Abs(a.y-h.y),Is.GreaterThan(2));
                if(a.x<1 || a.x>=9 || a.y<1 || a.y>=9) edges++;
            }
            Assert.That(edges,Is.Zero);
        }

        [Test]
        public void ApplesNeverSpawnOnTheInitialBodyAcrossSeeds()
        {
            for (int seed = 0; seed < 256; seed++)
                AssertAppleIsFree(new SnakeModel(10, 10, 5, seed: seed));
        }

        private static SnakeModel FindModel(int length, Predicate<SnakeModel> matches)
        {
            // Find a reproducible initial apple without any mutation-only test API.
            for (int seed = 0; seed < 10000; seed++)
            {
                var model = new SnakeModel(10, 10, 5, length, seed);
                if (matches(model))
                    return model;
            }
            Assert.Fail("No matching deterministic seed was found.");
            return null;
        }

        private static void TurnAndStep(SnakeModel model, Vector2Int direction)
        {
            Assert.That(model.QueueDirection(direction), Is.True);
            Assert.That(model.Step(), Is.EqualTo(SnakeStepResult.Moved));
        }

        private static void AssertAppleIsFree(SnakeModel model)
        {
            Assert.That(model.HasApple, Is.True);
            Assert.That(model.Apple.x, Is.InRange(0, model.Width - 1));
            Assert.That(model.Apple.y, Is.InRange(0, model.Height - 1));
            Assert.That(model.Apple.x, Is.InRange(1, model.Width - 2));
            Assert.That(model.Apple.y, Is.InRange(1, model.Height - 2));
            Assert.That(model.Body, Has.No.Member(model.Apple));
        }
    }
}
