using System;
using System.Collections.Generic;
using UnityEngine;

namespace GE.MiniGames.Fly
{
    // 새 파리가 생성되기 전에 잡힌 파리의 접점과 시간을 기록합니다.
    public readonly struct FlyCatch
    {
        public readonly Vector2 Position;
        public readonly double Time;

        internal FlyCatch(Vector2 position, double time) { Position = position; Time = time; }
    }

    // HTML과 같은 400×300 좌상단 좌표계입니다. 입력·결과 통지는 공통 컨트롤러에 맡깁니다.
    public sealed class FlyModel
    {
        private readonly System.Random random;
        private readonly List<FlyCatch> catches = new List<FlyCatch>(Goal);
        private Vector2 target;
        private float changeTimer, sitTimer, scareTimer;
        private double releaseAt;
        public Vector2 Position { get; private set; }
        public Vector2 Swatter { get; private set; } = new Vector2(200, 150);
        public bool Sitting { get; private set; }
        public const int Goal = 5;
        public const float UnitsPerPixel = 4;
        // 파리채 머리와 타격 반경은 같은 원화 배율로 줄입니다.
        public const float ArtScale = .7f, HitRadius = 25 * ArtScale;
        // 모델의 Y축은 아래가 양수입니다. 그림자와 실제 타격점이 같은 원화 오프셋을 사용합니다.
        public const float RecoverySeconds = .5f;
        private static readonly Vector2 DropOffset = new Vector2(2, 4) * (ArtScale * UnitsPerPixel);
        public Vector2 StrikeCenter => Swatter + DropOffset;
        // 50Hz에서 0.02초를 25회 더할 때 생기는 float 오차로 고정이 한 프레임 늘어나지 않게 합니다.
        public bool IsPressed => releaseAt - Elapsed > 1e-7;
        public Vector2 HeadCenter => IsPressed ? StrikeCenter : Swatter;
        public int Hits => catches.Count;
        public bool Success => Hits >= Goal;
        public IReadOnlyList<FlyCatch> Catches { get; }
        public double Elapsed { get; private set; }
        public FlyModel(int? seed = null)
        {
            random = seed.HasValue ? new System.Random(seed.Value) : new System.Random();
            Catches = catches.AsReadOnly();
            ResetFly();
        }
        private float Range(float low, float high) => low + (float)random.NextDouble() * (high - low);
        private void ResetFly()
        { Position = new Vector2(Range(40, 360), Range(40, 260)); Sitting = false; scareTimer = sitTimer = 0; NewTarget(); }
        private void NewTarget()
        { target = new Vector2(Range(20, 380), Range(20, 280)); changeTimer = Range(.2f, .5f); }

        // 명중 여부와 무관하게 그림자 자리에 고정합니다. 내려찍는 순간에만 한 번 판정합니다.
        public bool Swing()
        {
            if (Success || IsPressed) return false;
            releaseAt = Elapsed + RecoverySeconds;
            if (Vector2.Distance(Position, StrikeCenter) >= HitRadius) return false;
            catches.Add(new FlyCatch(Position, Elapsed));
            if (!Success) ResetFly();
            return true;
        }

        // 대각 이동도 HTML처럼 축별 450px/s로 처리합니다. 파리는 목표를 넘겨 진동하지 않게 보정합니다.
        public void Step(float dt, int horizontal, int vertical)
        {
            if (Success || dt <= 0) return;
            AdvanceAnimation(dt);
            // 후딜레이가 끝나는 프레임은 풀린 시간만 이동에 쓰고 파리 AI는 전체 시간만큼 진행합니다.
            float moveTime = (float)Math.Min(dt, Math.Max(0, Elapsed - releaseAt));
            if (moveTime > 0)
            {
                Swatter = new Vector2(Mathf.Clamp(Swatter.x + Math.Sign(horizontal) * 450 * moveTime, 20, 380),
                    Mathf.Clamp(Swatter.y + Math.Sign(vertical) * 450 * moveTime, 20, 280));
            }
            if (!Sitting)
            {
                changeTimer -= dt;
                if (changeTimer <= 0)
                {
                    if (random.NextDouble() < .45) { Sitting = true; sitTimer = .8f; scareTimer = 0; }
                    else NewTarget();
                }
                Position = Vector2.MoveTowards(Position, target, 510 * dt);
                if (Vector2.Distance(Position, target) <= 5 && changeTimer > 0) changeTimer = 0;
            }
            else
            {
                sitTimer -= dt;
                scareTimer = Vector2.Distance(Position, HeadCenter) < 55 ? scareTimer + dt : 0;
                if (sitTimer <= 0 || scareTimer >= .3f) { Sitting = false; NewTarget(); }
            }
        }

        // 정지 중에는 멈추고, 최종 성공 뒤에는 파리채 복귀와 유령 연출을 마무리합니다.
        internal void AdvanceAnimation(float dt) => Elapsed += dt;
    }
}
