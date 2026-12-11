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
        internal readonly double BaseFallSpeed;
        internal readonly byte[] Top, Bottom;

        private BlockShape(int height, int opaquePixels, byte[] top, byte[] bottom)
        {
            Height = height; Top = top; Bottom = bottom;
            // 8종의 불투명 면적(66~248픽셀)에 비례해 착지 충격과 적재 토크에 쓰는 무게를 정합니다.
            double areaRatio = (opaquePixels - 66) / (248d - 66);
            Weight = 1.32 + areaRatio * (4.0 - 1.32);
            // 낙하 속도는 무게 조정과 독립적으로 기존의 면적별 기본값을 사용합니다.
            BaseFallSpeed = 170 + areaRatio * 40;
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
        // 생성 간격에만 배율을 적용하고 실제 하중은 상자별 무게를 그대로 사용합니다.
        public const double LoadScale = 1.2;
        public double Weight => Shape.Weight;
        public RopeBlock(int variant) { Variant = variant; }
    }
    // 상자 낙하, 착지 충격, 미끄러짐과 적재 토크를 60Hz로 계산합니다. 상태 전환은 컨트롤러가 담당합니다.
    public sealed class RopeModel
    {
        private readonly Random random;
        private readonly int[] variantOrder = new int[BlockShape.All.Length];
        public const int TargetBoxes = 18;
        public const int HoldSeconds = 5;
        private const int TicksPerSecond = 60;
        // 85픽셀 판이 기존 물리 폭 250을 차지하도록 모든 길이에 동일한 환산값을 씁니다.
        public const double UnitsPerPixel = 250d/85, PivotY = 228, HalfBoardHeight = 2.5 * UnitsPerPixel;
        public const double BottomY = PivotY + 15 * UnitsPerPixel;
        private double accumulator, velocity, spawnTimer=.6;
        private int holdTicksLeft;
        private readonly List<RopeBlock> falling=new List<RopeBlock>(), attached=new List<RopeBlock>();
        public IReadOnlyList<RopeBlock> FallingBlocks => falling;
        public IReadOnlyList<RopeBlock> AttachedBlocks => attached;
        public double Angle { get; private set; }
        public int SpawnedCount { get; private set; }
        public double HoldTimeLeft => (double)holdTicksLeft / TicksPerSecond;
        public RopeStep Result { get; private set; }
        public RopeModel(int? seed = null)
        {
            random = seed.HasValue ? new Random(seed.Value) : new Random();
            Angle = (random.NextDouble() > .5 ? 1 : -1) * 9;
            for (int i = 0; i < variantOrder.Length; i++) variantOrder[i] = i;
        }

        // 이번 묶음에서 아직 뽑지 않은 종류 중 하나를 현재 칸과 맞바꿉니다.
        // 8개를 모두 사용하면 첫 칸부터 다시 섞어 새 묶음을 시작합니다.
        private int DrawVariant()
        {
            int current = SpawnedCount % variantOrder.Length;
            int selected = random.Next(current, variantOrder.Length);
            (variantOrder[current], variantOrder[selected]) = (variantOrder[selected], variantOrder[current]);
            return variantOrder[current];
        }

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
            var block = new RopeBlock(DrawVariant()) { X=x, Y=30 };
            block.Speed = block.Shape.BaseFallSpeed + random.NextDouble() * 30;
            falling.Add(block);
            SpawnedCount++;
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
        // 마지막 상자를 생성한 다음 틱부터 생존 시간을 세며, 그동안에도 판과 상자는 움직입니다.
        private void UpdateSpawning(double step)
        {
            if (SpawnedCount >= TargetBoxes)
            {
                if (holdTicksLeft > 0) holdTicksLeft--;
                return;
            }

            spawnTimer -= step;
            if (spawnTimer > 1e-10) return;
            Spawn();
            if (SpawnedCount == TargetBoxes) holdTicksLeft = HoldSeconds * TicksPerSecond;
            else spawnTimer = (.85 + random.NextDouble() * .35) * RopeBlock.LoadScale;
        }

        // 공통 일시정지 중에는 물리 연산과 마지막 생존 시간 모두 멈춥니다.
        public void Step(double dt,int direction)
        {
            if(Result!=RopeStep.Running || dt<=0)return;
            accumulator+=dt;const double step=1d/TicksPerSecond;
            while(accumulator+1e-10>=step && Result==RopeStep.Running)
            {
                accumulator -= step;
                UpdateSpawning(step);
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
                    double cos = Math.Cos(Angle*Math.PI/180);
                    double dy = b.Y-PivotY;
                    double localX = cos*b.X + sin*dy;
                    double above = sin*b.X - cos*dy;
                    double support = SupportHeight(b,localX,attached.Count);
                    if(above-b.Height/2 > HalfBoardHeight+support) continue;
                    if(Math.Abs(localX)-b.Width/2 >= 125) { b.Dropped=true; b.DropAngle=Angle; continue; }
                    b.X=localX; b.StackY=support; attached.Add(b);
                    // 착지 순간에만 중심에서의 거리와 무게에 비례한 충격을 각속도에 더합니다.
                    velocity += b.X / 125 * b.Weight * 32;
                    falling.RemoveAt(i);
                }
                // 좌우 4도부터 초당 1.2만큼 미끄러지고, 초과 각도에 따라 사인 곡선으로 빨라집니다.
                double excessAngle = Math.Abs(Angle) - 4;
                double slide = excessAngle < 0 ? 0
                    : Math.Sign(Angle) * (1.2 + Math.Sin(excessAngle * Math.PI / 180) * 68);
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
                // 마지막 틱에도 기울기와 낙하 실패가 우선이며 이미 판을 떠난 상자의 낙하가 끝날 때까지 기다립니다.
                else if (SpawnedCount == TargetBoxes && holdTicksLeft == 0 && !falling.Exists(b => b.Dropped))
                    Result = RopeStep.Success;
            }
        }
    }
}
