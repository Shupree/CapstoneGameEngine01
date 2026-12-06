using System;
namespace GE.MiniGames.Gust
{
    public enum GustStep { Running, Success, WallHit }
    // GE_GPRB의 맞바람→예고→역풍을 고정 시간으로 진행합니다. Space는 새 눌림에만 반응합니다.
    public sealed class GustModel
    {
        private readonly Random random;
        private double accumulator,phaseTimer=1.9;
        private int ticks;
        public double PlayerX { get; private set; }=200;
        public double WindForce { get; private set; }=-165;
        public int WindDirection {get;private set;}=-1;
        public bool Warning {get;private set;}
        public double TimeLeft=>Math.Max(0,10-ticks/120.0);
        public GustStep Result {get;private set;}
        public GustModel(int? seed=null){random=seed.HasValue?new Random(seed.Value):new Random();}
        public void Push()
        {
            if(Result!=GustStep.Running)return;
            PlayerX+=WindDirection==1&&!Warning?34:24;CheckWall();
        }
        // 벽 폭 35와 캐릭터 반폭 14를 더한 실제 외곽 접촉을 판정합니다.
        private void CheckWall(){if(PlayerX<=49||PlayerX>=351)Result=GustStep.WallHit;}
        public void Step(double dt)
        {
            if(Result!=GustStep.Running||dt<=0)return;
            accumulator+=dt;const double step=1d/120;
            while(accumulator+1e-10>=step&&Result==GustStep.Running)
            {
                accumulator-=step;ticks++;phaseTimer-=step;
                if(phaseTimer<=1e-10)
                {
                    if(WindDirection==1){WindDirection=-1;phaseTimer=1.5+random.NextDouble()*.7;}
                    else if(!Warning){Warning=true;phaseTimer=.45;}
                    else{Warning=false;WindDirection=1;phaseTimer=.65;}
                }
                double elapsed=ticks/120.0;
                WindForce=Warning?-55:WindDirection<0?-(165+elapsed*5.5+Math.Sin(elapsed*5)*20):55;
                PlayerX+=WindForce*step;CheckWall();
                if(ticks>=1200&&Result==GustStep.Running)Result=GustStep.Success;
            }
        }
    }
}