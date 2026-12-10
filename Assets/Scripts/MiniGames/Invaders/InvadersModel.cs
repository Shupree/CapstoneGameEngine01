using System;
using System.Collections.Generic;
using UnityEngine;

namespace GE.MiniGames.Invaders
{
    public enum InvadersStep { Running, Success, ShotDown, DefenseBreached }

    // 좌상단 원점의 픽셀 좌표입니다. 화면 배율은 View에서만 적용하여 판정과 표시를 일치시킵니다.
    [Serializable]
    public sealed class InvadersRules
    {
        public float playerSpeed = 220f;
        public float playerBulletSpeed = 420f;
        public float enemyBulletSpeed = 180f;
        [Min(1)] public int startingLives = 1;
        public int randomSeed = -1;
        public const float UnitsPerPixel = 6, Width = 600, Height = 450, Left = 0, Right = Width;
        public const float PlayerY = 381, DefenseY = 378;
        // 화면 좌표와 편대 간격은 기존 단위를 쓰고, 스프라이트와 피격 실루엣만 함께 축소합니다.
        public const float ArtScale = .6f, UnitsPerArtPixel = UnitsPerPixel * ArtScale;
        public const float PlayerWidth = 27 * UnitsPerArtPixel, PlayerHeight = 15 * UnitsPerArtPixel, EnemyWidth = 13 * UnitsPerArtPixel, EnemyHeight = 9 * UnitsPerArtPixel;
        public const float BulletWidth = UnitsPerArtPixel, BulletHeight = UnitsPerArtPixel, EnemyBulletHeight = 2 * UnitsPerArtPixel;
        // 최초 발사 유예와 시작 간격입니다. 처치에 따른 실제 간격은 모델에서 계산합니다.
        public const float PlayerInterval = .4f, EnemyGrace = 2.5f, EnemyInterval = .55f, Invulnerability = 1.2f;
        // 방어막 한 조각에는 2×2 원화를 두 번 타일링해, 폭을 맞추면서 기존 6회 피격 내구도를 유지합니다.
        public static readonly Vector2 ShieldPieceSize = new Vector2(4, 2) * UnitsPerArtPixel;
        public const int ShieldPiecesPerShield = 6;
        public const int Goal = 18;
        public InvadersRules Copy()
        {
            var rules = (InvadersRules)MemberwiseClone();
            rules.playerSpeed = Mathf.Clamp(playerSpeed, 1, 600);
            rules.playerBulletSpeed = Mathf.Clamp(playerBulletSpeed, 1, 1200);
            rules.enemyBulletSpeed = Mathf.Clamp(enemyBulletSpeed, 1, 1200);
            rules.startingLives = Mathf.Max(1, startingLives);
            return rules;
        }
    }

    public sealed class Invader
    {
        public int Column { get; internal set; }
        public int Row { get; internal set; }
        public Vector2 Position { get; internal set; }
        internal Vector2 PreviousPosition;
        public bool Alive { get; internal set; } = true;
    }
    public sealed class ShieldPiece
    {
        public Vector2 Position { get; internal set; }
        public bool Alive { get; internal set; } = true;
    }
    public sealed class InvadersBullet
    {
        public Vector2 Position { get; internal set; }
        public bool FromPlayer { get; internal set; }
    }

    // 개별 게임의 시간·편대·탄환·내부 목숨만 담당합니다. 외부 목숨과 씬 전환은 공통 결과 계약에 맡깁니다.
    public sealed class InvadersModel
    {
        private readonly List<Invader> enemies = new List<Invader>();
        private readonly List<ShieldPiece> shields = new List<ShieldPiece>();
        private readonly List<InvadersBullet> bullets = new List<InvadersBullet>();
        private readonly System.Random random;
        private readonly List<Invader> firingCandidates = new List<Invader>(6);
        private double nextPlayerShot, invulnerableUntil;
        private float previousPlayerX;
        public InvadersRules Rules { get; }
        public IReadOnlyList<Invader> Enemies { get; }
        public IReadOnlyList<ShieldPiece> Shields { get; }
        public IReadOnlyList<InvadersBullet> Bullets { get; }
        public float PlayerX { get; private set; } = 300;
        public int Lives { get; private set; }
        public int Kills { get; private set; }
        public int Direction { get; private set; } = 1;
        public float FormationSpeed => 32 + Kills * 2;
        // 편대가 줄어들수록 다음 사격까지의 평균 간격이 0.55초에서 0.70초로 고르게 늘어납니다.
        public float EnemyFireInterval => Mathf.Lerp(InvadersRules.EnemyInterval, .7f, Kills / (InvadersRules.Goal - 1f));
        private double lastFleetShot;
        private double intervalFactor = 1;
        public double Elapsed { get; private set; }
        public bool Invulnerable => Elapsed < invulnerableUntil;
        public int PlayerShots { get; private set; }
        public int EnemyShots { get; private set; }
        public InvadersStep Result { get; private set; }

