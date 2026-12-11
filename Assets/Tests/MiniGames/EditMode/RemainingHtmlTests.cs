using System;
using System.Collections.Generic;
using System.Reflection;
using GE.MiniGames.Baseball;
using GE.MiniGames.Fishing;
using GE.MiniGames.Gust;
using GE.MiniGames.Tomato;
using GE.MiniGames.DeadPixel;
using NUnit.Framework;
using UnityEngine;

namespace GE.MiniGames.Tests
{
    // 난수 대신 경계 배치를 주입해 HTML의 타격·시간·획득·색상 규칙을 검증합니다. 런타임에는 테스트용 API를 추가하지 않습니다.
    [Category("RemainingHtml")]
    public sealed class RemainingHtmlTests
    {
        private static void Set(object model, string name, object value) => model.GetType().GetProperty(name).SetValue(model, value);
        private static void Field(object model, string name, object value) => model.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(model,value);
        private static T Get<T>(object model,string name) => (T)model.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(model);
        [TestCase(BaseballModel.StrikeCenterX - BaseballModel.StrikeHalfWidth, true)]
        [TestCase(BaseballModel.StrikeCenterX + BaseballModel.StrikeHalfWidth, true)]
        [TestCase(BaseballModel.StrikeCenterX - BaseballModel.StrikeHalfWidth - .01d, false)]
        [TestCase(BaseballModel.StrikeCenterX + BaseballModel.StrikeHalfWidth + .01d, false)]
        public void Baseball_HitZoneMatchesSpriteEdges(double x, bool hit)
        {
            var model = new BaseballModel(1); Set(model,"Active",true); Set(model,"BallX",x); model.Swing();
            Assert.That(model.Hits, Is.EqualTo(hit ? 1 : 0));
            Assert.That(model.Result, Is.EqualTo(hit ? BaseballStep.Running : BaseballStep.Mistimed));
        }
        [Test]
        public void Baseball_EarlyAndMissedFail_SevenHitsWinAndFreeze()
        {
            var early = new BaseballModel(2); early.Swing(); Assert.That(early.Result, Is.EqualTo(BaseballStep.Early));
            var missed = new BaseballModel(2); missed.Step(4); Assert.That(missed.Result, Is.EqualTo(BaseballStep.Missed));
            var model = new BaseballModel(2);
            for(int i=0;i<7;i++) { Set(model,"Active",true); Set(model,"BallX",BaseballModel.StrikeCenterX); model.Swing(); }
            Assert.That(model.Result, Is.EqualTo(BaseballStep.Success)); model.Step(10); model.Swing(); Assert.That(model.Hits, Is.EqualTo(7));
            Assert.That(new BaseballModel(2).Hits, Is.Zero);
        }
        [Test]
        public void Fishing_CaptureGainDecayAndBoundary()
        {
            var model = new FishingModel(1); Field(model,"moveTimer",100d); Set(model,"CaptureY",265d); Set(model,"FishY",230d); Field(model,"target",230d);
            model.Step(1); Assert.That(model.Progress, Is.EqualTo(25).Within(1e-6));
            Set(model,"FishY",229.99d); Field(model,"target",229.99d); model.Step(1); Assert.That(model.Progress, Is.EqualTo(15).Within(1e-6));
            model.Step(2); Assert.That(model.Progress, Is.Zero);
        }
        [Test]
        // 포획 중에는 마지막 1틱이 차감되지 않고 영역을 벗어나면 그 1틱으로 종료합니다.
        public void Fishing_CompleteCaptureBeatsDeadline_RetryResetsTimers()
        {
            var model = new FishingModel(2); Field(model,"moveTimer",100d); Field(model,"outsideTicks",1199); Set(model,"Progress",99.8d);
            model.Step(1d/120); Assert.That(model.Result, Is.EqualTo(FishingStep.Success)); Assert.That(model.Progress, Is.EqualTo(100));
            var timed = new FishingModel(2); Field(timed,"outsideTicks",1199); Set(timed,"FishY",20d); timed.Step(1d/120); Assert.That(timed.Result, Is.EqualTo(FishingStep.Timeout));
            var retry = new FishingModel(2); Assert.That(retry.TimeLeft, Is.EqualTo(10)); Assert.That(Get<double>(retry,"moveTimer"), Is.Zero);
        }
        [Test]
        public void Fishing_MovementClampsAndFrameRatesAgree()
        {
            var a=new FishingModel(6); var b=new FishingModel(6);
            // 같은 시각에만 충격을 주어 렌더링 프레임률과 연타 횟수를 분리합니다.
            for(int i=0;i<120;i++) { if(i%15==0) a.Push(); a.Step(1d/60); }
            for(int i=0;i<240;i++) { if(i%30==0) b.Push(); b.Step(1d/120); }
            Assert.That(a.CaptureY, Is.InRange(35,265)); Assert.That(a.CaptureY, Is.EqualTo(b.CaptureY).Within(1e-8)); Assert.That(a.FishY,Is.EqualTo(b.FishY).Within(1e-8));
            Assert.That(a.Progress,Is.EqualTo(b.Progress).Within(1e-8));
        }
        [Test]
        public void Gust_BothWallsFailImmediately_AndNoInputLoses()
        {
            var right = new GustModel(1); right.Step(3,1); Assert.That(right.Result,Is.EqualTo(GustStep.WallHit));
            var left = new GustModel(1); left.Step(3); Assert.That(left.Result,Is.EqualTo(GustStep.WallHit));
            double x=left.PlayerX; left.Step(1,1); Assert.That(left.PlayerX,Is.EqualTo(x));
        }
        [TestCase(70d, true)]
        [TestCase(70.01d, false)]
        [TestCase(330d, true)]
        [TestCase(329.99d, false)]
        public void Gust_WallContactMatchesBackgroundAndPlaneWidth(double x, bool hit)
        {
            var model=new GustModel(1);
            // 다음 틱이 끝날 때 기체 끝이 원본 벽 안쪽 경계에 있는 위치를 설정합니다.
            model.Step(1d/120);
            var nextTick = new GustModel(1);
            Set(nextTick,"PlayerX",x-model.WindForce/120);
            nextTick.Step(1d/120);
            Assert.That(nextTick.Result,Is.EqualTo(hit ? GustStep.WallHit : GustStep.Running));
        }

