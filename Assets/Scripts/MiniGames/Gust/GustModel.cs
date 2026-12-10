using System;
namespace GE.MiniGames.Gust
{
    public enum GustStep { Running, Success, WallHit }
    // A/D 한 번의 이동 구간을 받아 맞바람→예고→STOP을 고정 시간으로 진행합니다.
    public sealed class GustModel
    {
        public const int Duration = 18;
        public const double MoveSpeed = 340;
        public const double UnitsPerPixel = 4;
        public const double LeftWallContact = (12 + 5.5) * UnitsPerPixel;
        public const double RightWallContact = 100 * UnitsPerPixel - LeftWallContact;
        // 연타 조작력과 전환 시간은 유지하고 맞바람·예고·역풍만 이전 대비 10% 강화합니다.
        private const double WindScale = .88;
        private readonly Random random;
        private double accumulator, phaseTimer = 1.9;
        private int ticks;
        public double PlayerX { get; private set; } = 200;
        public double WindForce { get; private set; } = -165 * WindScale;
        public int WindDirection { get; private set; } = -1;
        public bool Warning { get; private set; }
        public bool StopActive { get; private set; }
        public double TimeLeft => Math.Max(0, Duration - ticks / 120.0);
        public GustStep Result { get; private set; }
        public GustModel(int? seed = null) { random = seed.HasValue ? new Random(seed.Value) : new Random(); }
        // 벽 안쪽의 12번째 픽셀과 11픽셀 너비 종이비행기의 바깥쪽이 맞닿으면 실패합니다.
        private void CheckWall()
        {
            if (PlayerX <= LeftWallContact || PlayerX >= RightWallContact) Result = GustStep.WallHit;
        }
        // 축 입력은 -1/0/1로 정규화합니다. 공통 Playing 틱에서만 호출되어 정지 중에는 바람과 이동도 멈춥니다.
        public void Step(double dt, int direction = 0)
        {
            if (Result != GustStep.Running || dt <= 0) return;
            accumulator += dt; const double step = 1d / 120;
            while (accumulator + 1e-10 >= step && Result == GustStep.Running)
            {
                accumulator -= step; ticks++; phaseTimer -= step;
                if (phaseTimer <= 1e-10)
                {
                    if (StopActive) { StopActive = false; WindDirection = -1; phaseTimer = 1.5 + random.NextDouble() * .7; }
                    else if (!Warning) { Warning = true; phaseTimer = .45; }
                    else
                    {
                        // STOP 진입마다 독립 추첨합니다. 33%는 맞바람을 유지하고 나머지는 역풍으로 바뀝니다.
                        Warning = false; StopActive = true;
                        WindDirection = random.NextDouble() < .33 ? -1 : 1;
                        // 실제 역풍만 0.65초의 1.6배로 연장하고 반전 없는 STOP은 기존 길이를 유지합니다.
                        phaseTimer = WindDirection > 0 ? .65 * 1.6 : .65;
                    }
                }
                double elapsed = ticks / 120.0;
                WindForce = (Warning ? -55 : WindDirection < 0 ? -(165 + elapsed * 5.5 + Math.Sin(elapsed * 5) * 20) : 55) * WindScale;
                PlayerX += (WindForce + Math.Sign(direction) * MoveSpeed) * step; CheckWall();
                if (ticks >= Duration * 120 && Result == GustStep.Running) Result = GustStep.Success;
            }
        }
    }
}
