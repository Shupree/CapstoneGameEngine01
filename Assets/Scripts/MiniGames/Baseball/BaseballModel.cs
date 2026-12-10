using System;

namespace GE.MiniGames.Baseball
{
    public enum BaseballStep { Running, Success, Early, Mistimed, Missed }
    // 기존 투구 간격과 속도로 이동하며, 원본 타격존 안에 들어온 공 중심을 판정합니다.
    public sealed class BaseballModel
    {
        private readonly Random random;
        private double spawnTimer, speed;
        public const double UnitsPerPixel = 4, StrikeCenterX = 28 * UnitsPerPixel;
        public const double StrikeHalfWidth = 7 * UnitsPerPixel;
        public const int Goal = 7;
        public double BallX { get; private set; }
        public bool Active { get; private set; }
        public int Hits { get; private set; }
        public double SwingElapsed { get; private set; } = double.PositiveInfinity;
        public double? ContactX { get; private set; }
        public BaseballStep Result { get; private set; }
        public BaseballModel(int? seed = null)
        { random = seed.HasValue ? new Random(seed.Value) : new Random(); PreparePitch(); }
        private void PreparePitch()
        {
            // 타격존 위치를 옮긴 만큼 시작점을 옮겨 투구부터 타격존 중심까지의 시간을 유지합니다.
            BallX = StrikeCenterX + 370; speed = 300 + random.NextDouble() * 350;
            Active = false; spawnTimer = .3 + random.NextDouble() * 1.5;
        }
        // 한 번의 새 Space 입력만 받습니다. 대기 중 휘두르거나 타격존 밖이면 즉시 실패합니다.
        public void Swing()
        {
            if (Result != BaseballStep.Running) return;
            SwingElapsed = 0;
            ContactX = null;
            if (!Active) { Result = BaseballStep.Early; return; }
            if (Math.Abs(BallX - StrikeCenterX) > StrikeHalfWidth) { Result = BaseballStep.Mistimed; return; }
            ContactX = BallX;
            Active = false;
            if (++Hits >= Goal) Result = BaseballStep.Success; else PreparePitch();
        }
        // 투구 대기가 끝난 프레임의 남은 시간도 이동에 반영해 프레임률에 따른 지연을 없앱니다.
        public void Step(double dt)
        {
            if (Result != BaseballStep.Running || dt <= 0) return;
            AdvanceSwing(dt);
            if (!Active)
            {
                spawnTimer -= dt;
                if (spawnTimer > 0) return;
                dt = -spawnTimer; Active = true;
            }
            BallX -= speed * dt;
            if (BallX < 0) Result = BaseballStep.Missed;
        }

        // 타격 결과를 즉시 확정한 뒤에도 마지막 스윙과 타구 연출의 시간만 진행할 수 있습니다.
        internal void AdvanceSwing(double dt) => SwingElapsed += dt;
    }
}