        [Test]
        public void Gust_ControlledMovementSurvivesEighteenSeconds()
        {
            var model=new GustModel(8);
            // 실제 바람 방향을 보고 A/D를 바꾸는 조작으로 전체 18초를 생존합니다.
            for(int i=0;i<2160;i++) model.Step(1d/120, model.PlayerX<200?1:-1);
            Assert.That(model.Result,Is.EqualTo(GustStep.Success)); Assert.That(model.TimeLeft,Is.Zero);
            Assert.That(new GustModel(8).PlayerX,Is.EqualTo(200));
        }
        // STOP 진입마다 약 33%는 반전하지 않아야 하며, 고정 시드는 같은 선택을 재현해야 합니다.
        [Test]
        public void Gust_StopCanKeepWind_WithOneThirdProbability()
        {
            int unchanged=0;
            for(int seed=0;seed<1200;seed++)
            {
                var a=new GustModel(seed);var b=new GustModel(seed);
                Field(a,"phaseTimer",1d/120);Field(b,"phaseTimer",1d/120);
                Set(a,"Warning",true);Set(b,"Warning",true);
                a.Step(1d/120);b.Step(1d/120);
                Assert.That(a.StopActive,Is.True);Assert.That(a.Warning,Is.False);
                Assert.That(a.WindDirection,Is.EqualTo(b.WindDirection));
                if(a.WindDirection<0)unchanged++;
                double x=a.PlayerX;a.Step(.1,1);Assert.That(a.PlayerX,Is.GreaterThan(x));
            }
            Assert.That(unchanged/1200d,Is.InRange(.30,.36));
        }
        // 실제 18초 계산 구간을 훑어 최솟값 유지와 최고 강도 증가를 확인합니다.
        [Test]
        public void Gust_NormalWindKeepsMinimumAndIncreasesPeak()
        {
            var model = new GustModel(0);
            Assert.That(model.WindForce, Is.EqualTo(-145.2).Within(1e-8));
            Field(model, "phaseTimer", 19d);
            double minimum = double.MaxValue, maximum = 0;
            for (int i = 0; i < GustModel.Duration * 120; i++)
            {
                Set(model, "PlayerX", 200d);
                model.Step(1d/120);
                minimum = Math.Min(minimum, -model.WindForce);
                maximum = Math.Max(maximum, -model.WindForce);
            }
            Assert.That(minimum, Is.EqualTo(132.136).Within(.001));
            Assert.That(maximum / 249.496, Is.EqualTo(1.3).Within(.002));
        }

