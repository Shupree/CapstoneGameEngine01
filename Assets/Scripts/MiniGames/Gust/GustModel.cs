using System;
namespace GE.MiniGames.Gust
{
    public enum GustStep { Running, Success, WallHit }
    // A/D 이동 입력을 받아 일반 바람, 예고, STOP 구간을 순서대로 진행합니다.
    public sealed class GustModel
    {
        public const int Duration = 18;
        public const double MoveSpeed = 340;
        public const double UnitsPerPixel = 4;
        public const double LeftWallContact = (12 + 5.5) * UnitsPerPixel;
        public const double RightWallContact = 100 * UnitsPerPixel - LeftWallContact;
        private const double WindScale = .88;
        private const double InitialWindStrength = 165 * WindScale;
        private readonly Random random;
        private double accumulator, phaseTimer = 3;
        private int ticks;
        public double PlayerX { get; private set; } = 200;
        public double WindForce { get; private set; } = -InitialWindStrength;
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
                    if (StopActive)
                    {
                        StopActive = false;
                        WindDirection = -1;
                        phaseTimer = 1.5 + random.NextDouble() * 2.5;
                    }
                    else if (!Warning) { Warning = true; phaseTimer = .45; }
                    else
                    {
                        // STOP은 33% 확률로 1.5~3초, 나머지는 1.5초간 유지합니다. 두 경우 모두 무풍입니다.
                        Warning = false; StopActive = true;
                        WindDirection = random.NextDouble() < .33 ? -1 : 1;
                        phaseTimer = WindDirection > 0 ? 1.5 : 1.5 + random.NextDouble() * 1.5;
                    }
                }
                // STOP에서는 위치 계산에 A/D 입력만 반영합니다. 화면도 WindForce가 0일 때만 STOP을 표시합니다.
                if (StopActive) WindForce = 0;
                else if (Warning) WindForce = -55 * WindScale;
                else
                {
                    double elapsed = ticks / 120.0;
                    double strength = (165 + elapsed * 5.5 + Math.Sin(elapsed * 5) * 20) * WindScale;
                    // 시작 세기를 넘는 부분만 72% 늘려 최솟값을 유지하고 18초 내 최고 세기를 약 30% 높입니다.
                    WindForce = -(strength + Math.Max(0, strength - InitialWindStrength) * .72);
                }
                PlayerX += (WindForce + Math.Sign(direction) * MoveSpeed) * step; CheckWall();
                if (ticks >= Duration * 120 && Result == GustStep.Running) Result = GustStep.Success;
            }
        }
    }
}