        public InvadersModel(InvadersRules rules)
        {
            Rules = rules.Copy(); Lives = Rules.startingLives;
            random = Rules.randomSeed < 0 ? new System.Random() : new System.Random(Rules.randomSeed);
            Enemies = enemies.AsReadOnly(); Shields = shields.AsReadOnly(); Bullets = bullets.AsReadOnly();
            // 가운데 줄만 반 칸 옮겨 이동·반사·피격 모두 같은 엇갈린 대형을 참조합니다.
            for (int row = 0; row < 3; row++) for (int column = 0; column < 6; column++)
                enemies.Add(new Invader { Row = row, Column = column, Position = new Vector2((9.5f + column * 14 + (row == 1 ? 7 : 0)) * InvadersRules.UnitsPerPixel,
                    (9.5f + row * 9) * InvadersRules.UnitsPerPixel) });
            // 미리보기의 두 방어막은 동일한 원본 조각을 이어 배치합니다.
            foreach (int center in new[] { 132, 444 })
                for (int column = 0; column < InvadersRules.ShieldPiecesPerShield; column++)
                    shields.Add(new ShieldPiece { Position = new Vector2(
                        center + (column - (InvadersRules.ShieldPiecesPerShield - 1) / 2f) * InvadersRules.ShieldPieceSize.x,
                        306) });
        }

        public InvadersStep Step(float deltaTime, int horizontal = 0, bool firing = false)
        {
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime < 0) throw new ArgumentOutOfRangeException(nameof(deltaTime));
            if (Result != InvadersStep.Running) return Result;
            TryPlayerShot(firing);
            // 긴 프레임도 잘게 나누고 탄환 경로를 검사합니다. 발사 간격은 키 해제와 무관하게 유지됩니다.
            double remaining = deltaTime;
            while (remaining > 0.00000001 && Result == InvadersStep.Running)
            {
                float dt = (float)Math.Min(remaining, 1.0 / 120);
                remaining -= dt; Advance(dt, Mathf.Clamp(horizontal, -1, 1));
                if (Result == InvadersStep.Running) TryPlayerShot(firing);
            }
            return Result;
        }

        private void TryPlayerShot(bool firing)
        {
            if (!firing || Elapsed + .000001 < nextPlayerShot) return;
            SpawnBullet(true, new Vector2(PlayerX, InvadersRules.PlayerY - InvadersRules.PlayerHeight / 2 - InvadersRules.BulletHeight / 2));
            nextPlayerShot = Elapsed + InvadersRules.PlayerInterval; PlayerShots++;
        }

        private void Advance(float dt, int horizontal)
        {
            Elapsed += dt; previousPlayerX = PlayerX;
            PlayerX = Mathf.Clamp(PlayerX + horizontal * Rules.playerSpeed * dt,
                InvadersRules.Left + InvadersRules.PlayerWidth / 2, InvadersRules.Right - InvadersRules.PlayerWidth / 2);
            MoveFormation(dt);
            if (Result != InvadersStep.Running) return;
            CrushShields(); MoveBullets(dt);
            // 추첨 배율은 한 발당 한 번만 정하고, 대기 중 적이 줄면 같은 배율로 남은 편대의 간격을 적용합니다.
            double nextShot = EnemyShots == 0 ? InvadersRules.EnemyGrace : lastFleetShot + EnemyFireInterval * intervalFactor;
            if (Result != InvadersStep.Running || Elapsed + .000001 < nextShot) return;
            var shooter = SelectShooter();
            if (shooter != null)
            {
                SpawnBullet(false, shooter.Position + Vector2.up * (InvadersRules.EnemyHeight / 2 + InvadersRules.EnemyBulletHeight / 2));
                EnemyShots++;
                lastFleetShot = Elapsed;
                intervalFactor = .85 + random.NextDouble() * .30;
            }
        }