        [Test]
        public void Gust_WindStartsWithThreeSecondsThenResumesForRandomDuration()
        {
            var model = new GustModel(0);
            // 위치를 중앙으로 되돌려 벽 충돌 없이 첫 예고와 다음 일반 바람을 관찰합니다.
            int ticks = 0;
            while (!model.Warning && ticks < 360)
            {
                Set(model, "PlayerX", 200d);
                model.Step(1d/120);
                ticks++;
            }
            Assert.That(ticks, Is.EqualTo(360));
            Assert.That(model.Warning, Is.True);
            Assert.That(model.WindForce, Is.EqualTo(-48.4).Within(1e-8));
            model.Step(.45);
            Assert.That(model.StopActive, Is.True);
            model.Step(1.5);
            Assert.That(model.StopActive, Is.False);
            int normalTicks = 0;
            while (!model.Warning && normalTicks <= 480)
            {
                Set(model, "PlayerX", 200d);
                model.Step(1d/120);
                normalTicks++;
            }
            Assert.That(normalTicks, Is.InRange(180, 480));
            Assert.That(model.Warning, Is.True);
        }

        // 두 방향 모두 무입력 때 정지하며, A/D 이동은 STOP 중에도 적용됩니다.
        [TestCase(0, 1, 180, 180)]
        [TestCase(1, -1, 180, 360)]
        public void Gust_StopDurationDependsOnDirectionAndWindDoesNotMovePlayer(
            int seed, int direction, int minimumTicks, int maximumTicks)
        {
            var model = new GustModel(seed);
            Set(model, "Warning", true);
            Field(model, "phaseTimer", 0d);
            model.Step(1d/120);
            Assert.That(model.StopActive, Is.True);
            Assert.That(model.WindDirection, Is.EqualTo(direction));
            Assert.That(model.WindForce, Is.Zero);
            Assert.That(model.PlayerX, Is.EqualTo(200));
            model.Step(1d/120, 1);
            double position = model.PlayerX;
            Assert.That(position, Is.EqualTo(200 + GustModel.MoveSpeed / 120).Within(1e-8));

            int ticks = 1;
            while (model.StopActive && ticks <= maximumTicks)
            {
                model.Step(1d/120);
                ticks++;
                if (model.StopActive) Assert.That(model.PlayerX, Is.EqualTo(position));
            }
            Assert.That(ticks, Is.InRange(minimumTicks, maximumTicks));
            Assert.That(model.StopActive, Is.False);
            Assert.That(model.WindForce, Is.LessThan(0));
        }
        private static List<FallingItem> Items(TomatoModel model) => Get<List<FallingItem>>(model,"items");
        // 생성 순서에서 토마토 최대 3연속·돌 최대 4연속 제한과 강제 전환을 검사합니다.
        [TestCase(0d, 0d, true)]
        [TestCase(24d, 0d, true)]
        [TestCase(-.01d, 0d, false)]
        [TestCase(24.01d, 0d, false)]
        [TestCase(12d, -.01d, false)]
        [TestCase(12d, 9.99d, true)]
        [TestCase(12d, 10d, false)]
        public void Tomato_CatchMatchesSpriteRim(double column, double heightAfterEntry, bool caught)
        {
            // 바구니 너비와 아이템 높이를 원본 픽셀 기준으로 대조합니다.
            var model=new TomatoModel(1);
            Items(model).Add(new FallingItem { X=model.BasketX+column*4, Y=(56-3.5+heightAfterEntry)*4 });
            model.Step(1d/120,0);
            Assert.That(model.Catches,Is.EqualTo(caught ? 1 : 0));
        }

