using System.Reflection;
using GE.MiniGames.Fishing;
using GE.MiniGames.Rope;
using NUnit.Framework;

namespace GE.MiniGames.Tests
{
    // 이번 밸런스 변경의 초반 완화, 중력 관성, 경계 반응을 모델에서 재현합니다.
    public sealed class StartBalanceFishingTests
    {
        // 영역 안에서는 시간이 멈추고, 밖에서만 10초를 소모하는지 검사합니다.
        [Test]
        public void Fishing_OnlyOutsideTimeConsumesTenSeconds()
        {
            var model = new FishingModel(7);
            model.Step(1d / 120);
            Assert.That(model.Captured, Is.True);
            Assert.That(model.TimeLeft, Is.EqualTo(10));
            typeof(FishingModel).GetProperty("FishY").SetValue(model, 20d);
            typeof(FishingModel).GetProperty("CaptureY").SetValue(model, 265d);
            foreach(var entry in new[]{("moveTimer", 100d), ("target",20d), ("speed",0d)})
                typeof(FishingModel).GetField(entry.Item1, BindingFlags.Instance|BindingFlags.NonPublic).SetValue(model,entry.Item2);
            model.Step(9.99);
            Assert.That(model.Result, Is.EqualTo(FishingStep.Running));
            model.Step(.02);
            Assert.That(model.Result, Is.EqualTo(FishingStep.Timeout));
            Assert.That(model.TimeLeft, Is.Zero);
        }
        [Test]
        public void Rope_OpeningBallMovesLessThanAfterWarmup()
        {
            var opening = new RopeModel(23); var warmed = new RopeModel(23);
            typeof(RopeModel).GetField("ticks", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(warmed, 90);
            double origin = opening.BallPosition;
            opening.Step(.5, 0); warmed.Step(.5, 0);
            Assert.That(System.Math.Abs(opening.BallPosition - origin), Is.LessThan(System.Math.Abs(warmed.BallPosition - origin) * .8));
            Assert.That(opening.Angle, Is.EqualTo(warmed.Angle).Within(1e-8));
        }
        [Test]
        public void Fishing_GravityAcceleratesAndSpaceReversesAtBounds()
        {
            var model = new FishingModel(7);
            model.Step(.1); double first = model.CaptureY - 150;
            model.Step(.1); double second = model.CaptureY - 150 - first;
            Assert.That(first, Is.GreaterThan(0)); Assert.That(second, Is.GreaterThan(first));
            model.Step(2); Assert.That(model.CaptureY, Is.EqualTo(265));
            model.Push(); model.Step(1d / 120); Assert.That(model.CaptureY, Is.LessThan(265));
            // 상단 도달 순간을 검사합니다. 고정 240틱 뒤에는 이미 중력으로 다시 내려올 수 있습니다.
            for(int i=0;i<240 && model.CaptureY>35;i++) { if(i%12==0) model.Push(); model.Step(1d/120); }
            Assert.That(model.CaptureY, Is.EqualTo(35));
            model.Step(1d / 120); Assert.That(model.CaptureY, Is.GreaterThan(35));
        }
    }
}
