using System;
using System.Collections.Generic;

namespace GE.MiniGames.Tomato
{
    public enum TomatoStep { Running, Success, RockCaught, Missed }
    public sealed class FallingItem
    {
        public double X { get; internal set; }
        public double Y { get; internal set; }
        public double Speed { get; internal set; }
        public bool Rock { get; internal set; }
    }
    // 기존 이동 단위를 유지하고 원본 픽셀 치수를 같은 비율로 환산합니다.
    public sealed class TomatoModel
    {
        // 돌은 집계하지 않고 토마토 18개를 받은 즉시 성공합니다.
        public const int Goal = 18;
        public const double UnitsPerPixel = 4, FieldWidth = 400;
        public const double BasketWidth = 24 * UnitsPerPixel, BasketHeight = 16 * UnitsPerPixel;
        public const double BasketTop = 56 * UnitsPerPixel, MouthDepth = 3 * UnitsPerPixel;
        // 바구니 원화의 마지막 행이 그림자입니다. 낙하물 그림자와 착지 판정이 같은 밑면을 사용합니다.
        public const double GroundY = BasketTop + BasketHeight;
        public const double ItemHalfSize = 3.5 * UnitsPerPixel;
        private const double SpawnY = -20, CatchDistance = BasketTop - ItemHalfSize - SpawnY;
        private readonly Random random;
        private readonly List<FallingItem> items = new List<FallingItem>();
        private double accumulator, spawnTimer = 1;
        private int tomatoStreak, rockStreak;
        public IReadOnlyList<FallingItem> Items { get; }
        public double BasketX { get; private set; } = (FieldWidth - BasketWidth) / 2;
        public int Catches { get; private set; }
        // 한 프레임에 여러 물리 틱을 처리해도 바닥에 닿은 돌의 착지 신호를 유지합니다.
        public bool RockLanded { get; private set; }
        public TomatoStep Result { get; private set; }
        public TomatoModel(int? seed = null)
        { random = seed.HasValue ? new Random(seed.Value) : new Random(); Items = items.AsReadOnly(); }
        private void Spawn()
        {
            // 평소 돌 확률은 35%이며 토마토 3연속 뒤에는 돌, 돌 4연속 뒤에는 토마토로 전환합니다.
            // 잡은 횟수가 아닌 생성 순서를 세고, 새 모델로 재시도하면 연속 횟수도 초기화됩니다.
            bool rock = random.NextDouble() < .35;
            if (tomatoStreak >= 3) rock = true;
            else if (rockStreak >= 4) rock = false;
            tomatoStreak = rock ? 0 : tomatoStreak + 1;
            rockStreak = rock ? rockStreak + 1 : 0;
            double speed = 180 + random.NextDouble() * 220;
            items.Add(new FallingItem { X = 20 + random.NextDouble() * 360, Y = SpawnY, Speed = speed, Rock = rock });
            // 원본의 도착 시간 간격 보정: 다음 아이템이 최고 속도여도 약 1.1초 여유를 확보합니다.
            spawnTimer += CatchDistance / speed - CatchDistance / 400 + 1.1;
        }
        public void Step(double dt, int horizontal)
        {
            RockLanded = false;
            if (Result != TomatoStep.Running || dt <= 0) return;
            accumulator += dt; const double step = 1.0 / 120;
            // 작은 간격으로 이동·충돌을 함께 처리해 프레임이 느려도 바구니를 관통하지 않습니다.
            while (accumulator + 1e-10 >= step && Result == TomatoStep.Running)
            {
                accumulator -= step;
                BasketX = Math.Max(0, Math.Min(FieldWidth - BasketWidth, BasketX + Math.Sign(horizontal) * 450 * step));
                spawnTimer -= step; if (spawnTimer <= 1e-10) Spawn();
                for (int i = items.Count - 1; i >= 0; i--)
                {
                    var item = items[i]; item.Y += item.Speed * step;
                    double bottom = item.Y + ItemHalfSize;
                    // 그림자 밑면에 닿은 순간 바구니 판정보다 착지를 먼저 확정합니다.
                    if (bottom >= GroundY)
                    {
                        items.RemoveAt(i);
                        if (!item.Rock) { Result = TomatoStep.Missed; break; }
                        RockLanded = true;
                        continue;
                    }
                    // 아이템 중심이 바구니 입구 너비 안에 있고 그림의 위아래 범위가 입구에 닿으면 받습니다.
                    if (bottom >= BasketTop && item.Y - ItemHalfSize < BasketTop + MouthDepth
                        && item.X >= BasketX && item.X <= BasketX + BasketWidth)
                    {
                        items.RemoveAt(i);
                        if (item.Rock) Result = TomatoStep.RockCaught;
                        else if (++Catches >= Goal) Result = TomatoStep.Success;
                        if (Result != TomatoStep.Running) break;
                    }
                }
            }
        }
    }
}
