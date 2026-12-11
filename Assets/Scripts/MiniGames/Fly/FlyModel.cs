using System;
using System.Collections.Generic;
using UnityEngine;

namespace GE.MiniGames.Fly
{
    // 입력 수락과 실제 판정을 구분해 점수와 효과음을 타격 프레임에만 전달합니다.
    public enum FlyImpact { None, Hit, Miss }

    // 퇴장과 구분해 명중한 파리만 시체와 유령 연출에 기록합니다.
    public readonly struct FlyCatch
    {
        public readonly Vector2 Position;
        public readonly double Time;

        internal FlyCatch(Vector2 position, double time) { Position = position; Time = time; }
    }

    // 파리마다 비행 목표, 착지·경계 시간, 퇴장 주기를 따로 관리합니다.
    public sealed class FlyInsect
    {
        public Vector2 Position { get; internal set; }
        public bool Sitting { get; internal set; }
        public bool Leaving { get; internal set; }
        public double SpawnedAt { get; }
        internal double NextExit;
        internal Vector2 Target;
        internal float ChangeTimer, SitTimer, ScareTimer;

        internal FlyInsect(Vector2 position, double now)
        {
            Position = position;
            SpawnedAt = now;
            NextExit = now + FlyModel.ExitInterval;
        }
    }

    // HTML과 같은 400×300 좌상단 좌표계입니다. 입력·결과 통지는 공통 컨트롤러에 맡깁니다.
    public sealed class FlyModel
    {
        private readonly System.Random random;
        private readonly List<FlyCatch> catches = new List<FlyCatch>(Goal);
        internal const double ExitInterval = 8;
        private const double SpawnInterval = 5;
        private readonly List<FlyInsect> flies = new List<FlyInsect>();
        private double nextSpawn = SpawnInterval, guaranteedSpawn = double.PositiveInfinity;
        private double impactAt = double.PositiveInfinity, releaseAt;
        public FlyImpact Impact { get; private set; }
        public IReadOnlyList<FlyInsect> Flies { get; }
        public Vector2 Swatter { get; private set; } = new Vector2(200, 150);
        public const int Goal = 5;
        public const float UnitsPerPixel = 4;
        public const float ArtScale = .7f;
        private const float SwatterSpeed = 80f * UnitsPerPixel;
        // 일반 비행은 화면 기준 초당 160픽셀로 설정하고 퇴장 비행은 별도로 유지합니다.
        private const float FlightSpeed = 160f * UnitsPerPixel;
        // 32×41 원화의 좌상단 기준으로 그림자와 판정이 같은 그물 중심을 사용합니다.
        internal static readonly Vector2 HeadInSprite = new Vector2(11.5f, 12f);
        // 17_player_shadow의 위쪽 24행에서 양 끝 불투명 픽셀을 포함한 범위입니다.
        // 그물코 안쪽은 채우고 기울어진 외곽 밖과 24행부터 이어지는 손잡이는 제외합니다.
        private static readonly (int left, int right)[] NetRows =
        {
            (12,12), (10,13), (9,13), (7,14), (6,15), (4,15), (3,16), (1,17),
            (0,17), (0,18), (1,19), (1,19), (2,20), (3,21), (3,21), (4,22),
            (5,22), (5,21), (6,21), (7,20), (7,20), (8,19), (9,19), (9,20)
        };
        public const float WindupSeconds = .03f, RecoverySeconds = .5f;
        // 모델에서 아래는 +Y입니다. 왼쪽 아래 그림자와 내려찍는 판정에 같은 오프셋을 씁니다.
        private static readonly Vector2 DropOffset = new Vector2(-2, 4) * (ArtScale * UnitsPerPixel);
        public Vector2 StrikeCenter => Swatter + DropOffset;
        // 선딜 동안 조준점은 고정하고 파리채만 그림자까지 내려갑니다. 착지 후 0.5초는 그대로 유지합니다.
        public bool IsWindingUp => !double.IsPositiveInfinity(impactAt);
        public bool IsPressed => !IsWindingUp && releaseAt - Elapsed > 1e-7;
        public Vector2 HeadCenter => IsWindingUp
            ? Vector2.Lerp(Swatter, StrikeCenter, 1f - (float)(impactAt - Elapsed) / WindupSeconds)
            : IsPressed ? StrikeCenter : Swatter;
        public int Hits => catches.Count;
        public bool Success => Hits >= Goal;
        public IReadOnlyList<FlyCatch> Catches { get; }
        public double Elapsed { get; private set; }
        public FlyModel(int? seed = null)
        {
            random = seed.HasValue ? new System.Random(seed.Value) : new System.Random();
            Catches = catches.AsReadOnly();
            Flies = flies.AsReadOnly();
            Spawn();
        }

