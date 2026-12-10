using System.Reflection;
using System.Collections.Generic;
using GE.MiniGames.SafeZone;
using GE.MiniGames.Stack;
using NUnit.Framework;
using UnityEngine;

namespace GE.MiniGames.Tests
{
    // 원본의 피격 경계·경고 유예·최소 너비 보정을 고정 배치로 검증합니다.
    [Category("HtmlMiniGames")]
    public sealed class SafeZoneStackTests
    {
        // 실제 경고 영역을 읽어 가장 가까운 안전 칸으로 이동하며 중앙/모서리에서 18회 모두 회피합니다.
        [Test]
        public void SafeZone_EveryWaveHasReachableEscapeAfterReactionDelay()
        {
            int single=0, dual=0, crossed=0;
            for(int seed=0;seed<200;seed++)
            {
                var model=new SafeZoneModel(seed); ZoneAttack wave=null; int reaction=0; Vector2 target=model.Player;
                Property(model,"Player",seed%4==0?new Vector2(26,12):seed%4==1?new Vector2(374,288):model.Player);
                for(int tick=0;tick<5000 && model.Result==SafeZoneStep.Running;tick++)
                {
                    int x=0,y=0;
                    if(model.Attacks.Count>0)
                    {
                        if(wave!=model.Attacks[0])
                        {
                            wave=model.Attacks[0];reaction=24;target=FindEscape(model);
                            if(model.Attacks.Count==1)single++;
                            else {dual++;if((model.Attacks[0].Bounds.width==400)!=(model.Attacks[1].Bounds.width==400))crossed++;}
                            var body=new Rect(model.Player.x-26,model.Player.y-12,52,24);
                            Assert.That(model.Attacks[0].Bounds.Overlaps(body),Is.True,"제자리 대기를 허용하지 않는 첫 공격");
                        }
                        if(reaction--<=0)
                        {
                            if(Mathf.Abs(target.x-model.Player.x)>1.5f)x=System.Math.Sign(target.x-model.Player.x);
                            if(Mathf.Abs(target.y-model.Player.y)>1.5f)y=System.Math.Sign(target.y-model.Player.y);
                        }
                    }
                    model.Step(1d/120,x,y);
                    Assert.That(model.Result,Is.Not.EqualTo(SafeZoneStep.Hit),"seed="+seed+" tick="+tick);
                }
                Assert.That(model.Result,Is.EqualTo(SafeZoneStep.Success));
                Assert.That(model.Dodged,Is.EqualTo(18));model.Step(5,1,1);Assert.That(model.Dodged,Is.EqualTo(18));
            }
            Assert.That(single/(float)(single+dual),Is.InRange(.47f,.53f));
            Assert.That(crossed,Is.GreaterThan(100));
        }
        private static Vector2 FindEscape(SafeZoneModel model)
        {
            // 화면 전체에서 실제 몸보다 넓은 여유를 검사해 무작위 패턴의 탈출 가능성을 독립적으로 탐색합니다.
            Vector2 best=model.Player;float distance=float.PositiveInfinity;
            for(int y=12;y<=288;y+=6)for(int x=26;x<=374;x+=6)
            {
                bool safe=true;
                foreach(var attack in model.Attacks)
                    if(attack.Bounds.Overlaps(new Rect(x-29,y-15,58,30))){safe=false;break;}
                float d=Mathf.Max(Mathf.Abs(x-model.Player.x),Mathf.Abs(y-model.Player.y));
                if(safe && d<distance){distance=d;best=new Vector2(x,y);}
            }
            Assert.That(distance,Is.LessThanOrEqualTo(126));
            return best;
        }
        [Test]
        public void SafeZone_SeedsReproducePatterns_AndStandingStillLoses()
        {
            // 생성마다 시드를 새로 지정하지 않으므로 같은 시드는 재현되고 다른 시드는 다른 배치가 됩니다.
            var a=new SafeZoneModel(17);var b=new SafeZoneModel(17);var c=new SafeZoneModel(42);
            a.Step(.5,0,0);b.Step(.5,0,0);c.Step(.5,0,0);
            Assert.That(a.Attacks.Count,Is.EqualTo(b.Attacks.Count));
            for(int i=0;i<a.Attacks.Count;i++)Assert.That(a.Attacks[i].Bounds,Is.EqualTo(b.Attacks[i].Bounds));
            Assert.That(a.Attacks[0].Bounds,Is.Not.EqualTo(c.Attacks[0].Bounds));
            a.Step(1,0,0);Assert.That(a.Result,Is.EqualTo(SafeZoneStep.Hit));Assert.That(a.Dodged,Is.Zero);
        }
        private static void Field(object model, string name, object value)
        { model.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(model, value); }
        private static void Property(object model, string name, object value)
        { model.GetType().GetProperty(name).SetValue(model, value); }
        [Test]
        public void SafeZone_WarningIsHarmlessThenStrikeFailsAndFreezes()
        {
            var model = new SafeZoneModel(1); Field(model, "spawnTimer", 100d);
            var attacks = (List<ZoneAttack>)typeof(SafeZoneModel).GetField("attacks", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(model);
            attacks.Add(new ZoneAttack { Bounds = new Rect(160, 0, 80, 300) });
            model.Step(.99, 0, 0); Assert.That(model.Result, Is.EqualTo(SafeZoneStep.Running));
            model.Step(.01, 0, 0); Assert.That(model.Result, Is.EqualTo(SafeZoneStep.Hit));
            var position = model.Player; model.Step(2, 1, 1); Assert.That(model.Player, Is.EqualTo(position));
        }
        [Test]
        public void SafeZone_CanEscapeWarning_AndStrikeExpires()
        {
            var model = new SafeZoneModel(2); Field(model, "spawnTimer", 100d);
            var attacks = (List<ZoneAttack>)typeof(SafeZoneModel).GetField("attacks", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(model);
            attacks.Add(new ZoneAttack { Bounds = new Rect(160, 0, 80, 300) });
            model.Step(1, 1, 0); Assert.That(model.Result, Is.EqualTo(SafeZoneStep.Running));
            Assert.That(model.Attacks[0].Striking, Is.True);
            model.Step(.2, 0, 0); Assert.That(model.Attacks.Count, Is.Zero);
        }
        [Test]
        public void SafeZone_SurvivalAndMovementBoundaryReset()
        {
            var model = new SafeZoneModel(1); Field(model, "spawnTimer", 100d);
            // 공격을 피하지 않았다면 시간이 지나도 횟수가 증가하지 않습니다.
            model.Step(7, -1, -1); Assert.That(model.Result, Is.EqualTo(SafeZoneStep.Running));
            Assert.That(model.Player, Is.EqualTo(new Vector2(26, 12))); Assert.That(model.Dodged, Is.Zero);
            Assert.That(new SafeZoneModel(1).Player, Is.EqualTo(new Vector2(200, 150)));
        }
        [Test]
        public void SafeZone_GlowEdgesAndAfterglowDoNotHit()
        {
            var model = new SafeZoneModel(2);
            Field(model, "spawnTimer", 100d);
            var attacks = (List<ZoneAttack>)typeof(SafeZoneModel).GetField("attacks", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(model);
            attacks.Add(new ZoneAttack { Bounds = new Rect(160, 0, 76, 300), Striking = true, Timer = .2 });
            // 기체의 왼쪽 끝 233은 광선 원화 끝(236)과 겹치지만 축소한 판정 끝(232) 바깥입니다.
            Property(model, "Player", new Vector2(259, 150));
            model.Step(.2, 0, 0);
            Assert.That(model.Result, Is.EqualTo(SafeZoneStep.Running));
            Assert.That(model.Attacks, Is.Empty);
            Assert.That(model.Backlights[0].TimeLeft, Is.EqualTo(.5d));
            Property(model, "Player", new Vector2(198, 150));
            model.Step(.25, 0, 0);
            Assert.That(model.Result, Is.EqualTo(SafeZoneStep.Running));
            Assert.That(model.Backlights[0].TimeLeft, Is.EqualTo(.25).Within(.00001));
            model.Step(.25, 0, 0);
            Assert.That(model.Backlights, Is.Empty);
        }

        // 두 띠는 교차할 수 있지만 생성 수가 두 개를 초과하거나 이전 공격과 누적되면 안 됩니다.
        [Test]
        public void SafeZone_GeneratedWaveHasOneOrTwoBands()
        {
            for(int seed=0;seed<100;seed++)
            {
                var model=new SafeZoneModel(seed);model.Step(.5,0,0);
                Assert.That(model.Attacks.Count,Is.InRange(1,2));
            }
        }
        [Test]
        public void Stack_SmallOverlapKeepsMinimumWidth_AndTouchingFails()
        {
            var model = new StackModel(1);
            var support = model.Blocks[0]; float right = support.X + support.Width;
            Property(model, "Current", model.Current.AtX(right - 1)); model.Drop();
            Assert.That(model.Count, Is.EqualTo(1)); Assert.That(model.Blocks[1].Width, Is.EqualTo(14));
            Assert.That(model.Blocks[1].X, Is.EqualTo(right - StackModel.MinimumWidth));
            Property(model, "Current", model.Current.AtX(right)); model.Drop();
            Assert.That(model.Result, Is.EqualTo(StackStep.Missed));
        }
        [Test]
        public void Stack_SevenPerfectDropsWinAndFreeze_RetryStartsFromBase()
        {
            var model = new StackModel(4);
            for (int i = 0; i < 7; i++)
            {
                var top = model.Blocks[model.Blocks.Count - 1];
                Property(model, "Current", model.Current.AtX(top.X)); model.Drop();
            }
            Assert.That(model.Result, Is.EqualTo(StackStep.Success)); Assert.That(model.Count, Is.EqualTo(7));
            var current = model.Current; model.Step(1); model.Drop(); Assert.That(model.Count, Is.EqualTo(7));
            Assert.That(model.Current, Is.EqualTo(current)); Assert.That(new StackModel(4).Count, Is.Zero);
        }
        [Test]
        public void Stack_EachBlockAlternatesEdgesAndMovesInward()
        {
            // 초기 블록과 후속 블록 모두 양쪽에서 생성되고 화면 안쪽으로 이동해야 합니다.
            int left=0,right=0;
            for(int seed=0;seed<100;seed++)
            {
                var model=new StackModel(seed);
                for(int turn=0;turn<7;turn++)
                {
                    float x=model.Current.X, width=model.Current.Width;
                    Assert.That(x,Is.EqualTo(turn%2==0?0:StackModel.FieldWidth-width));
                    if(x==0)left++;else right++;
                    model.Step(.01f);
                    Assert.That((model.Current.X-x)*(x==0?1:-1),Is.GreaterThan(0));
                    var top=model.Blocks[model.Blocks.Count-1];
                    Property(model,"Current",model.Current.AtX(top.X)); model.Drop();
                }
            }
            Assert.That(left,Is.EqualTo(400)); Assert.That(right,Is.EqualTo(300));
        }
        [Test]
        public void Stack_BouncesWithoutLeavingField()
        {
            var model = new StackModel(9); bool reachedRight = false;
            float right = StackModel.FieldWidth - model.Current.Width;
            for (int i = 0; i < 200; i++)
            {
                model.Step(.1f); Assert.That(model.Current.X, Is.InRange(0, right));
                reachedRight |= model.Current.X == right;
            }
            Assert.That(reachedRight, Is.True);
        }
    }
}
