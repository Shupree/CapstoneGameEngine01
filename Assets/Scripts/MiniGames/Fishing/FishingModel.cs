using System;

namespace GE.MiniGames.Fishing
{
    public enum FishingStep { Running, Success, Timeout }
    // 포획 판정은 물고기 중심과 높이 70px 영역의 중심 차이로 계산합니다.
    public sealed class FishingModel
    {
        public const double CaptureHalfHeight = 35;
        private readonly Random random;
        private double accumulator, moveTimer, target = 150, speed;
        private int outsideTicks; // 포획 영역 밖에 머문 시간만 차감합니다.
        private int elapsedTicks;
        private double captureVelocity;
        public double CaptureY { get; private set; } = 150;
        public double FishY { get; private set; } = 150;
        public double Progress { get; private set; }
        public double TimeLeft => Math.Max(0, 10 - outsideTicks / 120.0);
        public bool Captured => Math.Abs(FishY - CaptureY) <= CaptureHalfHeight;
        // 찌와 물결도 모델 시간에 맞춰 정지와 재시도에 함께 반응합니다.
        public double Elapsed => elapsedTicks / 120.0;
        public FishingStep Result { get; private set; }
        public FishingModel(int? seed = null) { random = seed.HasValue ? new Random(seed.Value) : new Random(); }
        // Space의 새 눌림마다 위쪽 충격을 한 번 더합니다. 연타해도 최대 상승 속도는 제한합니다.
        public void Push()
        {
            if (Result == FishingStep.Running) captureVelocity = Math.Max(-240, captureVelocity - 280);
        }

        // 120Hz로 중력·이동·획득량을 계산합니다. 입력 충격은 프레임당 반복하지 않고 Push에서만 받습니다.
        public void Step(double dt)
        {
            if (Result != FishingStep.Running || dt <= 0) return;
            accumulator += dt; const double step = 1.0 / 120;
            while (accumulator + 1e-10 >= step && Result == FishingStep.Running)
            {
                accumulator -= step;
                elapsedTicks++;
                // 아래쪽이 양수이며 키 유지 여부와 관계없이 중력은 항상 작용합니다.
                captureVelocity = Math.Min(200, captureVelocity + 480 * step);
                CaptureY = Math.Max(CaptureHalfHeight, Math.Min(300 - CaptureHalfHeight, CaptureY + captureVelocity * step));
                // 경계에 닿은 관성은 제거하여 반대 조작을 했을 때 즉시 영역 안으로 움직일 수 있게 합니다.
                if ((CaptureY <= CaptureHalfHeight && captureVelocity < 0) ||
                    (CaptureY >= 300 - CaptureHalfHeight && captureVelocity > 0)) captureVelocity = 0;
                moveTimer -= step;
                if (moveTimer <= 1e-10)
                { target = 20 + random.NextDouble() * 260; speed = 80 + random.NextDouble() * 250; moveTimer = .4 + random.NextDouble() * .9; }
                FishY += Math.Sign(target - FishY) * Math.Min(speed * step, Math.Abs(target - FishY));
                if (!Captured) outsideTicks++;
                Progress = Math.Max(0, Math.Min(100, Progress + (Captured ? 25 : -10) * step));
                // 제한 시간과 포획 완료가 겹치면 원본처럼 포획 성공을 우선합니다.
                if (Progress >= 100 - 1e-9) { Progress = 100; Result = FishingStep.Success; }
                else if (outsideTicks >= 1200) Result = FishingStep.Timeout;
            }
        }
    }
}
