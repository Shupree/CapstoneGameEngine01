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
        // 8개 원본 PNG의 알파 열과 면적을 독립적으로 읽어 적재 판정·무게가 그림과 일치하는지 검사합니다.
        [Test]
        public void Rope_BlockShapesMatchSourceSprites()
        {
            var texture=new Texture2D(2,2);
            try
            {
                for(int i=0;i<8;i++)
                {
                    texture.LoadImage(System.IO.File.ReadAllBytes($"Assets/_Art/Sprites/10_balance/10_bar_box_{i+1}.png"));
                    var block=new RopeBlock(i); var shape=block.Shape; int area=0;
                    Assert.That(block.Width/RopeModel.UnitsPerPixel,Is.EqualTo(texture.width*.7).Within(.00001));
                    Assert.That(block.Height/RopeModel.UnitsPerPixel,Is.EqualTo(texture.height*.7).Within(.00001));
                    Assert.That(shape.Width,Is.EqualTo(texture.width)); Assert.That(shape.Height,Is.EqualTo(texture.height));
                    for(int x=0;x<texture.width;x++)
                    {
                        int bottom=texture.height,top=texture.height;
                        for(int y=0;y<texture.height;y++) if(texture.GetPixel(x,y).a>0)
                        { area++; bottom=System.Math.Min(bottom,y); top=System.Math.Min(top,texture.height-1-y); }
                        Assert.That(shape.Top[x],Is.EqualTo(top)); Assert.That(shape.Bottom[x],Is.EqualTo(bottom));
                    }
                    // 원본 면적으로 새 무게 범위와 기존 낙하 속도를 각각 검증합니다.
                    Assert.That(block.Weight, Is.EqualTo(1.32 + (area - 66) * 2.68 / 182).Within(.00001));
                    Assert.That(shape.BaseFallSpeed, Is.EqualTo(170 + (area - 66) * 40d / 182).Within(.00001));
                }
            }
            finally { Object.DestroyImmediate(texture); }
        }
        [Test]
        public void Rope_AirborneBlockCannotRotateBoardBeforeContact()
        {
            // 첫 상자가 판에 닿기 전에는 입력 없이 초기 각도가 유지되어야 합니다.
            var model = new RopeModel(12);
            double start = model.Angle;
            for (int i=0; i<180 && model.AttachedBlocks.Count==0; i++)
            {
                model.Step(1d/60,0);
                if(model.AttachedBlocks.Count==0) Assert.That(model.Angle,Is.EqualTo(start));
            }
            Assert.That(model.AttachedBlocks.Count,Is.EqualTo(1));
            Assert.That(model.Angle,Is.Not.EqualTo(start));
        }

        // 좌우 4도 미만에서는 가장자리 상자도 정지 마찰로 버팁니다.
        [TestCase(-2d)] [TestCase(2d)]
        [TestCase(-3.999d)] [TestCase(3.999d)]
        public void Rope_SmallBalancedTiltDoesNotCreepOrFail(double angle)
        {
            var model=new RopeModel(1);
            var type=typeof(RopeModel);
            type.GetField("spawnTimer",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(model,100d);
            var list=(System.Collections.Generic.List<RopeBlock>)type.GetField("attached",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(model);
            list.Add(new RopeBlock(0) {X=System.Math.Sign(angle)*124.99});
            for(int i=0;i<1080;i++)
            {
                Set(model,"Angle",angle);type.GetField("velocity",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(model,0d);
                model.Step(1d/60,0);
                Assert.That(list[0].X,Is.EqualTo(System.Math.Sign(angle)*124.99));
            }
            Assert.That(model.Result,Is.EqualTo(RopeStep.Running));
        }
        // 한 틱 동안의 이동량을 초당 속도로 환산해 경계 포함 여부와 방향을 확인합니다.
        [TestCase(-4d, -1.2d)]
        [TestCase(4d, 1.2d)]
        [TestCase(34d, 35.2d)]
        public void Rope_SlideBeginsAtFourDegrees(double angle, double speed)
        {
            var model = new RopeModel(1);
            Set(model, "Angle", angle);
            var block = new RopeBlock(0);
            var attached = (System.Collections.Generic.List<RopeBlock>)model.AttachedBlocks;
            attached.Add(block);
            model.Step(1d / 60, 0);
            Assert.That(block.X * 60, Is.EqualTo(speed).Within(1e-8));
        }

        // 수평인 판 중앙에 물건을 놓고 새 상자를 막아 외부 회전 충격이 없는지 검사합니다.
        [Test]
        public void Rope_CenteredLoadRemainsLevelWithoutInput()
        {
            var model = new RopeModel(1);
            Set(model, "Angle", 0d);
            typeof(RopeModel).GetField("spawnTimer", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(model, 100d);
            var attached = (System.Collections.Generic.List<RopeBlock>)model.AttachedBlocks;
            attached.Add(new RopeBlock(0));
            // 18초를 넘겨도 생성 목표가 남아 있으면 계속 플레이합니다.
            model.Step(20, 0);
            Assert.That(model.Angle, Is.Zero);
            Assert.That(model.Result, Is.EqualTo(RopeStep.Running));
        }

        // 첫 착지 틱의 각도에는 충격과 한 틱분의 적재 토크가 함께 반영됩니다.
        [TestCase(-62.5d)]
        [TestCase(62.5d)]
        public void Rope_LandingImpulseUsesWeightAndLeverArm(double x)
        {
            var model = new RopeModel(1);
            Set(model, "Angle", 0d);
            var block = new RopeBlock(0) { X = x, Y = RopeModel.PivotY };
            var falling = (System.Collections.Generic.List<RopeBlock>)model.FallingBlocks;
            falling.Add(block);
            model.Step(1d / 60, 0);
            double impulse = x / 125 * block.Weight * 32;
            double torque = x * block.Weight * .42;
            Assert.That(model.Angle, Is.EqualTo((impulse + torque / 60) * .935 / 60).Within(1e-8));
        }

        // 착지 전까지 생성만 앞당겨 각 8개 묶음과 마지막 두 상자의 중복 여부를 확인합니다.
        [Test]
        public void Rope_EachGroupDrawsEveryVariantOnce()
        {
            var spawnTimer = typeof(RopeModel).GetField("spawnTimer", BindingFlags.Instance | BindingFlags.NonPublic);
            for (int seed = 0; seed < 30; seed++)
            {
                var model = new RopeModel(seed);
                var seen = new System.Collections.Generic.HashSet<int>();
                for (int i = 0; i < RopeModel.TargetBoxes; i++)
                {
                    if (i % 8 == 0) seen.Clear();
                    spawnTimer.SetValue(model, 0d);
                    model.Step(1d / 60, 0);
                    int variant = model.FallingBlocks[i].Variant;
                    Assert.That(variant, Is.InRange(0, 7));
                    Assert.That(seen.Add(variant), Is.True, $"seed={seed}, spawn={i + 1}");
                }
            }
        }

        [Test]
        public void Rope_SlowerSingleDropsHaveLongerSpacing()
        {
            // 생성 간격·속도와 마지막 생성부터 성공까지의 정확한 틱 수를 함께 확인합니다.
            for(int seed=0;seed<30;seed++)
            {
                var model=new RopeModel(seed);int count=0,lastTick=-1000;
                int tick = 0;
                while (tick < 1860 && model.Result == RopeStep.Running)
                {
                    Set(model,"Angle",0d);typeof(RopeModel).GetField("velocity",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(model,0d);
                    model.Step(1d/60,0);
                    tick++;
                    int next=model.FallingBlocks.Count+model.AttachedBlocks.Count;
                    Assert.That(model.SpawnedCount, Is.EqualTo(next));
                    Assert.That(next, Is.LessThanOrEqualTo(18));
                    if(next>count)
                    {
                        // 0.85~1.2초의 1.2배를 60Hz 틱으로 올림합니다.
                        Assert.That(next-count,Is.EqualTo(1));
                        if(count>0) Assert.That(tick-lastTick,Is.InRange(62,87));
                        foreach(var block in model.FallingBlocks)Assert.That(block.Speed,Is.InRange(170,240));
                        lastTick=tick;count=next;
                    }
                }
                Assert.That(count, Is.EqualTo(18));
                Assert.That(tick - lastTick, Is.EqualTo(300));
                Assert.That(model.Result, Is.EqualTo(RopeStep.Success));
            }
        }
        // 상태를 강제로 고정하지 않고 판의 각도·관성을 보고 A/D를 바꿔 여러 적재 순서를 끝까지 버팁니다.
        [Test]
        public void Rope_CenteringInputCanSurviveAllBoxesAndFinalHold()
        {
            var velocity=typeof(RopeModel).GetField("velocity",BindingFlags.Instance|BindingFlags.NonPublic);
            for(int seed=0;seed<100;seed++)
            {
                var model=new RopeModel(seed);
                for(int tick=0;tick<1860 && model.Result==RopeStep.Running;tick++)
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
            Assert.That(a.SpawnedCount,Is.EqualTo(b.SpawnedCount));
            Assert.That(a.HoldTimeLeft,Is.EqualTo(b.HoldTimeLeft));
        }
        [Test]
        public void Rope_BothFailureReasonsFreezeSimulation()
        {
            var angle=new RopeModel(1);Set(angle,"Angle",47d);angle.Step(1d/60,0);
            Assert.That(angle.Result,Is.EqualTo(RopeStep.Tilted));
            var model=new RopeModel(1);
            var list=(System.Collections.Generic.List<RopeBlock>)typeof(RopeModel).GetField("attached",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(model);
            list.Add(new RopeBlock(0) {X=140});model.Step(1d/60,0);
            // 상자가 판을 벗어나도 실제 낙하가 끝나기 전에는 실패하지 않습니다.
            Assert.That(model.Result,Is.EqualTo(RopeStep.Running));
            Assert.That(model.FallingBlocks[0].Dropped,Is.True);
            model.Step(.6,0);
            Assert.That(model.Result,Is.EqualTo(RopeStep.BallDropped));
            double angleAtFailure = model.Angle;
            model.Step(1,1);
            Assert.That(model.Angle, Is.EqualTo(angleAtFailure));
        }
        [Test]
        public void Rope_SurvivingFinalTickSucceedsAndRetryResets()
        {
            // 18번째 상자가 공중에 나타난 틱에는 5초가 전부 남아 있어야 합니다.
            var model = new RopeModel(2);
            Set(model, "SpawnedCount", 17);
            Set(model, "Angle", 0d);
            model.Step(.6, 0);
            Assert.That(model.SpawnedCount, Is.EqualTo(18));
            Assert.That(model.FallingBlocks.Count, Is.EqualTo(1));
            Assert.That(model.HoldTimeLeft, Is.EqualTo(5));
            for (int i = 0; i < 299; i++)
            {
                Set(model, "Angle", 0d);
                model.Step(1d / 60, 0);
            }
            Assert.That(model.Result, Is.EqualTo(RopeStep.Running));
            Assert.That(model.SpawnedCount, Is.EqualTo(18));
            Assert.That(model.HoldTimeLeft, Is.EqualTo(1d / 60).Within(1e-9));
            model.Step(1d / 60, 0);
            Assert.That(model.Result, Is.EqualTo(RopeStep.Success));
            Assert.That(model.HoldTimeLeft, Is.Zero);
            var retry = new RopeModel(2);
            Assert.That(retry.SpawnedCount, Is.Zero);
            Assert.That(retry.HoldTimeLeft, Is.Zero);
        }
        // 같은 시간 동안 움직인 거리를 화면 픽셀로 환산해 대각선 가속 여부를 검사합니다.
        [TestCase(1, 0)]
        [TestCase(0, -1)]
        [TestCase(1, 1)]
        [TestCase(-1, 1)]
        public void Fly_SwatterMovesAtEightyPixelsPerSecond(int x, int y)
        {
            var model = new FlyModel(1);
            var start = model.Swatter;
            for (int i = 0; i < 15; ++i) model.Step(1f / 60, x, y);
            Vector2 travel = (model.Swatter - start) / FlyModel.UnitsPerPixel;
            Assert.That(travel.magnitude, Is.EqualTo(20f).Within(.001f));
            Assert.That(Vector2.Dot(travel.normalized, new Vector2(x, y).normalized), Is.EqualTo(1f).Within(.001f));
        }

        // 실제 PNG의 그물 외곽부터 내부의 빈 칸, 손잡이까지 원본 픽셀별로 대조합니다.
        [TestCase("17_player")]
        [TestCase("17_player_shadow")]
        public void Fly_StrikeFollowsFilledNetOutline(string sprite)
        {
            var texture = new Texture2D(2, 2);
            try
            {
                texture.LoadImage(System.IO.File.ReadAllBytes($"Assets/_Art/Sprites/17_fly/{sprite}.png"));
                for (int y = 0; y < texture.height; y++)
                {
                    int left = texture.width, right = -1;
                    for (int x = 0; x < texture.width; x++)
                    {
                        if (texture.GetPixel(x, texture.height - 1 - y).a == 0) continue;
                        left = Mathf.Min(left, x);
                        right = x;
                    }
                    for (int x = 0; x < texture.width; x++)
                    {
                        Vector2 offset = new Vector2(x + .5f - 11.5f, y + .5f - 12f) * (.7f * 4);
                        bool inside = y < 24 && x >= left && x <= right;
                        Assert.That(FlyModel.InsideNet(offset), Is.EqualTo(inside), $"원화 ({x}, {y})");
                    }
                }
            }
            finally { Object.DestroyImmediate(texture); }
        }

        // 경계 판정 테스트에서는 선딜 동안 다른 위치로 날아가지 않게 정지 상태로 둡니다.
        private static void SitAt(FlyInsect fly, Vector2 position)
        {
            fly.Position = position;
            fly.Sitting = true;
            fly.SitTimer = .8f;
            fly.ScareTimer = 0;
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Fly_ImpactUsesPositionAtThirtyMilliseconds(bool enters)
        {
            var model = new FlyModel(9);
            var fly = model.Flies[0];
            // 0.03초 동안 4.8픽셀(모델 좌표 19.2)만큼 움직여 그물 안팎을 교차합니다.
            fly.Position = model.StrikeCenter + Vector2.right * (enters ? 40 : 12);
            fly.Target = model.StrikeCenter + Vector2.right * (enters ? -80 : 80);
            Assert.That(model.Swing(), Is.True);
            model.Step(.029f, 1, 1);
            Assert.That(model.Impact, Is.EqualTo(FlyImpact.None));
            Assert.That(model.Hits, Is.Zero);
            Assert.That(model.IsWindingUp, Is.True);
            Assert.That(model.Swing(), Is.False);
            model.Step(.071f, 1, 1);
            Assert.That(model.Impact, Is.EqualTo(enters ? FlyImpact.Hit : FlyImpact.Miss));
            Assert.That(model.Hits, Is.EqualTo(enters ? 1 : 0));
            if (enters)
            {
                Assert.That(model.Catches[0].Time, Is.EqualTo(.03).Within(1e-6));
                Assert.That(model.Catches[0].Position.x, Is.EqualTo(model.StrikeCenter.x + 20.8).Within(.001));
            }
            model.Step(.01f, 0, 0);
            Assert.That(model.Impact, Is.EqualTo(FlyImpact.None));
        }

        [Test]
        public void Fly_SwingBoundaryAndFiveHitsFreezeUntilRetry()
        {
            // 원화 12행의 오른쪽 경계는 중심에서 모델 좌표 26.6만큼 떨어져 있습니다.
            var model = new FlyModel(4);
            SitAt(model.Flies[0], model.StrikeCenter + Vector2.right * 26.7f);
            Assert.That(model.Swing(), Is.True);
            model.Step(FlyModel.WindupSeconds, 0, 0);
            Assert.That(model.Impact, Is.EqualTo(FlyImpact.Miss));
            for (int i = 0; i < 5; i++)
            {
                model.Step(.5f, 0, 0);
                if (model.Flies.Count == 0) model.Step(3, 0, 0);
                SitAt(model.Flies[0], model.StrikeCenter + Vector2.right * 26.5f);
                Assert.That(model.Swing(), Is.True);
                model.Step(FlyModel.WindupSeconds, 0, 0);
                Assert.That(model.Impact, Is.EqualTo(FlyImpact.Hit));
            }
            Assert.That(model.Success, Is.True); Assert.That(model.Hits, Is.EqualTo(5));
            var old = model.Swatter; model.Step(1, 1, 1); Assert.That(model.Swatter, Is.EqualTo(old));
            Assert.That(model.Swing(), Is.False); Assert.That(new FlyModel(4).Hits, Is.Zero);
        }
        // 좌우 대칭인 두 지점 중 왼쪽 아래만 타격 범위에 들어오며 후딜레이는 동일합니다.
        [TestCase(false)]
        [TestCase(true)]
        public void Fly_ImpactLocksOnlyTheSwatterForHalfASecond(bool hit)
        {
            var model = new FlyModel(7);
            Vector2 raised = model.Swatter;
            Vector2 landing = model.StrikeCenter;
            // 한 마리를 잡아도 다른 개체는 파리채 복귀 중에 이동합니다.
            typeof(FlyModel).GetMethod("Spawn", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(model, null);
            var other = model.Flies[1];
            Set(other, "Position", new Vector2(40, 40));
            SitAt(model.Flies[0], raised + new Vector2(hit ? -24 : 24, 11.2f));
            Assert.That(model.Swing(), Is.True);
            Assert.That(model.HeadCenter, Is.EqualTo(raised));
            model.Step(FlyModel.WindupSeconds, 1, -1);
            Assert.That(model.Impact, Is.EqualTo(hit ? FlyImpact.Hit : FlyImpact.Miss));
            Assert.That(model.HeadCenter, Is.EqualTo(landing));
            Vector2 before = other.Position;
            model.Step(.125f, 1, -1);
            Assert.That(other.Position, Is.Not.EqualTo(before));
            Set(other, "Position", landing);
            Assert.That(model.Swing(), Is.False);
            model.Step(.365f, 1, -1);
            Assert.That(model.HeadCenter, Is.EqualTo(landing));
            Assert.That(model.Hits, Is.EqualTo(hit ? 1 : 0));

            // 0.49초에 시작한 0.03초 프레임에서는 마지막 0.02초만 이동합니다.
            model.Step(.03f, 1, 0);
            Assert.That(model.IsPressed, Is.False);
            Assert.That(model.HeadCenter.x, Is.EqualTo(raised.x + 6.4f).Within(.001));
            Assert.That(model.HeadCenter.y, Is.EqualTo(raised.y));
            Set(model.Flies[0], "Position", model.StrikeCenter);
            Assert.That(model.Swing(), Is.True);
        }

        // 선딜이 지난 뒤 50Hz에서 25틱이 지나면 다시 공격할 수 있어야 합니다.
        [Test]
        public void Fly_RecoveryEndsAtHalfSecondAt50Hz()
        {
            var model = new FlyModel(8);
            Set(model.Flies[0], "Position", new Vector2(40, 40));
            model.Swing();
            model.Step(FlyModel.WindupSeconds, 1, 0);
            for (int i = 0; i < 25; ++i) model.Step(.02f, 1, 0);
            Assert.That(model.IsPressed, Is.False);
            Assert.That(model.Swatter, Is.EqualTo(new Vector2(200, 150)));
            Set(model.Flies[0], "Position", model.StrikeCenter);
            Assert.That(model.Swing(), Is.True);
        }

        // 정기 등장 시각 직전에 잡아도 1초를 채우고 3초 이내에 반드시 한 마리만 돌아옵니다.
        [Test]
        public void Fly_EmptyFieldWaitsEvenAcrossSpawnTick()
        {
            for (int seed = 0; seed < 100; seed++)
            {
                var model = new FlyModel(seed);
                model.Step(4.75f - FlyModel.WindupSeconds, 0, 0);
                SitAt(model.Flies[0], model.StrikeCenter);
                Assert.That(model.Swing(), Is.True);
                model.Step(FlyModel.WindupSeconds, 0, 0);
                Assert.That(model.Flies, Is.Empty);
                model.Step(.99f, 0, 0);
                Assert.That(model.Flies, Is.Empty);
                model.Step(2.01f, 0, 0);
                Assert.That(model.Flies.Count, Is.EqualTo(1));
                Assert.That(model.Flies[0].SpawnedAt, Is.InRange(5.75, 7.75));
                Assert.That(model.Hits, Is.EqualTo(1));
            }
        }

        // 고정된 시드 집합으로 두 확률과 개체별 퇴장 시각을 확인합니다.
        [Test]
        public void Fly_IndependentArrivalAndDepartureClocks()
        {
            int arrivals = 0, departures = 0, secondDepartures = 0, retries = 0;
            for (int seed = 0; seed < 1000; seed++)
            {
                var model = new FlyModel(seed);
                var first = model.Flies[0];
                model.Step(4.99f,0,0);
                Assert.That(model.Flies.Count, Is.EqualTo(1));
                model.Step(.01f,0,0);
                var second = model.Flies.Count == 2 ? model.Flies[1] : null;
                if (second != null) arrivals++;
                model.Step(2.99f,0,0);
                Assert.That(first.Leaving, Is.False);
                model.Step(.01f,0,0);
                if (first.Leaving)
                {
                    departures++;
                    model.Step(.25f,0,0);
                    Assert.That(model.Flies, Has.No.Member(first));
                    if (second == null)
                    {
                        Assert.That(model.Flies, Is.Empty);
                        model.Step(3,0,0);
                        Assert.That(model.Flies, Is.Not.Empty);
                    }
                    Assert.That(model.Hits, Is.Zero);
                }
                else
                {
                    model.Step(7.99f,0,0);
                    Assert.That(first.Leaving, Is.False);
                    model.Step(.01f,0,0);
                    if (first.Leaving) retries++;
                    continue;
                }
                if (second == null) continue;
                model.Step(4.74f,0,0);
                Assert.That(model.Flies, Has.Member(second));
                Assert.That(second.Leaving, Is.False);
                model.Step(.01f,0,0);
                if (second.Leaving) secondDepartures++;
            }
            Assert.That(arrivals, Is.InRange(240, 360));
            Assert.That(departures, Is.InRange(640, 760));
            Assert.That(secondDepartures, Is.GreaterThan(0));
            Assert.That(retries, Is.GreaterThan(0));
        }

        // 겹쳐 있는 파리 중 가장 가까운 한 마리만 잡으며 다른 개체의 퇴장 시계는 유지합니다.
        [Test]
        public void Fly_OverlappingTargetsGiveOneCatch()
        {
            var model = new FlyModel(3);
            typeof(FlyModel).GetMethod("Spawn", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(model, null);
            var survivor = model.Flies[0];
            SitAt(survivor, model.StrikeCenter + Vector2.right * 2);
            SitAt(model.Flies[1], model.StrikeCenter);
            Assert.That(model.Swing(), Is.True);
            model.Step(FlyModel.WindupSeconds, 0, 0);
            Assert.That(model.Hits, Is.EqualTo(1));
            Assert.That(model.Flies.Count, Is.EqualTo(1));
            Assert.That(model.Flies[0], Is.SameAs(survivor));
            Assert.That(model.Catches[0].Position, Is.EqualTo(model.StrikeCenter));
        }

        [Test]
        public void Fly_MovementClampsAndTargetsRemainInsideField()
        {
            var model = new FlyModel(5);
            for (int i = 0; i < 1000; i++)
            {
                model.Step(.1f, 1, -1);
                // 입장과 퇴장 경로만 가장자리를 통과할 수 있습니다.
                foreach (var insect in model.Flies)
                {
                    if (insect.Leaving) continue;
                    Assert.That(insect.Position.x, Is.InRange(0, 400));
                    Assert.That(insect.Position.y, Is.InRange(0, 300));
                }
            }
            Assert.That(model.Swatter, Is.EqualTo(new Vector2(380, 20))); Assert.That(model.Success, Is.False);
        }
        [Test]
        public void Fly_NearbySwatterScaresAfterPointTwoSeconds()
        {
            var model = new FlyModel(1);
            var fly = model.Flies[0];
            SitAt(fly, model.Swatter);
            model.Step(.19f, 0, 0); Assert.That(fly.Sitting, Is.True);
            model.Step(.01f, 0, 0); Assert.That(fly.Sitting, Is.False);
        }

        // 반복 착지할 때마다 설정한 정지 시간 범위를 지키고, 양쪽 구간이 모두 나오는지 확인합니다.
        [Test]
        public void Fly_LandingSamplesPointThreeToPointEightSeconds()
        {
            float shortest = 1, longest = 0;
            for (int seed = 0; seed < 50; seed++)
            {
                var model = new FlyModel(seed);
                var fly = model.Flies[0];
                for (int i = 0; i < 140; i++)
                {
                    bool wasSitting = fly.Sitting;
                    model.Step(.033f, 0, 0);
                    if (wasSitting || !fly.Sitting) continue;
                    Assert.That(fly.SitTimer, Is.InRange(.3f, .8f));
                    shortest = Mathf.Min(shortest, fly.SitTimer);
                    longest = Mathf.Max(longest, fly.SitTimer);
                }
            }
            Assert.That(shortest, Is.LessThan(.4f));
            Assert.That(longest, Is.GreaterThan(.7f));
        }
    }
}
