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
        internal double Timer = .8;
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

        // 통로를 120px로 넓히고 중심 이동을 최대 80px로 줄입니다. 몸 반경을 포함해
        // 최대 30px(0.17초) 이동하면 피할 수 있어 경고 0.8초 동안 충분히 반응할 수 있습니다.
        // 이전 타격이 끝난 뒤 생성하여 안전 통로로 가는 길이 다른 공격에 막히지 않게 합니다.
        private void SpawnAttack()
        {
            if (attacks.Count != 0) return;
            bool horizontal = random.NextDouble() > .5;
            float extent = horizontal ? 300 : 400;
            float origin = horizontal ? Player.y : Player.x;
            float center = Mathf.Clamp(origin + (float)(random.NextDouble() * 160 - 80), 60, extent - 60);
            float low = center - 60, high = center + 60;
            attacks.Add(new ZoneAttack { Bounds = horizontal ? new Rect(0, 0, 400, low) : new Rect(0, 0, low, 300) });
            attacks.Add(new ZoneAttack { Bounds = horizontal ? new Rect(0, high, 400, extent-high) : new Rect(high, 0, extent-high, 300) });
            waveInProgress = true;
        }

        // 두 공격 영역을 한 묶음으로 집계합니다. 타격 종료까지 살아남아야 회피 1회이며 경고 중에는 피해가 없습니다.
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
                { SpawnAttack(); spawnTimer += 1.4; } // 경고 0.8초·타격 0.2초 뒤 정비 시간 0.4초를 확보합니다.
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
