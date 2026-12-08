using System;
using System.Collections.Generic;
using UnityEngine;

namespace GE.MiniGames.Dino
{
    // 상태 전환은 공통 컨트롤러, 논리 좌표와 충돌은 이 모델이 담당합니다. 입력 예약이나 별도 타이머는 없습니다.
    public sealed class DinoModel : IDisposable
    {
        public DinoRules Rules { get; }
        public IReadOnlyList<DinoObstacle> Course { get; }
        public DinoPhysics Physics { get; }
        public float Distance { get; private set; }
        public float Height { get; private set; }
        public float Velocity { get; private set; }
        public double Elapsed { get; private set; }
        public DinoStep Result { get; private set; }
        public bool Grounded => Height == 0;
        public bool Ducking { get; private set; }
        // 지상에서만 숙이며 공중에서는 점프 실루엣을 유지합니다.
        public void SetDuck(bool held) { Ducking = held && Grounded && Result == DinoStep.Running; }
        public float Progress01 => Mathf.Clamp01(Distance / Rules.GoalDistance);
        public float CurrentSpeed => Rules.SpeedAtDistance(Distance);
        public float FlagX => Rules.dinosaurLeft + Rules.dinosaurSize.x * 0.5f + Rules.GoalDistance - Distance;
        public int AnimationFrame => (int)(Elapsed * Rules.animationFps);
        private readonly DinoArt art;
        private readonly DinoPhysics.Actor dinosaur;
        private readonly DinoPhysics.Actor[] obstacles;
        private bool disposed;

        public DinoModel(DinoRules rules, DinoArt art, IReadOnlyList<DinoObstacle> course = null)
        {
            Rules = rules.ValidatedCopy(); this.art = art;
            Course = course ?? DinoCourse.Build(Rules);
            Physics = new DinoPhysics();
            // 달리기·점프·슬라이드 그림 순서와 같은 실루엣을 등록합니다.
            var poses = new DinoFrame[art.dinosaurRun.Length + 2];
            Array.Copy(art.dinosaurRun, poses, art.dinosaurRun.Length); poses[poses.Length - 2] = art.dinosaurJump;
            poses[poses.Length - 1] = art.dinosaurSlide;
            dinosaur = Physics.Create("Dinosaur collider", poses, Rules.dinosaurSize, Rules.collisionInset);
            obstacles = new DinoPhysics.Actor[Course.Count];
            dinosaur.Place(new Vector2(Rules.dinosaurLeft, Rules.GroundY));
            Physics.Simulate(1f / 240f);
        }

        // 공중 입력은 즉시 버립니다. 눌림 순간 필터와 정지 중 입력 폐기는 MiniGameController가 처리합니다.
        public void Jump()
        {
            if (!disposed && Result == DinoStep.Running && Grounded) { Ducking = false; Velocity = Rules.jumpSpeed; }
        }
        public float ObstacleX(int index) => Course[index].CourseX - Distance;

        public DinoStep Step(float seconds)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0) throw new ArgumentOutOfRangeException(nameof(seconds));
            if (disposed || Result != DinoStep.Running) return Result;
            while (seconds > 0 && Result == DinoStep.Running)
            {
                // 고정 속도×전체 시간이 아닌 현재 속도를 적분합니다. 장애물·지면·깃발은 같은 누적 거리를 사용합니다.
                float speed = CurrentSpeed;
                float dt = Mathf.Min(seconds, 1f / 240f, (Rules.GoalDistance - Distance) / speed);
                if (dt <= 0) { Distance = Rules.GoalDistance; Result = DinoStep.Success; break; }
                seconds -= dt; Elapsed += dt;
                Distance = Mathf.Min(Rules.GoalDistance, Distance + speed * dt);
                if (Velocity != 0 || Height > 0)
                {
                    Height += Velocity * dt - Rules.gravity * dt * dt * 0.5f;
                    Velocity -= Rules.gravity * dt;
                    if (Height <= 0) { Height = 0; Velocity = 0; }
                }
                dinosaur.SetHeightScale(Ducking && Grounded ? .5f : 1);
                dinosaur.SetFrame(!Grounded ? art.dinosaurRun.Length : Ducking ? art.dinosaurRun.Length + 1 : AnimationFrame % art.dinosaurRun.Length);
                dinosaur.Place(DinoRules.PixelPosition(new Vector2(Rules.dinosaurLeft, Rules.GroundY + Height)) * DinoRules.UnitsPerArtPixel);
                for (int i = 0; i < Course.Count; i++)
                {
                    var obstacle = Course[i];
                    float x = ObstacleX(i);
                    var size = Rules.Size(obstacle.Kind, obstacle.Variant);
                    bool visible = x <= Rules.viewport.x && x + size.x >= 0;
                    if (visible && obstacles[i] == null)
                        obstacles[i] = Physics.Create(obstacle.Kind + " collider", art.Frames(obstacle.Kind, obstacle.Variant), size, Rules.collisionInset);
                    if (obstacles[i] == null) continue;
                    obstacles[i].SetActive(visible);
                    if (!visible) continue;
                    obstacles[i].SetFrame(AnimationFrame);
                    obstacles[i].Place(DinoRules.PixelPosition(new Vector2(x, Rules.GroundY + Rules.Bottom(obstacle.Kind))) * DinoRules.UnitsPerArtPixel);
                }
                Physics.Simulate(dt);
                for (int i = 0; i < obstacles.Length; i++)
                    if (obstacles[i] != null && ObstacleX(i) <= Rules.DinosaurFront + DinoRules.UnitsPerArtPixel &&
                        ObstacleX(i) + Rules.Size(Course[i].Kind, Course[i].Variant).x >= Rules.dinosaurLeft - DinoRules.UnitsPerArtPixel && dinosaur.Touches(obstacles[i]))
                    { Result = DinoStep.Collision; break; }
                if (Result == DinoStep.Running && Distance >= Rules.GoalDistance)
                { Distance = Rules.GoalDistance; Result = DinoStep.Success; }
            }
            return Result;
        }

        public void Dispose() { if (disposed) return; disposed = true; Physics.Dispose(); }
    }
}
