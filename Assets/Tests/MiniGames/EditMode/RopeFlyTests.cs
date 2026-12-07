using System.Reflection;
using GE.MiniGames.Rope;
using GE.MiniGames.Fly;
using NUnit.Framework;
using UnityEngine;

namespace GE.MiniGames.Tests
{
    // 경계 배치만 테스트에서 주입해 성공·실패와 HTML 수치의 시간/판정 계약을 검사합니다.
    [Category("HtmlMiniGames")]
    public sealed class RopeFlyTests
    {
        private static void Set(object model, string property, object value)
        { model.GetType().GetProperty(property).SetValue(model, value); }
        // 이전에는 2도만 유지해도 가장자리 상자가 매 틱 밀려 실패했습니다. 흔들림 보정 구간에서는 고정해야 합니다.
        [TestCase(-2d)] [TestCase(2d)]
        public void Rope_SmallBalancedTiltDoesNotCreepOrFail(double angle)
        {
            var model=new RopeModel(1);
            var type=typeof(RopeModel);
            type.GetField("spawnTimer",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(model,100d);
            type.GetField("gustTimer",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(model,100d);
            var list=(System.Collections.Generic.List<RopeBlock>)type.GetField("attached",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(model);
            list.Add(new RopeBlock {X=System.Math.Sign(angle)*124.99,Size=20,Weight=1.8});
            for(int i=0;i<1080;i++)
            {
                Set(model,"Angle",angle);type.GetField("velocity",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(model,0d);
                model.Step(1d/60,0);
                Assert.That(list[0].X,Is.EqualTo(System.Math.Sign(angle)*124.99));
            }
            Assert.That(model.Result,Is.EqualTo(RopeStep.Success));
        }
        [Test]
        public void Rope_SlowerSingleDropsHaveLongerSpacing()
        {
            // 균형을 잡은 상태로 난수를 진행하여 생성 간격·속도·18초 전체 상자 수를 함께 확인합니다.
            for(int seed=0;seed<30;seed++)
            {
                var model=new RopeModel(seed);int count=0,lastTick=-1000;
                for(int tick=0;tick<1080;tick++)
                {
                    Set(model,"Angle",0d);typeof(RopeModel).GetField("velocity",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(model,0d);
                    model.Step(1d/60,0);
                    int next=model.FallingBlocks.Count+model.AttachedBlocks.Count;
                    if(next>count)
                    {
                        Assert.That(next-count,Is.EqualTo(1));Assert.That(tick-lastTick,Is.GreaterThanOrEqualTo(51));
                        foreach(var block in model.FallingBlocks)Assert.That(block.Speed,Is.InRange(170,240));
                        lastTick=tick;count=next;
                    }
                }
                Assert.That(count,Is.InRange(15,21));Assert.That(model.Result,Is.EqualTo(RopeStep.Success));
            }
        }
        // 상태를 강제로 고정하지 않고 판의 각도·관성을 보고 A/D를 바꿔 여러 적재 순서를 끝까지 버팁니다.
        [Test]
        public void Rope_CenteringInputCanSurviveEighteenSeconds()
        {
            var velocity=typeof(RopeModel).GetField("velocity",BindingFlags.Instance|BindingFlags.NonPublic);
            for(int seed=0;seed<100;seed++)
            {
                var model=new RopeModel(seed);
                for(int tick=0;tick<1080 && model.Result==RopeStep.Running;tick++)
                    model.Step(1d/60,-System.Math.Sign(model.Angle*6+(double)velocity.GetValue(model)));
                Assert.That(model.Result,Is.EqualTo(RopeStep.Success),"seed="+seed+" angle="+model.Angle);
            }
        }
        // 새 중심잡기의 고정 물리·적재·시간 경계를 확인합니다.
        [Test]
        public void Rope_FixedStepMatchesAcrossFrameRates()
        {
            var a=new RopeModel(23);var b=new RopeModel(23);
            Assert.That(System.Math.Abs(a.Angle),Is.EqualTo(9));
            for(int i=0;i<60;i++)a.Step(1d/60,-1);
            for(int i=0;i<120;i++)b.Step(1d/120,-1);
            Assert.That(a.Angle,Is.EqualTo(b.Angle).Within(1e-8));
            Assert.That(a.AttachedBlocks.Count,Is.EqualTo(b.AttachedBlocks.Count));
            Assert.That(a.TimeLeft,Is.EqualTo(b.TimeLeft));
        }
        [Test]
        public void Rope_BothFailureReasonsFreezeSimulation()
        {
            var angle=new RopeModel(1);Set(angle,"Angle",47d);angle.Step(1d/60,0);
            Assert.That(angle.Result,Is.EqualTo(RopeStep.Tilted));
            var model=new RopeModel(1);
            var list=(System.Collections.Generic.List<RopeBlock>)typeof(RopeModel).GetField("attached",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(model);
            list.Add(new RopeBlock {X=140,Size=20,Weight=1.8});model.Step(1d/60,0);
            // 상자가 판을 벗어나도 실제 낙하가 끝나기 전에는 실패하지 않습니다.
            Assert.That(model.Result,Is.EqualTo(RopeStep.Running));
            Assert.That(model.FallingBlocks[0].Dropped,Is.True);
            model.Step(.6,0);
            Assert.That(model.Result,Is.EqualTo(RopeStep.BallDropped));
            double left=model.TimeLeft;model.Step(1,1);Assert.That(model.TimeLeft,Is.EqualTo(left));
        }
        [Test]
        public void Rope_SurvivingFinalTickSucceedsAndRetryResets()
        {
            var model=new RopeModel(2);
            typeof(RopeModel).GetField("ticks",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(model,1079);
            model.Step(1d/60,0);Assert.That(model.Result,Is.EqualTo(RopeStep.Success));
            Assert.That(new RopeModel(2).TimeLeft,Is.EqualTo(18));
        }
        [Test]
        public void Fly_SwingBoundaryAndFiveHitsFreezeUntilRetry()
        {
            var model = new FlyModel(4); Set(model, "Position", model.Swatter + Vector2.right * 25);
            Assert.That(model.Swing(), Is.False);
            for (int i = 0; i < 5; i++) { Set(model, "Position", model.Swatter + Vector2.right * 24.9f); Assert.That(model.Swing(), Is.True); }
            Assert.That(model.Success, Is.True); Assert.That(model.Hits, Is.EqualTo(5));
            var old = model.Swatter; model.Step(1, 1, 1); Assert.That(model.Swatter, Is.EqualTo(old));
            Assert.That(model.Swing(), Is.False); Assert.That(new FlyModel(4).Hits, Is.Zero);
        }
        [Test]
        public void Fly_MovementClampsAndTargetsRemainInsideField()
        {
            var model = new FlyModel(5);
            for (int i = 0; i < 1000; i++)
            {
                model.Step(.1f, 1, -1);
                Assert.That(model.Position.x, Is.InRange(20, 380)); Assert.That(model.Position.y, Is.InRange(20, 280));
            }
            Assert.That(model.Swatter, Is.EqualTo(new Vector2(380, 20))); Assert.That(model.Success, Is.False);
        }
        [Test]
        public void Fly_NearbySwatterScaresAfterPointThreeSeconds()
        {
            var model = new FlyModel(1); Set(model, "Position", model.Swatter); Set(model, "Sitting", true);
            typeof(FlyModel).GetField("sitTimer", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(model, .8f);
            model.Step(.2f, 0, 0); Assert.That(model.Sitting, Is.True);
            model.Step(.1f, 0, 0); Assert.That(model.Sitting, Is.False);
        }
    }
}
