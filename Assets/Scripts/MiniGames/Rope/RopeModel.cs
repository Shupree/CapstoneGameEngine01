using System;
using System.Collections.Generic;
namespace GE.MiniGames.Rope
{
    public enum RopeStep { Running, Success, Tilted, BallDropped }
    public sealed class RopeBlock
    {
        public double X, Y, Size, Weight, Speed, StackY;
    }
    // GE_JSH의 물건·충격·돌풍·적재 토크를 60Hz로 계산합니다. 상태 전환은 기존 컨트롤러가 담당합니다.
    public sealed class RopeModel
    {
        private readonly Random random;
        private double accumulator, velocity, spawnTimer=.15, gustTimer=1.2;
        private int ticks;
        private readonly List<RopeBlock> falling=new List<RopeBlock>(), attached=new List<RopeBlock>();
        public IReadOnlyList<RopeBlock> FallingBlocks => falling;
        public IReadOnlyList<RopeBlock> AttachedBlocks => attached;
        public double Angle { get; private set; }
        public double TimeLeft => Math.Max(0,10-ticks/60.0);
        public RopeStep Result { get; private set; }
        public RopeModel(int? seed=null)
        {random=seed.HasValue?new Random(seed.Value):new Random(); Angle=(random.NextDouble()>.5?1:-1)*9;}
        private double Torque() {double total=0;foreach(var b in attached)total+=b.X*b.Weight*.42;return total;}
        // 한쪽 적재 토크가 크면 반대쪽 물건을 생성하는 HTML의 완화 규칙도 유지합니다.
        private void Spawn(int side=0)
        {
            double torque=Torque(), x=(random.NextDouble()*2-1)*103;
            if(side!=0)x=side*(35+random.NextDouble()*68);
            else if(Math.Abs(torque)>95)x=-Math.Sign(torque)*(45+random.NextDouble()*58);
            double roll=random.NextDouble();
            falling.Add(new RopeBlock {X=x,Y=30,Size=roll<.32?26:roll<.68?20:15,
                Weight=roll<.32?2.7:roll<.68?1.8:1.1,Speed=(roll<.32?320:roll<.68?285:250)+random.NextDouble()*50});
        }
        // 실패는 시간 만료보다 우선합니다. 공통 일시정지 중에는 이 함수를 호출하지 않습니다.
        public void Step(double dt,int direction)
        {
            if(Result!=RopeStep.Running || dt<=0)return;
            accumulator+=dt;const double step=1d/60;
            while(accumulator+1e-10>=step && Result==RopeStep.Running)
            {
                accumulator-=step;ticks++;spawnTimer-=step;gustTimer-=step;
                if(spawnTimer<=1e-10){Spawn();if(random.NextDouble()<.35)Spawn(random.NextDouble()>.5?1:-1);spawnTimer=.34+random.NextDouble()*.22;}
                if(gustTimer<=1e-10){velocity+=(random.NextDouble()>.5?1:-1)*(35+random.NextDouble()*30);gustTimer=1.1+random.NextDouble()*.8;}
                double sin=Math.Sin(Angle*Math.PI/180);
                for(int i=falling.Count-1;i>=0;i--)
                {
                    var b=falling[i];b.Y+=b.Speed*step;
                    if(b.Y+b.Size/2>=228+sin*b.X){attached.Add(b);velocity+=b.X/125*b.Weight*37;falling.RemoveAt(i);}
                }
                foreach(var b in attached)
                {
                    b.X+=sin*68*step;
                    if(Math.Abs(b.X)>125){Result=RopeStep.BallDropped;break;}
                }
                if(Result!=RopeStep.Running)break;
                for(int i=0;i<attached.Count;i++)
                {
                    var b=attached[i];b.StackY=0;
                    for(int j=0;j<i;j++)if(Math.Abs(attached[j].X-b.X)<(attached[j].Size+b.Size)*.45)
                        b.StackY=Math.Max(b.StackY,attached[j].StackY+attached[j].Size);
                }
                velocity=(velocity+(Angle*1.9+Torque()+Math.Sign(direction)*265)*step)*.935;
                Angle+=velocity*step;
                if(Math.Abs(Angle)>=46)Result=RopeStep.Tilted;
                else if(ticks>=600)Result=RopeStep.Success;
            }
        }
    }
}