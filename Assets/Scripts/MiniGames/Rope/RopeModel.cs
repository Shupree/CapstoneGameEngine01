using System;
using System.Collections.Generic;
namespace GE.MiniGames.Rope
{
    public enum RopeStep { Running, Success, Tilted, BallDropped }
    // PNG의 각 열에서 위·아래 투명 여백을 제외한 외곽선으로 적재 높이를 계산합니다.
    public sealed class BlockShape
    {
        internal static readonly BlockShape[] All = {
            new BlockShape(9, 77, new byte[] { 1, 0, 0, 0, 0, 0, 0, 0, 1 }, new byte[] { 1, 0, 0, 0, 0, 0, 0, 0, 1 }),
            new BlockShape(11, 109, new byte[] { 2, 1, 0, 0, 0, 0, 0, 0, 0, 1, 2 }, new byte[] { 2, 1, 0, 0, 0, 0, 0, 0, 0, 1, 2 }),
            new BlockShape(12, 144, new byte[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, new byte[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }),
            new BlockShape(18, 248, new byte[] { 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1 }, new byte[] { 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1 }),
            new BlockShape(7, 66, new byte[] { 1, 0, 0, 0, 1, 1, 0, 0, 0, 1 }, new byte[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }),
            new BlockShape(10, 132, new byte[] { 1, 1, 1, 1, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1 }, new byte[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }),
            new BlockShape(8, 99, new byte[] { 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1 }, new byte[] { 0, 0, 0, 0, 2, 3, 3, 3, 3, 3, 2, 0, 0, 0, 0 }),
            new BlockShape(15, 225, new byte[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, new byte[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }),
        };
        public int Width => Top.Length;
        public readonly int Height;
        public readonly double Weight;
        internal readonly byte[] Top, Bottom;

        private BlockShape(int height, int opaquePixels, byte[] top, byte[] bottom)
        {
            Height = height; Top = top; Bottom = bottom;
            // 가장 작은 실면적 66픽셀과 가장 큰 248픽셀을 기존 무게 범위 1.1~2.7에 대응시킵니다.
            Weight = 1.1 + (opaquePixels - 66) * 1.6 / (248 - 66);
        }
    }
    public sealed class RopeBlock
    {
        public double X, Y, Speed, StackY, DropAngle;
        public bool Dropped;
        public readonly int Variant;
        public BlockShape Shape => BlockShape.All[Variant];
        public const double ArtScale = .7;
        public const double UnitsPerArtPixel = RopeModel.UnitsPerPixel * ArtScale;
        public double Width => Shape.Width * UnitsPerArtPixel;
        public double Height => Shape.Height * UnitsPerArtPixel;
        // 무게와 다음 생성까지의 시간을 함께 늘려 단위 시간당 평균 하중을 유지합니다.
        public const double LoadScale = 1.2;
        public double Weight => Shape.Weight * LoadScale;
        public RopeBlock(int variant) { Variant = variant; }
    }
    // GE_JSH의 물건·충격·돌풍·적재 토크를 60Hz로 계산합니다. 상태 전환은 기존 컨트롤러가 담당합니다.
    public sealed class RopeModel
    {
        private readonly Random random;
        public const int Duration = 18;
        // 85픽셀 판이 기존 물리 폭 250을 차지하도록 모든 길이에 동일한 환산값을 씁니다.
        public const double UnitsPerPixel = 250d/85, PivotY = 228, HalfBoardHeight = 2.5 * UnitsPerPixel;
        public const double BottomY = PivotY + 15 * UnitsPerPixel;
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
            int variant = random.Next(BlockShape.All.Length);
            var block = new RopeBlock(variant) { X=x, Y=30 };
            block.Speed = 170 + (block.Shape.Weight-1.1)*25 + random.NextDouble()*30;
            falling.Add(block);
        }

        // 같은 판 좌표에서 가로로 겹치는 불투명 열끼리만 접촉 높이를 비교합니다.
        private double SupportHeight(RopeBlock block, double x, int count)
        {
            double height = 0;
            for (int j=0; j<count; j++)
            {
                var lower = attached[j];
                double offset = (x - block.Width/2 - lower.X + lower.Width/2) / RopeBlock.UnitsPerArtPixel;
                if (offset >= lower.Shape.Width || offset + block.Shape.Width <= 0) continue;
                for (int col=0; col<block.Shape.Width; col++)
                {
                    int first = Math.Max(0,(int)Math.Floor(offset+col+1e-8));
                    int end = Math.Min(lower.Shape.Width,(int)Math.Ceiling(offset+col+1-1e-8));
                    for (int k=first; k<end; k++)
                        height = Math.Max(height, lower.StackY + lower.Height -
                            (lower.Shape.Top[k] + block.Shape.Bottom[col]) * RopeBlock.UnitsPerArtPixel);
                }
            }
            return height;
        }
        // 실패는 시간 만료보다 우선합니다. 공통 일시정지 중에는 이 함수를 호출하지 않습니다.
        public void Step(double dt,int direction)
        {
            if(Result!=RopeStep.Running || dt<=0)return;
            accumulator+=dt;const double step=1d/60;
            while(accumulator+1e-10>=step && Result==RopeStep.Running)
            {
                accumulator-=step;ticks++;spawnTimer-=step;
                if(spawnTimer<=1e-10 && ticks<Duration*60){Spawn();spawnTimer=(.85+random.NextDouble()*.35)*RopeBlock.LoadScale;}
                // 빈 판에는 자동 기울기와 돌풍을 적용하지 않습니다. A/D 조작과 기존 관성은 계속 반영합니다.
                if (attached.Count > 0) gustTimer-=step;
                if(attached.Count > 0 && gustTimer<=1e-10){velocity+=(random.NextDouble()>.5?1:-1)*(35+random.NextDouble()*30);gustTimer=1.1+random.NextDouble()*.8;}
                double sin=Math.Sin(Angle*Math.PI/180);
                for(int i=falling.Count-1;i>=0;i--)
                {
                    var b=falling[i];b.Y+=b.Speed*step;
                    // 판을 떠난 상자는 다시 붙이지 않습니다. 화면 아래로 실제 낙하한 뒤에만 실패합니다.
                    if(b.Dropped)
                    {
                        b.Speed+=900*step;
                        if(b.Y-b.Height/2>BottomY)Result=RopeStep.BallDropped;
                        continue;
                    }
                    // 느려진 낙하에 맞춰 착지 충격도 낮춰 연속 적재가 순간적으로 조작 한계를 넘지 않게 합니다.
                    double cos = Math.Cos(Angle*Math.PI/180);
                    double dy = b.Y-PivotY;
                    double localX = cos*b.X + sin*dy;
                    double above = sin*b.X - cos*dy;
                    double support = SupportHeight(b,localX,attached.Count);
                    if(above-b.Height/2 > HalfBoardHeight+support) continue;
                    if(Math.Abs(localX)-b.Width/2 >= 125) { b.Dropped=true; b.DropAngle=Angle; continue; }
                    b.X=localX; b.StackY=support; attached.Add(b);
                    velocity+=b.X/125*b.Weight*24; falling.RemoveAt(i);
                }
                // 8도 이하는 정지 마찰로 버팁니다. 작은 보정 입력의 누적으로 수평 근처에서도 미끄러지던 실패를 막습니다.
                double slide=Math.Sign(Angle)*Math.Sin(Math.Max(0,Math.Abs(Angle)-8)*Math.PI/180)*68;
                for(int i=attached.Count-1;i>=0;i--)
                {
                    var b=attached[i];b.X+=slide*step;
                    if(Math.Abs(b.X)-b.Width/2<125)continue;
                    // 중심점이 아닌 전체 밑면이 판을 벗어나면 표시와 같은 월드 좌표로 자유 낙하를 시작합니다.
                    double cos=Math.Cos(Angle*Math.PI/180),height=HalfBoardHeight+b.StackY+b.Height/2,x=b.X;
                    b.X=cos*x+sin*height;b.Y=PivotY+sin*x-cos*height;b.Speed=0;b.Dropped=true;b.DropAngle=Angle;
                    attached.RemoveAt(i);falling.Add(b);
                }
                if(Result!=RopeStep.Running)break;
                for(int i=0;i<attached.Count;i++)
                {
                    var b=attached[i]; b.StackY=SupportHeight(b,b.X,i);
                }
                double loadForce = attached.Count == 0 ? 0 : Angle*1.9 + Torque();
                velocity=(velocity+(loadForce+Math.Sign(direction)*265)*step)*.935;
                Angle+=velocity*step;
                if(Math.Abs(Angle)>=46)Result=RopeStep.Tilted;
                // 끝나는 순간 이미 떨어지는 상자가 있으면 착지 실패까지 기다려 성공으로 덮지 않습니다.
                else if(ticks>=Duration*60 && !falling.Exists(b=>b.Dropped))Result=RopeStep.Success;
            }
        }
    }
}
