using System;
using System.Collections.Generic;
using UnityEngine;

namespace GE.MiniGames.Dino
{
    // CourseX는 출발 기준 장애물의 왼쪽 끝입니다. 폭을 더하지 않아 앞쪽 끝 사이의 시간 분포를 유지합니다.
    public sealed class DinoObstacle
    {
        public DinoObstacleKind Kind;
        public int Variant;
        public float CourseX;
        public bool NeedsJump => Kind != DinoObstacleKind.HighBird;
    }

    public static class DinoCourse
    {
        public static List<DinoObstacle> Build(DinoRules rules)
        {
            var random = rules.randomSeed < 0 ? new System.Random() : new System.Random(rules.randomSeed);
            var result = new List<DinoObstacle>();
            // 마지막 장애물 뒤 착지 공간도 기존 코스 설계 속도를 기준으로 확보합니다.
            var fastest = rules.ValidatedCopy();
            fastest.speed = rules.CourseMaximumSpeed;
            var current = Pick(random, rules, DinoObstacleKind.Cactus);
            current.CourseX = rules.DinosaurFront + rules.speed * rules.firstArrivalSeconds;
            while (current.CourseX + rules.Size(current.Kind, current.Variant).x <=
                rules.DinosaurFront + rules.GoalDistance - Mathf.Max(rules.finishClearance, fastest.speed * (rules.FlightTime + rules.landingBuffer)))
            {
                result.Add(current);
                var next = Pick(random, rules, (DinoObstacleKind)random.Next(5));
                float interval = SampleInterval(random, rules);
                // 최소 간격 보정을 마지막에 적용하면 짧은 구간이 모두 같은 길이가 됩니다.
                // 기존 실제 간격을 100%로 계산한 뒤 60~110%를 독립 추첨해 최종 배치에 반영합니다.
                float sampled = ReferenceSpacing(rules, current, next, interval) * SampleSpacingScale(random);
                next.CourseX = current.CourseX + PlayableSpacing(rules, current, next, sampled);
                current = next;
            }
            return result;
        }

        // 이번 조정 전의 2.2배 최고 속도로 보정되던 간격이 기준입니다.
        // 회피 검증 후 속도를 낮추더라도 기준 간격까지 같이 줄어들어 이중 압축되지 않게 분리합니다.
        public static float ReferenceSpacing(DinoRules rules, DinoObstacle previous, DinoObstacle next, float interval)
        {
            var reference = rules.ValidatedCopy(); reference.speed = rules.speed * 2.2f;
            return Mathf.Max(rules.speed * interval, reference.speed * MinimumInterval(reference, previous, next));
        }

        // 먼저 기존 분포로 뽑은 뒤 그 위치의 코스 설계 속도에서 착지·자세 전환이 불가능한 간격만 보정합니다.
        public static float PlayableSpacing(DinoRules rules, DinoObstacle previous, DinoObstacle next, float sampled)
        {
            var timing = rules.ValidatedCopy();
            timing.speed = rules.CourseSpeedAtDistance(previous.CourseX - rules.DinosaurFront + sampled);
            return Mathf.Max(sampled, timing.speed * MinimumInterval(timing, previous, next));
        }

        public static float SampleSpacingScale(System.Random random) => Mathf.Lerp(.6f, 1.1f, (float)random.NextDouble());

        private static DinoObstacle Pick(System.Random random, DinoRules rules, DinoObstacleKind kind) =>
            new DinoObstacle { Kind = kind, Variant = random.Next(kind == DinoObstacleKind.Cactus ? rules.cactusSizes.Length
                : kind == DinoObstacleKind.Rock ? rules.rockSizes.Length : 1) };

        // 매번 독립 추첨하므로 짧은 간격도 연속해서 나옵니다. 종류 추첨과 별도로 진행합니다.
        public static float SampleInterval(System.Random random, DinoRules rules)
        {
            float weight = (float)random.NextDouble() * (rules.intervalWeights.x + rules.intervalWeights.y + rules.intervalWeights.z);
            Vector2 range = weight < rules.intervalWeights.x ? rules.shortInterval
                : weight < rules.intervalWeights.x + rules.intervalWeights.y ? rules.mediumInterval : rules.longInterval;
            return Mathf.Lerp(range.x, range.y, (float)random.NextDouble());
        }

        // 충돌 구간의 중앙이 점프 최고점과 만나도록 한 기준입니다. 실제 실루엣 판정은 Unity 검증으로 확인합니다.
        public static float JumpLead(DinoRules rules, DinoObstacle obstacle) => Mathf.Max(0,
            (rules.FlightTime - (rules.dinosaurSize.x + rules.Size(obstacle.Kind, obstacle.Variant).x) / rules.speed) * 0.5f);

        public static float MinimumInterval(DinoRules rules, DinoObstacle previous, DinoObstacle next)
        {
            // 숙이기 패턴 전후에 최고 속도에서도 착지·자세 전환 여유를 확보합니다.
            if (previous.Kind == DinoObstacleKind.DuckBird || next.Kind == DinoObstacleKind.DuckBird)
                return rules.FlightTime + (rules.dinosaurSize.x + rules.birdSize.x) / rules.speed + .15f;
            if (previous.NeedsJump && next.NeedsJump)
                return rules.FlightTime + rules.landingBuffer + JumpLead(rules, next) - JumpLead(rules, previous);
            float headClearance = Mathf.Max(0, rules.highBirdBottom - rules.dinosaurSize.y);
            float discriminant = Mathf.Max(0, rules.jumpSpeed * rules.jumpSpeed - 2 * rules.gravity * headClearance);
            float rising = (rules.jumpSpeed - Mathf.Sqrt(discriminant)) / rules.gravity;
            float falling = (rules.jumpSpeed + Mathf.Sqrt(discriminant)) / rules.gravity;
            if (previous.NeedsJump) return falling - JumpLead(rules, previous) + rules.landingBuffer;
            if (next.NeedsJump) return (rules.dinosaurSize.x + rules.birdSize.x) / rules.speed
                + JumpLead(rules, next) - rising + rules.landingBuffer;
            return 0;
        }
    }
}
