using System;
using System.Collections.Generic;

namespace GE.MiniGames.Cross
{
    public enum CrossStep { Running, Collision, Success }

    // 코스 좌상단을 원점으로 원본 픽셀 단위를 사용합니다. 속도 적분 후 표시와 충돌에서 같은 픽셀로 반올림합니다.
    public sealed class CrossCar
    {
        public int Row { get; }
        public float Speed { get; }
        public int Direction { get; }
        public float X { get; internal set; }

        internal CrossCar(int row, float x, float speed, int direction)
        { Row = row; X = x; Speed = speed; Direction = direction; }
    }

    // 달팽이 배치·격자 이동·충돌을 담당합니다. 시간 공급, 정지, 결과 통지는 공통 컨트롤러의 책임입니다.
    public sealed class CrossModel
    {
        // 출발 행을 제외한 전진 18칸이 목표입니다. 5번째 안전지대와 마지막 도착 행도 진행에 포함합니다.
        public const int CellSize = 10, LaneHeight = 11, Columns = 10, RoadRows = 18, Rows = RoadRows + 1;
        public const int Width = Columns * CellSize, Height = Rows * LaneHeight, ViewportHeight = 75;
        public const int PlayerSize = 8, CarWidth = 18, CarHeight = 8;
        private readonly List<CrossCar> cars = new List<CrossCar>();
        public IReadOnlyList<CrossCar> Cars => cars;
        public int PlayerColumn { get; private set; } = Columns / 2;
        public int PlayerRow { get; private set; } = Rows - 1;
        // 출발 위치부터 전진한 칸 수를 표시하며, 뒤로 이동하면 진행률도 되돌아갑니다. 18칸 전진하면 0행입니다.
        public int CrossedLanes => Rows - 1 - PlayerRow;
        public float PlayerX => PlayerColumn * CellSize + (CellSize - PlayerSize) / 2;
        public int PlayerY => ActorTop(PlayerRow);
        public static int ActorTop(int row) => row * LaneHeight + 2;
        public static int PixelX(float x) => (int)Math.Floor(x + .5f);
        public CrossStep Result { get; private set; }

        // 출발점 기준 5칸과 양 끝 행은 달팽이 생성과 화면 표시가 공유하는 안전 구간입니다.
        public static bool IsSafeRow(int row) => row == 0 || row == Rows - 1
            || Rows - 1 - row == 5;

        public CrossModel(int? seed = null)
        {
            var random = seed.HasValue ? new Random(seed.Value) : new Random();
            for (int row = 1; row < Rows - 1; row++)
            {
                if (IsSafeRow(row)) continue;
                int direction = random.NextDouble() > .5 ? 1 : -1;
                // 기존 500폭 코스를 100픽셀로 환산해 화면을 가로지르는 시간과 생성 분포를 유지합니다.
                float speed = (float)((random.NextDouble() * 2 + 1.2) * .8 / (.01666 * 5));
                // 기존 차선당 장애물 수를 유지해 한 줄에 달팽이 한두 마리가 움직입니다.
                int count = random.Next(1, 3);
                for (int i = 0; i < count; i++)
                    cars.Add(new CrossCar(row, i * (Width / (float)count) + (float)random.NextDouble() * CellSize, speed, direction));
            }
        }

        // 한 입력에 상하좌우 한 칸만 이동합니다. 경계를 넘거나 종료 후 들어온 입력은 무시합니다.
        public CrossStep Move(int dx, int dy)
        {
            if (Result != CrossStep.Running || Math.Abs(dx) + Math.Abs(dy) != 1) return Result;
            int x = PlayerColumn + dx, y = PlayerRow + dy;
            if (x < 0 || x >= Columns || y < 0 || y >= Rows) return Result;
            PlayerColumn = x; PlayerRow = y;
            if (PlayerRow == 0) Result = CrossStep.Success;
            else if (HasCollision()) Result = CrossStep.Collision;
            return Result;
        }

        public bool HasCollision()
        {
            foreach (var car in cars)
                if (Overlaps(car, car.X, car.X)) return true;
            return false;
        }

        // 이동 경로까지 판정하여 낮은 프레임률의 통과 누락을 막습니다. 화면 반대편 래핑은 순간이동이므로
        // 출발점~도착점을 가로지르는 충돌로 취급하지 않고, 화면 밖으로 나간 뒤에만 위치를 재설정합니다.
        public CrossStep Step(float deltaTime)
        {
            if (Result != CrossStep.Running) return Result;
            if (HasCollision()) return Result = CrossStep.Collision;
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime <= 0) return Result;
            while (deltaTime > 0)
            {
                float dt = Math.Min(deltaTime, 1f / 120f);
                bool collision = false;
                foreach (var car in cars)
                {
                    float before = car.X;
                    car.X += car.Speed * car.Direction * dt;
                    collision |= Overlaps(car, before, car.X);
                    if (car.Direction == 1 && car.X > Width) car.X = -CarWidth;
                    else if (car.Direction == -1 && car.X + CarWidth < 0) car.X = Width;
                }
                if (collision) return Result = CrossStep.Collision;
                deltaTime -= dt;
            }
            return Result;
        }

        // 같은 행에서만 접촉합니다. 프레임 사이에 지나간 픽셀도 검사하되 화면 반대편으로 래핑하는 구간은 제외합니다.
        private bool Overlaps(CrossCar car, float before, float after)
        {
            if (car.Row != PlayerRow) return false;
            int left = (int)PlayerX;
            int first = Math.Max(PixelX(Math.Min(before, after)), left - CarWidth + 1);
            int last = Math.Min(PixelX(Math.Max(before, after)), left + PlayerSize - 1);
            for (int x = first; x <= last; x++)
                if (TouchesPixels(x - left, car.Direction)) return true;
            return false;
        }

        // 위에서 아래 순서이며 최하위 비트가 왼쪽 픽셀입니다. 다섯 껍질 색은 같은 알파 실루엣을 씁니다.
        private static readonly int[] PlayerMask = { 0, 60, 126, 126, 126, 126, 60, 0 };
        private static readonly int[] SnailLeft = { 0x3fc0, 0x7fe1, 0x7ff1, 0x7ff7, 0xffff, 0x1ffff, 0x3fffe, 0xfffc };
        private static readonly int[] SnailRight = Array.ConvertAll(SnailLeft, MirrorRow);

        private static int MirrorRow(int pixels)
        {
            int flipped = 0;
            for (int x = 0; x < CarWidth; x++)
                flipped = (flipped << 1) | ((pixels >> x) & 1);
            return flipped;
        }

        internal static bool TouchesPixels(int offset, int direction)
        {
            var snail = direction < 0 ? SnailLeft : SnailRight;
            for (int y = 0; y < PlayerSize; y++)
            {
                int aligned = offset < 0 ? snail[y] >> -offset : snail[y] << offset;
                if ((aligned & PlayerMask[y]) != 0) return true;
            }
            return false;
        }
    }
}
