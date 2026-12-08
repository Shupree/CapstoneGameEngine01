using System;
using UnityEngine;

namespace GE.MiniGames.Dino
{
    public enum DinoObstacleKind { Cactus, Rock, LowBird, HighBird, DuckBird }
    public enum DinoStep { Running, Success, Collision }

    // 기존 이동·거리 단위를 유지하고 화면의 원본 한 픽셀은 논리 4단위로 변환합니다. 물리 계층에서만 동일한 비율로 월드 단위로 변환합니다.
    [Serializable]
    public sealed class DinoRules
    {
        public const float UnitsPerArtPixel = 4;
        public Vector2 viewport = new Vector2(400, 300);
        public Vector2 dinosaurSize = new Vector2(56, 40);
        public float dinosaurLeft = 60, groundFromTop = 216;
        [Min(1)] public float speed = 299;
        [Min(1)] public float jumpSpeed = 600, gravity = 1800;
        [Min(1)] public float goalDistance = 18000;
        // 목표 지점 18000을 그대로 사용합니다. 진행도·가속·코스 종료가 같은 거리를 참조합니다.
        public float GoalDistance => goalDistance;
        // 장애물 간격은 기존 속도 곡선으로 설계하고, 실제 가로 이동에만 감속을 적용합니다.
        private const float ObstacleSpeedScale = .85f;
        internal float CourseMaximumSpeed => speed * 1.94f;
        internal float CourseSpeedAtDistance(float distance) => Mathf.Lerp(speed, CourseMaximumSpeed, Mathf.Clamp01(distance / 12000f));
        public float MaximumSpeed => CourseMaximumSpeed * ObstacleSpeedScale;
        public float SpeedAtDistance(float distance) => CourseSpeedAtDistance(distance) * ObstacleSpeedScale;
        [Min(0)] public float firstArrivalSeconds = 2.5f;
        public Vector2[] cactusSizes = { new Vector2(52, 36), new Vector2(52, 36), new Vector2(52, 36) };
        public Vector2[] rockSizes = { new Vector2(36, 24), new Vector2(36, 24) };
        public Vector2 birdSize = new Vector2(48, 36);
        public float lowBirdBottom = 8, highBirdBottom = 80;
        // 중간 높이 새는 점프하거나 높이를 절반으로 숙여 피합니다.
        public Vector2 DuckSize => new Vector2(dinosaurSize.x, dinosaurSize.y * .5f);
        public Vector2 shortInterval = new Vector2(0.85f, 1.05f);
        public Vector2 mediumInterval = new Vector2(1.25f, 1.65f);
        public Vector2 longInterval = new Vector2(1.9f, 2.4f);
        public Vector3 intervalWeights = new Vector3(0.4f, 0.4f, 0.2f);
        [Min(0)] public float landingBuffer = 0.08f, finishClearance = 350;
        [Min(0)] public float collisionInset = 0;
        [Min(1)] public float animationFps = 8;
        public int randomSeed = -1;
        public float FlightTime => 2f * jumpSpeed / gravity;
        public float GroundY => viewport.y - groundFromTop;
        // 화면과 로컬 물리가 같은 픽셀 경계에서 접촉하도록 표시 좌표만 반올림합니다.
        public static Vector2 PixelPosition(Vector2 logical) => Vector2Int.RoundToInt(logical / UnitsPerArtPixel);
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
            : kind == DinoObstacleKind.HighBird ? highBirdBottom : kind == DinoObstacleKind.DuckBird ? 24 : 0;
    }
}
