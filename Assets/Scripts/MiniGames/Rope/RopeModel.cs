using System;
using System.Collections.Generic;
namespace GE.MiniGames.Rope
{
    public enum RopeStep { Running, Success, Tilted, BallDropped }
    public sealed class RopeBlock
    {
        public double X, Y, Size, Weight, Speed, StackY;
        public bool Dropped;
    }
    // GE_JSH의 물건·충격·돌풍·적재 토크를 60Hz로 계산합니다. 상태 전환은 기존 컨트롤러가 담당합니다.
    public sealed class RopeModel
    {
        private readonly Random random;
        public const int Duration = 18;
        private double accumulator, velocity, spawnTimer=.6, gustTimer=1.2;
        private int ticks;
        private readonly List<RopeBlock> falling=new List<RopeBlock>(), attached=new List<RopeBlock>();
        public IReadOnlyList<RopeBlock> FallingBlocks => falling;
        public IReadOnlyList<RopeBlock> AttachedBlocks => attached;
        public double Angle { get; private set; }
        public double TimeLeft => Math.Max(0,Duration-ticks/60.0);
        public RopeStep Result { get; private set; }
        public RopeModel(int? seed=null)
        {random=seed.HasValue?new Random(seed.Value):new Random(); Angle=(random.NextDouble()>.5?1:-1)*9;}
        // 적재 토크와 판 자체 기울기 힘의 합이 조작력 265를 넘으면 반대 키를 눌러도 복구할 수 없었습니다.
        // 적재 기여를 160으로 제한해 실패 각도 직전에도 반대 방향 조작이 실제 복구력을 갖게 합니다.
        private double Torque()
        {
            double total=0;foreach(var b in attached)total+=b.X*b.Weight*.42;
            return Math.Max(-160,Math.Min(160,total));
        }
        // 한쪽 적재 토크가 크면 반대쪽 물건을 생성하는 HTML의 완화 규칙도 유지합니다.
        private void Spawn(int side=0)
        {
            double torque=Torque(), x=(random.NextDouble()*2-1)*103;
            if(side!=0)x=side*(35+random.NextDouble()*68);
            else if(Math.Abs(torque)>95)x=-Math.Sign(torque)*(45+random.NextDouble()*58);
            double roll=random.NextDouble();
            falling.Add(new RopeBlock {X=x,Y=30,Size=roll<.32?26:roll<.68?20:15,
                // 낙하 속도를 낮추고 생성은 한 번에 하나만 하여 18초 동안 적재를 조절할 여유를 줍니다.
                Weight=roll<.32?2.7:roll<.68?1.8:1.1,Speed=(roll<.32?210:roll<.68?190:170)+random.NextDouble()*30});
        }
        // 실패는 시간 만료보다 우선합니다. 공통 일시정지 중에는 이 함수를 호출하지 않습니다.
        public void Step(double dt,int direction)
        {
            if(Result!=RopeStep.Running || dt<=0)return;
            accumulator+=dt;const double step=1d/60;
            while(accumulator+1e-10>=step && Result==RopeStep.Running)
            {
                accumulator-=step;ticks++;spawnTimer-=step;gustTimer-=step;
                if(spawnTimer<=1e-10 && ticks<Duration*60){Spawn();spawnTimer=.85+random.NextDouble()*.35;}
                if(gustTimer<=1e-10){velocity+=(random.NextDouble()>.5?1:-1)*(35+random.NextDouble()*30);gustTimer=1.1+random.NextDouble()*.8;}
                double sin=Math.Sin(Angle*Math.PI/180);
                for(int i=falling.Count-1;i>=0;i--)
                {
                    var b=falling[i];b.Y+=b.Speed*step;
                    // 판을 떠난 상자는 다시 붙이지 않습니다. 화면 아래로 실제 낙하한 뒤에만 실패합니다.
                    if(b.Dropped)
                    {
                        b.Speed+=900*step;
                        if(b.Y-b.Size/2>300)Result=RopeStep.BallDropped;
                        continue;
                    }
                    // 느려진 낙하에 맞춰 착지 충격도 낮춰 연속 적재가 순간적으로 조작 한계를 넘지 않게 합니다.
                    if(b.Y+b.Size/2>=228+sin*b.X){attached.Add(b);velocity+=b.X/125*b.Weight*24;falling.RemoveAt(i);}
                }
                // 8도 이하는 정지 마찰로 버팁니다. 작은 보정 입력의 누적으로 수평 근처에서도 미끄러지던 실패를 막습니다.
                double slide=Math.Sign(Angle)*Math.Sin(Math.Max(0,Math.Abs(Angle)-8)*Math.PI/180)*68;
                for(int i=attached.Count-1;i>=0;i--)
                {
                    var b=attached[i];b.X+=slide*step;
                    if(Math.Abs(b.X)-b.Size/2<125)continue;
                    // 중심점이 아닌 전체 밑면이 판을 벗어나면 표시와 같은 월드 좌표로 자유 낙하를 시작합니다.
                    double cos=Math.Cos(Angle*Math.PI/180),height=5+b.StackY+b.Size/2,x=b.X;
                    b.X=cos*x+sin*height;b.Y=228+sin*x-cos*height;b.Speed=0;b.Dropped=true;
                    attached.RemoveAt(i);falling.Add(b);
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
                // 끝나는 순간 이미 떨어지는 상자가 있으면 착지 실패까지 기다려 성공으로 덮지 않습니다.
                else if(ticks>=Duration*60 && !falling.Exists(b=>b.Dropped))Result=RopeStep.Success;
            }
        }
    }
}