        private void MoveFormation(float dt)
        {
            float left = float.PositiveInfinity, right = float.NegativeInfinity;
            foreach (var enemy in enemies)
            {
                enemy.PreviousPosition = enemy.Position;
                if (!enemy.Alive) continue;
                enemy.Position += Vector2.right * (Direction * FormationSpeed * dt);
                left = Mathf.Min(left, enemy.Position.x - InvadersRules.EnemyWidth / 2);
                right = Mathf.Max(right, enemy.Position.x + InvadersRules.EnemyWidth / 2);
            }
            bool bounce = Direction > 0 ? right >= InvadersRules.Right : left <= InvadersRules.Left;
            float correction = Direction > 0 ? InvadersRules.Right - right : InvadersRules.Left - left;
            if (bounce) Direction = -Direction;
            foreach (var enemy in enemies)
            {
                if (!enemy.Alive) continue;
                if (bounce) enemy.Position += new Vector2(correction, 22);
                if (enemy.Position.y + InvadersRules.EnemyHeight / 2 >= InvadersRules.DefenseY)
                    Result = InvadersStep.DefenseBreached;
            }
        }

        private void CrushShields()
        {
            foreach (var piece in shields)
            {
                if (!piece.Alive) continue;
                foreach (var enemy in enemies)
                    if (enemy.Alive && Mathf.Abs(piece.Position.x - enemy.Position.x) <= InvadersRules.EnemyWidth / 2 + InvadersRules.ShieldPieceSize.x / 2 &&
                        Mathf.Abs(piece.Position.y - enemy.Position.y) <= InvadersRules.EnemyHeight / 2 + InvadersRules.ShieldPieceSize.y / 2)
                    { piece.Alive = false; break; }
            }
        }

        // 각 열의 맨 아래 생존 기체만 후보로 만들고, 후보 수를 기준으로 균등 추첨합니다.
        internal Invader SelectShooter()
        {
            firingCandidates.Clear();
            for (int column = 0; column < 6; column++)
            {
                Invader lowest = null;
                foreach (var enemy in enemies)
                    if (enemy.Alive && enemy.Column == column && (lowest == null || enemy.Position.y > lowest.Position.y)) lowest = enemy;
                if (lowest != null)
                    firingCandidates.Add(lowest);
            }
            return firingCandidates.Count == 0 ? null : firingCandidates[random.Next(firingCandidates.Count)];
        }

        internal void SpawnBullet(bool fromPlayer, Vector2 position)
        { bullets.Add(new InvadersBullet { FromPlayer = fromPlayer, Position = position }); }

