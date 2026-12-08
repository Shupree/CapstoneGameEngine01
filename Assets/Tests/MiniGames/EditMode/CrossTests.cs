using System.Linq;
using GE.MiniGames.Cross;
using NUnit.Framework;
using UnityEngine;

namespace GE.MiniGames.Tests
{
    // 공통 입력/결과 계약과 HTML의 격자·속도·차선 규칙을 검증하며 기존 씬이나 데이터는 사용하지 않습니다.
    public sealed class CrossTests
    {
        [Test]
        public void SeededLanes_MatchPrototypeRangesAndRestartLayout()
        {
            var first = new CrossModel(42); var second = new CrossModel(42);
            Assert.That(first.PlayerColumn, Is.EqualTo(5)); Assert.That(first.PlayerRow, Is.EqualTo(CrossModel.RoadRows));
            for (int row = 1; row < CrossModel.RoadRows; row++)
            {
                if (CrossModel.IsSafeRow(row)) { Assert.That(first.Cars.Any(c => c.Row == row), Is.False); continue; } // 휴식 행에는 차가 없어야 합니다.
                var cars = first.Cars.Where(c => c.Row == row).ToArray();
                Assert.That(cars.Length, Is.InRange(1, 2));
                foreach (var car in cars)
                {
                    Assert.That(car.Speed, Is.InRange(.96f / (.01666f * 5), 2.56f / (.01666f * 5)));
                    Assert.That(car.Direction, Is.EqualTo(cars[0].Direction));
                    Assert.That(car.Speed, Is.EqualTo(cars[0].Speed));
                }
            }
            Assert.That(first.Cars.Select(c => c.X), Is.EqualTo(second.Cars.Select(c => c.X)));
        }

        [Test]
        public void BoundsAndDiagonalInput_CannotLeaveStartingZone()
        {
            var model = new CrossModel(0);
            model.Move(0, 1); model.Move(1, -1);
            Assert.That(model.PlayerRow, Is.EqualTo(CrossModel.RoadRows)); Assert.That(model.PlayerColumn, Is.EqualTo(5));
            for (int i = 0; i < 20; i++) model.Move(-1, 0);
            Assert.That(model.PlayerColumn, Is.Zero);
            for (int i = 0; i < 20; i++) model.Move(1, 0);
            Assert.That(model.PlayerColumn, Is.EqualTo(9)); Assert.That(model.Result, Is.EqualTo(CrossStep.Running));
        }

        [Test]
        public void EighteenStepsEnterGoal_OnlyFifthStepHasRest()
        {
            // 18칸 중 중간 휴식은 출발점 기준 5번째 하나만 남깁니다.
            Assert.That(Enumerable.Range(1, CrossModel.RoadRows - 1).Where(CrossModel.IsSafeRow).ToArray(), Is.EqualTo(new[] { CrossModel.RoadRows - 5 }));
            var model = new CrossModel(0); ClearColumn(model);
            for (int i = 0; i < CrossModel.RoadRows - 1; i++) model.Move(0, -1);
            Assert.That(model.PlayerRow, Is.EqualTo(1)); Assert.That(model.CrossedLanes, Is.EqualTo(CrossModel.RoadRows - 1));
            Assert.That(model.Result, Is.EqualTo(CrossStep.Running));
            Assert.That(model.Move(0, -1), Is.EqualTo(CrossStep.Success));
            var positions = model.Cars.Select(c => c.X).ToArray();
            model.Step(10); model.Move(0, 1);
            Assert.That(model.PlayerRow, Is.Zero); Assert.That(model.CrossedLanes, Is.EqualTo(18));
            Assert.That(model.Cars.Select(c => c.X), Is.EqualTo(positions));
        }

        [Test]
        public void EnteringOccupiedCell_FailsImmediatelyAndFreezes()
        {
            var model = new CrossModel(1); ClearColumn(model);
            model.Cars.First(c => c.Row == CrossModel.RoadRows - 1).X = model.PlayerX;
            Assert.That(model.Move(0, -1), Is.EqualTo(CrossStep.Collision));
            float x = model.Cars[0].X;
            model.Step(1); model.Move(1, 0);
            Assert.That(model.PlayerColumn, Is.EqualTo(5)); Assert.That(model.Cars[0].X, Is.EqualTo(x));
        }

        [Test]
        public void SnailSilhouettes_MatchPngAlphaInBothDirections()
        {
            // 원본 PNG에서 독립적으로 알파를 읽어 모든 색상·이동 방향·접근 위치를 대조합니다.
            const string folder = "Assets/_Art/Sprites/05_crosstheroad/05_";
            var character = new Texture2D(2, 2);
            var snail = new Texture2D(2, 2);
            try
            {
                character.LoadImage(System.IO.File.ReadAllBytes(folder + "player.png"));
                for (int variant = 1; variant <= 5; variant++)
                {
                    snail.LoadImage(System.IO.File.ReadAllBytes(folder + "obstacle_" + variant + ".png"));
                    foreach (int direction in new[] { -1, 1 })
                    for (int offset = -snail.width; offset <= character.width; offset++)
                    {
                        bool overlap = false;
                        for (int y = 0; y < character.height; y++)
                        for (int x = 0; x < character.width; x++)
                        {
                            int local = x - offset;
                            if (local < 0 || local >= snail.width) continue;
                            int sx = direction < 0 ? local : snail.width - 1 - local;
                            overlap |= character.GetPixel(x, y).a > 0 && snail.GetPixel(sx, y).a > 0;
                        }
                        Assert.That(CrossModel.TouchesPixels(offset, direction), Is.EqualTo(overlap),
                            $"달팽이 {variant}, 방향 {direction}, 간격 {offset}");
                    }
                }
            }
            finally { Object.DestroyImmediate(snail); Object.DestroyImmediate(character); }
        }