        [Test]
        public void Tomato_LimitsBothTomatoAndRockStreaks()
        {
            var spawn=typeof(TomatoModel).GetMethod("Spawn",BindingFlags.Instance|BindingFlags.NonPublic);
            for(int seed=0;seed<100;seed++)
            {
                var model=new TomatoModel(seed); int streak=0, rocks=0;
                for(int i=0;i<200;i++)
                {
                    spawn.Invoke(model,null);
                    streak=Items(model)[0].Rock?0:streak+1;
                    rocks=Items(model)[0].Rock?rocks+1:0;
                    Assert.That(streak,Is.LessThanOrEqualTo(3)); Assert.That(rocks,Is.LessThanOrEqualTo(4)); Items(model).Clear();
                }
                Field(model,"tomatoStreak",3); Field(model,"rockStreak",0); spawn.Invoke(model,null);
                Assert.That(Items(model)[0].Rock,Is.True);
                Items(model).Clear(); Field(model,"rockStreak",4); spawn.Invoke(model,null);
                Assert.That(Items(model)[0].Rock,Is.False);
                Assert.That(Get<int>(new TomatoModel(seed),"tomatoStreak"),Is.Zero);
            }
        }
        [Test]
        public void Tomato_EighteenCatchesWinAndOnlyCountEachItemOnce()
        {
            var model=new TomatoModel(1); Field(model,"spawnTimer",100d);
            for(int i=0;i<18;i++) { Items(model).Add(new FallingItem { X=200,Y=TomatoModel.BasketTop-TomatoModel.ItemHalfSize,Speed=400 }); model.Step(.1,0); Assert.That(model.Catches,Is.EqualTo(i+1)); }
            Assert.That(model.Result,Is.EqualTo(TomatoStep.Success)); model.Step(10,1); Assert.That(model.Catches,Is.EqualTo(18));
            Assert.That(new TomatoModel(1).Items.Count,Is.Zero);
        }
        [Test]
        public void Tomato_CatchingRockFails()
        {
            var rock=new TomatoModel(1); Items(rock).Add(new FallingItem {X=200,Y=TomatoModel.BasketTop-TomatoModel.ItemHalfSize,Speed=400,Rock=true}); rock.Step(.1,0);
            Assert.That(rock.Result,Is.EqualTo(TomatoStep.RockCaught));
        }

