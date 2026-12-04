using System;

namespace GE.MiniGames.Rope
{
    public enum RopeStep { Running, Success, Tilted, BallDropped }

    // HTML의 60fps 관성·바람 수치를 고정 간격으로 계산해 화면 프레임률과 난도를 분리합니다.
    public sealed class RopeModel
    {
        private readonly Random random;
        private double accumulator, velocity, wind, ballVelocity;
        private int ticks;
        private double fallTime, fallVelocityX, fallVelocityY;
        public bool Falling { get; private set; }
        // 판 회전과 분리된 피벗 기준 좌표로 낙하를 보관합니다. 떨어진 뒤에는 조작으로 복귀하지 않습니다.
        public double FallX { get; private set; }
        public double FallY { get; private set; }
        public double Angle { get; private set; }
        public double BallPosition { get; private set; }
        public double TimeLeft => Math.Max(0, 5 - ticks / 60.0);
        public RopeStep Result { get; private set; }
        public RopeModel(int? seed = null)
        {
            random = seed.HasValue ? new Random(seed.Value) : new Random();
            Angle = (random.NextDouble() > .5 ? 1 : -1) * (10 + random.NextDouble() * 5);
            BallPosition = (random.NextDouble() - .5) * 40;
        }

        // 실패를 시간 만료보다 먼저 판정합니다. 정지 중에는 컨트롤러가 이 함수를 호출하지 않습니다.
        public void Step(double dt, int direction)
        {
            if (Result != RopeStep.Running || dt <= 0) return;
            accumulator += dt;
            const double step = 1.0 / 60;
            while (accumulator + 1e-10 >= step && Result == RopeStep.Running)
            {
                accumulator -= step;
                if (Falling)
                {
                    fallTime += step;
                    FallX += fallVelocityX * step;
                    FallY += fallVelocityY * step - 260 * step * step;
                    fallVelocityY -= 520 * step;
                    // 최소 0.35초 낙하를 보여주고 공 전체가 아래 줄을 지나면 실패합니다. 낙하 중 성공 시간은 멈춥니다.
                    if (fallTime >= .35 && FallY <= -42) Result = RopeStep.BallDropped;
                    continue;
                }
                wind = random.NextDouble() < .03 ? (random.NextDouble() - .5) * 100 : wind * .88;
                velocity = (velocity + (Angle + wind + Math.Sign(direction) * 55) * step) * .96;
                Angle += velocity * step;
                // 시작 직후 조작을 파악할 여유를 주고 1.5초 동안 공의 가속을 55%에서 기존 값까지 올립니다.
                double warmup = .55 + .45 * Math.Min(1, ticks / 90.0);
                ballVelocity = (ballVelocity + Angle * 12 * warmup * step) * .98;
                BallPosition += ballVelocity * step;
                if (Math.Abs(Angle) >= 48) Result = RopeStep.Tilted;
                else if (Math.Abs(BallPosition) > 100)
                {
                    Falling = true;
                    double angle = Angle * Math.PI / 180, cos = Math.Cos(angle), sin = Math.Sin(angle);
                    FallX = BallPosition * cos + 32 * sin; FallY = -BallPosition * sin + 32 * cos;
                    fallVelocityX = ballVelocity * cos; fallVelocityY = -ballVelocity * sin;
                }
                else if (++ticks >= 300) Result = RopeStep.Success;
            }
        }
    }
}