        [Test]
        public void LongFrame_CannotSkipVehicleCollision()
        {
            var model = new CrossModel(0); ClearColumn(model); model.Move(0, -1);
            var car = model.Cars.First(c => c.Row == CrossModel.RoadRows - 1);
            car.X = car.Direction == 1 ? model.PlayerX - CrossModel.CarWidth - 1 : model.PlayerX + CrossModel.PlayerSize + 1;
            Assert.That(model.Step(1), Is.EqualTo(CrossStep.Collision));
        }

        [Test]
        public void Wrapping_DoesNotSweepAcrossWholeRoad()
        {
            var model = new CrossModel(0); ClearColumn(model); model.Move(0, -1);
            foreach (var car in model.Cars.Where(c => c.Row == CrossModel.RoadRows - 1))
                car.X = car.Direction == 1 ? CrossModel.Width - .01f : -CrossModel.CarWidth + .01f;
            Assert.That(model.Step(.01f), Is.EqualTo(CrossStep.Running));
            foreach (var car in model.Cars.Where(c => c.Row == CrossModel.RoadRows - 1))
                Assert.That(car.X, car.Direction == 1 ? Is.LessThan(0) : Is.GreaterThan(CrossModel.Width - 1));
        }

        [Test]
        public void VehicleSpeed_IsIndependentOfFrameRate()
        {
            var fast = new CrossModel(10); var slow = new CrossModel(10);
            // 래핑이 발생하지 않는 구간에서 같은 0.5초의 이동량을 비교합니다.
            foreach (var car in fast.Cars.Concat(slow.Cars)) car.X = CrossModel.Width / 2;
            for (int i = 0; i < 15; i++) slow.Step(1f / 30);
            for (int i = 0; i < 72; i++) fast.Step(1f / 144);
            for (int i = 0; i < fast.Cars.Count; i++) Assert.That(fast.Cars[i].X, Is.EqualTo(slow.Cars[i].X).Within(.01f));
        }

        [Test]
        public void CommonInput_HeldKeysAndPauseDoNotRepeatMovement()
        {
            var owner = new GameObject("Cross input test");
            try
            {
                var game = owner.AddComponent<CrossGame>(); game.KeyboardInputEnabled = false;
                game.StartGame(); ClearColumn(game.Model); game.ProcessFrame(0, GameButtons.None);
                game.ProcessFrame(0, GameButtons.Space | GameButtons.W);
                Assert.That(game.Model.PlayerRow, Is.EqualTo(CrossModel.RoadRows - 1));
                game.ProcessFrame(0, GameButtons.Space | GameButtons.W);
                Assert.That(game.Model.PlayerRow, Is.EqualTo(CrossModel.RoadRows - 1));
                game.PauseGame(); float x = game.Model.Cars[0].X;
                game.ProcessFrame(1, GameButtons.W);
                Assert.That(game.Model.Cars[0].X, Is.EqualTo(x));
                game.ResumeGame(); game.ProcessFrame(0, GameButtons.W); game.ProcessFrame(0, GameButtons.W);
                Assert.That(game.Model.PlayerRow, Is.EqualTo(CrossModel.RoadRows - 1));
                game.ProcessFrame(0, GameButtons.None); game.ProcessFrame(0, GameButtons.W);
                Assert.That(game.Model.PlayerRow, Is.EqualTo(CrossModel.RoadRows - 2));
                game.StopGame(); Assert.That(game.Model, Is.Null);
            }
            finally { Object.DestroyImmediate(owner); }
        }

        [Test]
        public void CommonResults_FailOnceThenRetryAndSucceedOnce()
        {
            var owner = new GameObject("Cross result test");
            try
            {
                var game = owner.AddComponent<CrossGame>(); game.KeyboardInputEnabled = false;
                int results = 0; MiniGameResult last = default;
                game.Completed += result => { results++; last = result; };
                game.StartGame(); game.ProcessFrame(0, GameButtons.None);
                game.Model.Cars.First(c => c.Row == CrossModel.RoadRows - 1).X = game.Model.PlayerX;
                game.ProcessFrame(0, GameButtons.W); game.ProcessFrame(1, GameButtons.W);
                Assert.That(results, Is.EqualTo(1)); Assert.That(last.Outcome, Is.EqualTo(MiniGameOutcome.Failure));
                game.StartGame(); ClearColumn(game.Model); game.ProcessFrame(0, GameButtons.None);
                Assert.That(game.Progress, Is.Zero); Assert.That(game.RunId, Is.EqualTo(2));
                for (int i = 0; i < CrossModel.RoadRows; i++)
                { game.ProcessFrame(0, GameButtons.W); game.ProcessFrame(0, GameButtons.None); }
                game.ProcessFrame(1, GameButtons.W);
                Assert.That(results, Is.EqualTo(2)); Assert.That(last.Outcome, Is.EqualTo(MiniGameOutcome.Success));
                Assert.That(last.GameId, Is.EqualTo("MiniGame05")); Assert.That(last.Progress, Is.EqualTo(18));
            }
            finally { Object.DestroyImmediate(owner); }
        }

        // 테스트만 차량을 왼쪽으로 옮겨 무시간 입력 경로의 충돌 여부를 결정적으로 제어합니다.
        private static void ClearColumn(CrossModel model) { foreach (var car in model.Cars) car.X = 0; }
    }
}