        private void MoveBullets(float dt)
        {
            for (int i = 0; i < bullets.Count && Result == InvadersStep.Running;)
            {
                var bullet = bullets[i]; var start = bullet.Position;
                var end = start + Vector2.up * ((bullet.FromPlayer ? -Rules.playerBulletSpeed : Rules.enemyBulletSpeed) * dt);
                var bulletSize = new Vector2(InvadersRules.BulletWidth, bullet.FromPlayer ? InvadersRules.BulletHeight : InvadersRules.EnemyBulletHeight);
                float nearest = float.PositiveInfinity; ShieldPiece shieldHit = null; Invader enemyHit = null; bool playerHit = false;
                foreach (var piece in shields)
                {
                    if (!piece.Alive) continue;
                    float t = HitTime(start, end, piece.Position, piece.Position, InvadersRules.ShieldPieceSize, bulletSize);
                    if (t < nearest) { nearest = t; shieldHit = piece; }
                }
                if (bullet.FromPlayer)
                {
                    foreach (var enemy in enemies)
                    {
                        if (!enemy.Alive) continue;
                        float t = HitSilhouette(EnemyBands, start, end, enemy.PreviousPosition, enemy.Position, new Vector2(InvadersRules.EnemyWidth, InvadersRules.EnemyHeight), bulletSize);
                        if (t < nearest) { nearest = t; enemyHit = enemy; shieldHit = null; }
                    }
                }
                else
                {
                    float t = HitSilhouette(PlayerBands, start, end, new Vector2(previousPlayerX, InvadersRules.PlayerY),
                        new Vector2(PlayerX, InvadersRules.PlayerY), new Vector2(InvadersRules.PlayerWidth, InvadersRules.PlayerHeight), bulletSize);
                    if (t < nearest) { nearest = t; playerHit = true; shieldHit = null; }
                }
                if (!float.IsPositiveInfinity(nearest))
                {
                    bullets.RemoveAt(i);
                    if (shieldHit != null) shieldHit.Alive = false;
                    else if (enemyHit != null) { enemyHit.Alive = false; Kills++; if (Kills == InvadersRules.Goal) Result = InvadersStep.Success; }
                    else if (playerHit && !Invulnerable)
                    {
                        Lives--; invulnerableUntil = Elapsed + InvadersRules.Invulnerability;
                        if (Lives == 0) Result = InvadersStep.ShotDown;
                    }
                    continue;
                }
                bullet.Position = end;
                if (end.y < -InvadersRules.BulletHeight || end.y > InvadersRules.Height + InvadersRules.BulletHeight) bullets.RemoveAt(i);
                else i++;
            }
        }

        // Rect는 원본 그림의 좌상단 기준 불투명 픽셀 띠입니다. 날개 밑이나 그림자만 스친 탄환은 통과합니다.
        private static readonly Rect[] EnemyBands = {
            new Rect(6,0,1,2), new Rect(3,2,7,1), new Rect(4,3,5,1), new Rect(5,4,3,1),
            new Rect(1,5,11,1), new Rect(0,6,13,1), new Rect(5,7,3,1), new Rect(6,8,1,1)
        };
        private static readonly Rect[] PlayerBands = {
            new Rect(13,0,1,1), new Rect(12,1,3,3), new Rect(4,2,5,1), new Rect(18,2,5,1),
            new Rect(2,3,9,1), new Rect(17,3,8,1), new Rect(1,4,25,1), new Rect(0,5,27,1),
            new Rect(0,6,3,1), new Rect(9,6,9,1), new Rect(24,6,3,1), new Rect(0,7,1,1),
            new Rect(10,7,7,1), new Rect(26,7,1,1), new Rect(11,8,5,2), new Rect(12,10,3,5)
        };

        private static float HitSilhouette(Rect[] bands, Vector2 start, Vector2 end, Vector2 previous,
            Vector2 center, Vector2 size, Vector2 bulletSize)
        {
            if (float.IsPositiveInfinity(HitTime(start, end, previous, center, size, bulletSize)))
                return float.PositiveInfinity;
            float nearest = float.PositiveInfinity;
            foreach (var band in bands)
            {
                var offset = band.center * InvadersRules.UnitsPerArtPixel - size * .5f;
                nearest = Mathf.Min(nearest, HitTime(start, end, previous + offset, center + offset,
                    band.size * InvadersRules.UnitsPerArtPixel, bulletSize));
            }
            return nearest;
        }

        // 상대 이동 선분과 확장 사각형으로 최초 접촉 시점을 구합니다. 한 발은 가장 가까운 대상 하나만 파괴합니다.
        private static float HitTime(Vector2 start, Vector2 end, Vector2 oldTarget, Vector2 target, Vector2 size, Vector2 bulletSize)
        {
            Vector2 from = start - oldTarget, delta = (end - target) - from;
            Vector2 half = (size + bulletSize) / 2;
            float enter = 0, leave = 1;
            for (int axis = 0; axis < 2; axis++)
            {
                if (Mathf.Abs(delta[axis]) < .000001f) { if (Mathf.Abs(from[axis]) > half[axis]) return float.PositiveInfinity; continue; }
                float a = (-half[axis] - from[axis]) / delta[axis], b = (half[axis] - from[axis]) / delta[axis];
                enter = Mathf.Max(enter, Mathf.Min(a, b)); leave = Mathf.Min(leave, Mathf.Max(a, b));
                if (enter > leave) return float.PositiveInfinity;
            }
            return enter;
        }
    }
}