        private float Range(float low, float high) => low + (float)random.NextDouble() * (high - low);

        // 첫 파리는 기존처럼 화면 안에서 시작하고 이후에는 가장자리에서 안으로 날아옵니다.
        private void Spawn()
        {
            Vector2 position = new Vector2(Range(40, 360), Range(40, 260));
            if (Elapsed > 0)
            {
                switch (random.Next(4))
                {
                    case 0: position.x = 0; break;
                    case 1: position.x = 400; break;
                    case 2: position.y = 0; break;
                    default: position.y = 300; break;
                }
            }
            var insect = new FlyInsect(position, Elapsed);
            NewTarget(insect);
            flies.Add(insect);
            guaranteedSpawn = double.PositiveInfinity;
        }

        private void NewTarget(FlyInsect insect)
        {
            insect.Target = new Vector2(Range(20, 380), Range(20, 280));
            insect.ChangeTimer = Range(.2f, .5f);
        }

        // 마지막 한 마리를 잡거나 놓친 순간에만 확정 등장 시간을 한 번 예약합니다.
        private void Remove(int index)
        {
            flies.RemoveAt(index);
            if (flies.Count == 0 && !Success) guaranteedSpawn = Elapsed + Range(1, 3);
        }

        // 파리 중심을 원화 좌표로 되돌리므로 표시 배율을 바꿔도 그물 모양을 그대로 따릅니다.
        internal static bool InsideNet(Vector2 offset)
        {
            Vector2 pixel = HeadInSprite + offset / (ArtScale * UnitsPerPixel);
            int row = Mathf.FloorToInt(pixel.y);
            if (row < 0 || row >= NetRows.Length) return false;
            var span = NetRows[row];
            return pixel.x >= span.left && pixel.x < span.right + 1;
        }

        // 반환값은 입력 수락 여부입니다. 실제 명중 여부는 선딜이 끝난 Step에서 결정합니다.
        public bool Swing()
        {
            if (Success || IsWindingUp || IsPressed) return false;
            impactAt = Elapsed + WindupSeconds;
            releaseAt = impactAt + RecoverySeconds;
            return true;
        }

        private bool ResolveImpact()
        {
            // 겹쳐 있어도 한 번에 그림자 중심에 가장 가까운 한 마리만 잡습니다.
            int closest = -1;
            float best = float.PositiveInfinity;
            for (int i = 0; i < flies.Count; i++)
            {
                Vector2 offset = flies[i].Position - StrikeCenter;
                float distance = offset.sqrMagnitude;
                if (distance >= best || !InsideNet(offset)) continue;
                closest = i;
                best = distance;
            }
            if (closest < 0) return false;
            catches.Add(new FlyCatch(flies[closest].Position, Elapsed));
            Remove(closest);
            if (Success) flies.Clear();
            return true;
        }

