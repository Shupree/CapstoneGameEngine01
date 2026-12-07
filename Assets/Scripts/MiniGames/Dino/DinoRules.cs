using System;
using UnityEngine;

namespace GE.MiniGames.Dino
{
    public enum DinoObstacleKind { Cactus, Rock, LowBird, HighBird, DuckBird }
    public enum DinoStep { Running, Success, Collision }

    // 모든 수치는 720×330 기준 논리 픽셀입니다. 물리 계층에서만 동일한 비율로 월드 단위로 변환합니다.
    [Serializable]
    public sealed class DinoRules
    {
        public Vector2 viewport = new Vector2(720, 330);
        public Vector2 dinosaurSize = new Vector2(48, 56);
        public float dinosaurLeft = 96, groundFromTop = 266;
        [Min(1)] public float speed = 299;
        [Min(1)] public float jumpSpeed = 600, gravity = 1800;
        [Min(1)] public float goalDistance = 18000;
        // 목표 지점 18000을 그대로 사용합니다. 진행도·가속·코스 종료가 같은 거리를 참조합니다.
        public float GoalDistance => goalDistance;
        // 기본 속도 299 기준 후반 최고 속도를 약 580으로 조정합니다.
        // 12000까지 점진 가속하고 이후 목표 18000까지 1.94배를 유지합니다.
        public float MaximumSpeed => speed * 1.94f;
        public float SpeedAtDistance(float distance) => Mathf.Lerp(speed, MaximumSpeed, Mathf.Clamp01(distance / 12000f));
        [Min(0)] public float firstArrivalSeconds = 2.5f;
        public Vector2[] cactusSizes = { new Vector2(26, 40), new Vector2(32, 48), new Vector2(38, 56) };
        public Vector2[] rockSizes = { new Vector2(50, 28), new Vector2(62, 32) };
        public Vector2 birdSize = new Vector2(40, 28);
        public float lowBirdBottom = 20, highBirdBottom = 80;
        // 중간 높이 새는 점프하거나 높이를 절반으로 숙여 피합니다.
        public Vector2 DuckSize => new Vector2(dinosaurSize.x, dinosaurSize.y * .5f);
        public Vector2 shortInterval = new Vector2(0.85f, 1.05f);
        public Vector2 mediumInterval = new Vector2(1.25f, 1.65f);
        public Vector2 longInterval = new Vector2(1.9f, 2.4f);
        public Vector3 intervalWeights = new Vector3(0.4f, 0.4f, 0.2f);
        [Min(0)] public float landingBuffer = 0.08f, finishClearance = 350;
        [Min(0)] public float collisionInset = 1;
        [Min(1)] public float animationFps = 8;
        public int randomSeed = -1;
        public float FlightTime => 2f * jumpSpeed / gravity;
        public float GroundY => viewport.y - groundFromTop;
        public float DinosaurFront => dinosaurLeft + dinosaurSize.x;

        // 플레이 도중 Inspector 변경이 한 판의 판정에 섞이지 않도록 실행별 사본을 만듭니다.
        public DinoRules ValidatedCopy()
        {
            var copy = (DinoRules)MemberwiseClone();
            copy.speed = Mathf.Max(1, speed); copy.gravity = Mathf.Max(1, gravity);
            copy.jumpSpeed = Mathf.Max(1, jumpSpeed); copy.goalDistance = Mathf.Max(1, goalDistance);
            copy.cactusSizes = (Vector2[])cactusSizes.Clone(); copy.rockSizes = (Vector2[])rockSizes.Clone();
            return copy;
        }

        public Vector2 Size(DinoObstacleKind kind, int variant) => kind == DinoObstacleKind.Cactus ? cactusSizes[variant]
            : kind == DinoObstacleKind.Rock ? rockSizes[variant] : birdSize;
        public float Bottom(DinoObstacleKind kind) => kind == DinoObstacleKind.LowBird ? lowBirdBottom
            : kind == DinoObstacleKind.HighBird ? highBirdBottom : kind == DinoObstacleKind.DuckBird ? 34 : 0;
    }
}