        // 바구니에 들어간 돌과 토마토를 놓친 경우의 소리는 바닥 착지음과 구분합니다.
        [TestCase(true, false, RetroSound.RopeLand)]
        [TestCase(true, true, RetroSound.TomatoRock)]
        [TestCase(false, false, RetroSound.TomatoSplat)]
        public void Tomato_ContactSoundMatchesItemAndSurface(bool rock, bool basket, RetroSound expected)
        {
            var owner = new GameObject("Tomato contact test");
            try
            {
                var game = owner.AddComponent<TomatoGame>();
                game.ResetGame();
                game.StartGame();
                game.ProcessFrame(0f, GameButtons.None);
                double surface = basket ? TomatoModel.BasketTop : TomatoModel.GroundY;
                Items(game.Model).Add(new FallingItem
                {
                    X = basket ? 200 : 20, Y = surface - TomatoModel.ItemHalfSize - 2, Speed = 120, Rock = rock
                });
                game.ProcessFrame(.01f, GameButtons.None);
                Assert.That(game.LastSfx, Is.Null);
                game.ProcessFrame(.05f, GameButtons.None);
                Assert.That(game.LastSfx, Is.EqualTo(expected));
                Assert.That(game.Model.RockLanded, Is.EqualTo(rock && !basket));
                if (rock && !basket)
                {
                    Assert.That(game.State, Is.EqualTo(MiniGameState.Playing));
                    game.ProcessFrame(.01f, GameButtons.None);
                    Assert.That(game.Model.RockLanded, Is.False);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(owner); }
        }

        [TestCase(false, TomatoStep.Missed)]
        [TestCase(true, TomatoStep.Running)]
        public void Tomato_GroundContactRemovesItemOnItsFirstTouch(bool rock, TomatoStep result)
        {
            var model = new TomatoModel(1);
            // 바구니 그림자 밑면에 닿기 직전에는 돌과 토마토 모두 공중에 있습니다.
            const double ground = 72 * 4;
            Items(model).Add(new FallingItem { X=20, Y=ground-TomatoModel.ItemHalfSize-2, Speed=120, Rock=rock });
            model.Step(1d/120,0);
            Assert.That(model.Items.Count,Is.EqualTo(1));
            Assert.That(model.Result,Is.EqualTo(TomatoStep.Running));
            model.Step(1d/120,0);
            Assert.That(model.Items,Is.Empty);
            Assert.That(model.Result,Is.EqualTo(result));
            Assert.That(model.Catches,Is.Zero);
        }
        [Test]
        public void Tomato_GracePeriodSpeedAndArrivalSpacingMatchHtml()
        {
            var model=new TomatoModel(4); model.Step(.99,0); Assert.That(model.Items.Count,Is.Zero);
            model.Step(.01,0); Assert.That(model.Items.Count,Is.EqualTo(1));
            double speed=model.Items[0].Speed; Assert.That(speed,Is.InRange(180,400));
            double nextDelay=Get<double>(model,"spawnTimer");
            Assert.That(nextDelay + 230d/400 - 230/speed,Is.EqualTo(1.1).Within(1e-8));
            var boundary=new TomatoModel(3); Field(boundary,"spawnTimer",100d); boundary.Step(1,-1); Assert.That(boundary.BasketX,Is.Zero);
            boundary.Step(1,1); Assert.That(boundary.BasketX,Is.EqualTo(TomatoModel.FieldWidth-TomatoModel.BasketWidth));
        }
        [Test]
        public void DeadPixel_ClampsCursorAndPreservesLightnessDifference()
        {
            var model=new DeadPixelModel(3); for(int i=0;i<5;i++) model.Move(-1,-1);
            Assert.That(model.CursorX,Is.Zero); Assert.That(model.CursorY,Is.Zero);
            var b=model.BaseColor; var t=model.TargetColor;
            // 서로 다른 원화 색을 골라도 정답과 일반 칸의 명도 차이는 일정합니다.
            float Lightness(Color color) => (color.maxColorComponent+Mathf.Min(color.r,color.g,color.b))/2;
            Assert.That(Lightness(t)-Lightness(b),Is.EqualTo(.12).Within(1e-6));
        }
        [Test]
        public void DeadPixel_FirstQuestionStartsCenteredButAnswerNeverDoes()
        {
            // 재시도는 새 모델을 사용하므로 첫 문제 규칙이 매번 다시 적용됩니다.
            var targets=new System.Collections.Generic.HashSet<int>();
            for(int seed=0;seed<1000;seed++)
            {
                var model=new DeadPixelModel(seed);
                Assert.That(model.CursorX,Is.EqualTo(1)); Assert.That(model.CursorY,Is.EqualTo(1));
                Assert.That(model.TargetIndex,Is.Not.EqualTo(4)); targets.Add(model.TargetIndex);
            }
            Assert.That(targets.Count,Is.EqualTo(8));
        }
        [Test]
        public void DeadPixel_EighteenCorrectSelectionsWinWithoutResettingTime()
        {
            var model=new DeadPixelModel(7); model.Step(1);
            for(int i=0;i<18;i++)
            {
                // 문제 번호의 경계와 확장된 판의 끝 칸까지 이동/선택이 같은 크기를 사용하는지 검사합니다.
                int size=i>=17?6:i>=11?5:i>=7?4:3;
                Assert.That(model.BoardSize,Is.EqualTo(size));
                Assert.That(model.TargetIndex,Is.InRange(0,size*size-1));
                while(model.CursorX!=model.TargetIndex%size) model.Move(model.TargetIndex%size-model.CursorX,0);
                while(model.CursorY!=model.TargetIndex/size) model.Move(0,model.TargetIndex/size-model.CursorY);
                int previousX=model.CursorX, previousY=model.CursorY;
                model.Select();
                // 8/12/18번째 판 확장 시점도 커서를 중앙으로 되돌리지 않습니다.
                Assert.That(model.CursorX,Is.EqualTo(previousX)); Assert.That(model.CursorY,Is.EqualTo(previousY));
            }
            Assert.That(model.Result,Is.EqualTo(DeadPixelStep.Success)); Assert.That(model.TimeLeft,Is.EqualTo(17));
            model.Select(); model.Step(100); Assert.That(model.Score,Is.EqualTo(18));
        }
        [Test]
        public void DeadPixel_WrongSelectionAndTimeoutFail_RetryResets()
        {
            var wrong=new DeadPixelModel(1); Set(wrong,"TargetIndex",0); wrong.Select(); Assert.That(wrong.Result,Is.EqualTo(DeadPixelStep.Wrong));
            var timeout=new DeadPixelModel(1); timeout.Step(18); Assert.That(timeout.Result,Is.EqualTo(DeadPixelStep.Timeout));
            Assert.That(new DeadPixelModel(1).TimeLeft,Is.EqualTo(18));
        }
    }
}