        // 긴 프레임도 나눠 처리해 5초 등장과 개체별 8초 퇴장 판정을 빠뜨리지 않습니다.
        // 여러 마리가 동시에 날아올라도 컨트롤러에는 한 번만 소리를 요청합니다.
        public bool Step(float dt, int horizontal, int vertical)
        {
            Impact = FlyImpact.None;
            if (Success || dt <= 0) return false;
            // 입력을 먼저 정규화해 대각선도 100×75 화면에서 초당 80픽셀로 이동합니다.
            Vector2 velocity = new Vector2(horizontal, vertical).normalized * SwatterSpeed;
            bool tookOff = false;
            double end = Elapsed + dt;
            while (Elapsed < end)
            {
                double next = Math.Min(Math.Min(end, Elapsed + 1d / 30), guaranteedSpawn);
                // 긴 프레임에서도 착지 시점까지만 파리를 먼저 움직여 그 순간의 위치로 판정합니다.
                next = Math.Min(next, impactAt);
                if (end - next < 1e-7) next = end;
                float delta = (float)(next - Elapsed);
                // 후딜레이가 끝나는 프레임은 풀린 시간만 파리채 이동에 씁니다.
                float moveTime = (float)Math.Max(0, next - Math.Max(Elapsed, releaseAt));
                Elapsed = next;
                if (moveTime > 0)
                    Swatter = new Vector2(Mathf.Clamp(Swatter.x + velocity.x * moveTime, 20, 380),
                        Mathf.Clamp(Swatter.y + velocity.y * moveTime, 20, 280));

                for (int i = flies.Count - 1; i >= 0; i--)
                {
                    var insect = flies[i];
                    tookOff |= Move(insect, delta);
                    if (insect.Leaving)
                    {
                        if (insect.Position == insect.Target) Remove(i);
                        continue;
                    }
                    if (Elapsed + 1e-6 < insect.NextExit) continue;
                    insect.NextExit += ExitInterval;
                    if (random.NextDouble() < .7)
                    {
                        tookOff |= insect.Sitting;
                        BeginExit(insect);
                    }
                }

                if (Elapsed + 1e-7 >= impactAt)
                {
                    impactAt = double.PositiveInfinity;
                    Impact = ResolveImpact() ? FlyImpact.Hit : FlyImpact.Miss;
                    if (Success) break;
                }

                // 빈 화면에서는 정기 추첨으로 대기 시간이 짧아지거나 두 마리가 동시에 생기지 않습니다.
                if (Elapsed + 1e-6 >= nextSpawn)
                {
                    nextSpawn += SpawnInterval;
                    if (flies.Count > 0 && random.NextDouble() < .3) Spawn();
                }
                if (Elapsed >= guaranteedSpawn) Spawn();
            }
            return tookOff;
        }

        // 가장 가까운 화면 끝을 지나 몸 전체가 사라질 때까지는 내려찍을 수 있습니다.
        private static void BeginExit(FlyInsect insect)
        {
            insect.Leaving = true;
            insect.Sitting = false;
            Vector2 p = insect.Position;
            if (Mathf.Min(p.x, 400 - p.x) < Mathf.Min(p.y, 300 - p.y))
                p.x = p.x < 200 ? -16 : 416;
            else
                p.y = p.y < 150 ? -16 : 316;
            insect.Target = p;
        }

        // 가까이 접근하면 자리를 옮기는 기존 행동은 화면 밖으로 나가는 확률 판정과 별개입니다.
        private bool Move(FlyInsect insect, float dt)
        {
            if (insect.Leaving)
            {
                insect.Position = Vector2.MoveTowards(insect.Position, insect.Target, 800 * dt);
                return false;
            }
            if (insect.Sitting)
            {
                insect.SitTimer -= dt;
                insect.ScareTimer = Vector2.Distance(insect.Position, HeadCenter) < 55 ? insect.ScareTimer + dt : 0;
                // 파리채가 0.2초 연속 근접하면 남은 정지 시간과 관계없이 날아오릅니다.
                if (insect.SitTimer > 0 && insect.ScareTimer + 1e-7f < .2f) return false;
                insect.Sitting = false;
                NewTarget(insect);
                return true;
            }
            insect.ChangeTimer -= dt;
            if (insect.ChangeTimer <= 0)
            {
                if (random.NextDouble() < .45)
                {
                    insect.Sitting = true;
                    // 개체별로 앉을 때마다 대기 시간을 새로 뽑습니다.
                    insect.SitTimer = Range(.3f, .8f);
                    insect.ScareTimer = 0;
                    return false;
                }
                NewTarget(insect);
            }
            insect.Position = Vector2.MoveTowards(insect.Position, insect.Target, FlightSpeed * dt);
            if (Vector2.Distance(insect.Position, insect.Target) <= 5) insect.ChangeTimer = 0;
            return false;
        }

        // 정지 중에는 멈추고, 최종 성공 뒤에는 파리채 복귀와 유령 연출을 마무리합니다.
        internal void AdvanceAnimation(float dt) => Elapsed += dt;
    }
}
