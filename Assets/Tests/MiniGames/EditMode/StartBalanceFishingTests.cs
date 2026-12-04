using System.Reflection;
using GE.MiniGames.Fishing;
using GE.MiniGames.Rope;
using NUnit.Framework;

namespace GE.MiniGames.Tests
{
    // 이번 밸런스 변경의 초반 완화, 중력 관성, 경계 반응을 모델에서 재현합니다.
    public sealed class StartBalanceFishingTests
    {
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
            for(int i=0;i<240;i++) { if(i%12==0) model.Push(); model.Step(1d/120); } Assert.That(model.CaptureY, Is.EqualTo(35));
            model.Step(1d / 120); Assert.That(model.CaptureY, Is.GreaterThan(35));
        }
    }
}
