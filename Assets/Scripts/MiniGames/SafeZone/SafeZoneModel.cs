using System;
using System.Collections.Generic;
using UnityEngine;

namespace GE.MiniGames.SafeZone
{
    public enum SafeZoneStep { Running, Success, Hit }
    public sealed class ZoneAttack
    {
        public Rect Bounds { get; internal set; }
        public bool Striking { get; internal set; }
        internal double Timer = 1;
    }

    // 원본의 400×300 좌상단 좌표계와 축별 이동 속도를 사용합니다. 작은 고정 간격으로 충돌 누락을 막습니다.
    public sealed class SafeZoneModel
    {
        private readonly System.Random random;
        private readonly List<ZoneAttack> attacks = new List<ZoneAttack>();
        private double accumulator, spawnTimer = .5;
        private bool waveInProgress;
        public const int Goal = 18;
        public int Dodged { get; private set; }
        public IReadOnlyList<ZoneAttack> Attacks { get; }
        public Vector2 Player { get; private set; } = new Vector2(200, 150);
        public SafeZoneStep Result { get; private set; }
        public SafeZoneModel(int? seed = null)
        { random = seed.HasValue ? new System.Random(seed.Value) : new System.Random(); Attacks = attacks.AsReadOnly(); }

        // 고정 중앙 통로 대신 50% 단일 띠 / 50% 두 띠를 생성합니다. 두 띠는 평행 또는 교차할 수 있습니다.
        // 최소 한 띠가 현재 위치를 덮고, 경고 1초 안에 갈 수 있는 안전 위치가 있는 배치만 채택합니다.
        private void SpawnAttack()
        {
            if (attacks.Count != 0) return;
            int count = random.Next(2) + 1;
            bool found = false;
            for (int attempt = 0; attempt < 32 && !found; attempt++)
            {
                attacks.Clear();
                for (int i = 0; i < count; i++)
                {
                    bool horizontal = random.Next(2) == 0;
                    float extent = horizontal ? 300 : 400;
                    float width = 96 + (float)random.NextDouble() * 36;
                    float center = i == 0 ? (horizontal ? Player.y : Player.x) + (float)random.NextDouble() * 36 - 18
                        : (float)random.NextDouble() * extent;
                    float low = Mathf.Clamp(center - width / 2, 0, extent - width);
                    attacks.Add(new ZoneAttack { Bounds = horizontal ? new Rect(0, low, 400, width) : new Rect(low, 0, width, 300) });
                }
                // 평행한 두 띠가 겹쳐 한 덩어리처럼 보이는 배치는 다시 뽑습니다. 십자 교차는 허용합니다.
                bool merged = count == 2 && (attacks[0].Bounds.width == 400) == (attacks[1].Bounds.width == 400)
                    && attacks[0].Bounds.Overlaps(attacks[1].Bounds);
                found = !merged && HasReachableEscape();
            }
            if (!found)
            {
                // 모서리 등 재추첨이 막힌 경우에도 공격 수는 유지하며 한쪽으로 빠져나갈 공간을 보장합니다.
                attacks.Clear();
                float low = Mathf.Clamp(Player.x - 40, 0, 320);
                attacks.Add(new ZoneAttack { Bounds = new Rect(low, 0, 80, 300) });
                if (count == 2) attacks.Add(new ZoneAttack { Bounds = new Rect(Player.x < 200 ? 340 : 0, 0, 60, 300) });
            }
            waveInProgress = true;
        }

        // 축별 속도 180에서 0.2초 반응 뒤 126px 이동까지 허용하고, 몸 바깥에 4px 여유를 둡니다.
        // 경고 동안 모든 띠가 무해하므로 도착점이 안전하면 이동 중 공격을 가로질러도 됩니다.
        private bool HasReachableEscape()
        {
            for (int y = 10; y <= 290; y += 10) for (int x = 10; x <= 390; x += 10)
            {
                if (Mathf.Max(Mathf.Abs(x - Player.x), Mathf.Abs(y - Player.y)) > 126) continue;
                var body = new Rect(x - 14, y - 14, 28, 28);
                bool safe = true;
                foreach (var attack in attacks) if (attack.Bounds.Overlaps(body)) { safe = false; break; }
                if (safe) return true;
            }
            return false;
        }

        // 한 번 생성한 공격을 한 묶음으로 집계합니다. 한 줄기·두 줄기 모두 타격 종료까지 살아남아야 1회입니다.
        public void Step(double dt, int horizontal, int vertical)
        {
            if (Result != SafeZoneStep.Running || dt <= 0) return;
            accumulator += dt;
            const double step = 1.0 / 120;
            while (accumulator + 1e-10 >= step && Result == SafeZoneStep.Running)
            {
                accumulator -= step;
                Player = new Vector2(Mathf.Clamp(Player.x + Math.Sign(horizontal) * 180 * (float)step, 10, 390),
                    Mathf.Clamp(Player.y + Math.Sign(vertical) * 180 * (float)step, 10, 290));
                spawnTimer -= step;
                if (spawnTimer <= 1e-10)
                { SpawnAttack(); spawnTimer += 1.5; } // 경고 1초·타격 0.2초 뒤 정비 시간 0.3초를 확보합니다.
                var body = new Rect(Player.x - 10, Player.y - 10, 20, 20);
                for (int i = attacks.Count - 1; i >= 0; i--)
                {
                    var attack = attacks[i]; attack.Timer -= step;
                    if (attack.Timer <= 1e-10)
                    {
                        if (attack.Striking) { attacks.RemoveAt(i); continue; }
                        attack.Striking = true; attack.Timer += .2;
                    }
                    if (attack.Striking && attack.Bounds.Overlaps(body)) Result = SafeZoneStep.Hit;
                }
                if (waveInProgress && attacks.Count == 0 && Result == SafeZoneStep.Running)
                {
                    waveInProgress = false;
                    if (++Dodged >= Goal) Result = SafeZoneStep.Success;
                }
            }
        }
    }
}
