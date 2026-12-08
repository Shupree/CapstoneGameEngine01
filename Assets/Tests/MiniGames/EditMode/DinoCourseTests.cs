using System;
using System.Linq;
using GE.MiniGames.Dino;
using NUnit.Framework;
using UnityEngine;

namespace GE.MiniGames.Tests
{
    // 시간 간격과 종류의 추첨을 물리/프레임률에 독립적으로 검증합니다.
    public sealed class DinoCourseTests
    {
        // 진행률에 따른 가속과 재시도 기준 속도를 확인합니다.
        [Test]
        public void ObstacleSpeed_IsReducedAcrossTheCourse()
        {
            var rules=new DinoRules();
            // 가로 이동에만 85%를 적용하고 마지막 6000에서는 같은 속도를 유지합니다.
            Assert.That(rules.SpeedAtDistance(12000),Is.EqualTo(493.051f).Within(.001));
            Assert.That(rules.SpeedAtDistance(15000),Is.EqualTo(493.051f).Within(.001));
            Assert.That(rules.SpeedAtDistance(0),Is.EqualTo(254.15f).Within(.001));
            Assert.That(rules.SpeedAtDistance(rules.GoalDistance/2),Is.EqualTo(254.15f*1.705f).Within(.001));
            Assert.That(rules.SpeedAtDistance(rules.GoalDistance),Is.EqualTo(493.051f).Within(.001));
        }
        [Test]
        public void Defaults_MatchReferenceJumpAndDuration()
        {
            var rules = new DinoRules();
            Assert.That(rules.jumpSpeed * rules.jumpSpeed / (2 * rules.gravity), Is.EqualTo(100));
            Assert.That(rules.FlightTime, Is.EqualTo(2f / 3).Within(.00001));
            // 추가 배수 없이 정확히 18000에서 종료해야 합니다.
            Assert.That(rules.GoalDistance, Is.EqualTo(18000));
            Assert.That(rules.GroundY, Is.EqualTo(84));
        }

        // 짧은 간격을 최소값으로 다시 덮지 않고 요청한 범위 전체를 균등하게 사용하는지 검사합니다.
        [Test]
        public void SpacingScales_CoverSixtyToOneHundredTenPercent()
        {
            var random=new System.Random(918);float min=2,max=0,sum=0;int shortGaps=0,longGaps=0;
            for(int i=0;i<10000;i++)
            {
                float scale=DinoCourse.SampleSpacingScale(random);
                Assert.That(scale,Is.InRange(.6f,1.1f));min=Mathf.Min(min,scale);max=Mathf.Max(max,scale);sum+=scale;
                if(scale<.7f)shortGaps++;if(scale>1f)longGaps++;
            }
            Assert.That(min,Is.LessThan(.601f));Assert.That(max,Is.GreaterThan(1.099f));
            Assert.That(sum/10000,Is.EqualTo(.85f).Within(.01f));
            Assert.That(shortGaps,Is.InRange(1800,2200));Assert.That(longGaps,Is.InRange(1800,2200));
        }

        [Test]
        public void Intervals_RespectMixtureAndAllowShortStreaks()
        {
            var random = new System.Random(104);
            var rules = new DinoRules();
            int[] counts = new int[3]; int consecutive = 0; bool previousShort = false;
            for (int i = 0; i < 20000; i++)
            {
                float interval = DinoCourse.SampleInterval(random, rules);
                int bucket = interval <= 1.05f ? 0 : interval <= 1.65f ? 1 : 2;
                Vector2 range = bucket == 0 ? rules.shortInterval : bucket == 1 ? rules.mediumInterval : rules.longInterval;
                Assert.That(interval, Is.InRange(range.x, range.y));
                counts[bucket]++; if (previousShort && bucket == 0) consecutive++; previousShort = bucket == 0;
            }
            Assert.That(counts[0] / 20000f, Is.EqualTo(.4f).Within(.02));
            Assert.That(counts[1] / 20000f, Is.EqualTo(.4f).Within(.02));
            Assert.That(counts[2] / 20000f, Is.EqualTo(.2f).Within(.02));
            Assert.That(consecutive, Is.GreaterThan(2000));
        }

        [Test]
        public void Course_UsesFrontEdgesUniformKindsAndFinishClearance()
        {
            // 새 중간 높이 새를 포함한 다섯 종류와 실제 목표 거리 기준으로 생성 범위를 확인합니다.
            int[] kinds = new int[5], cactus = new int[3], rocks = new int[2];
            for (int seed = 0; seed < 400; seed++)
            {
                var rules = new DinoRules { randomSeed = seed };
                var course = DinoCourse.Build(rules);
                Assert.That(course[0].Kind, Is.EqualTo(DinoObstacleKind.Cactus));
                Assert.That((course[0].CourseX - rules.DinosaurFront) / rules.speed, Is.EqualTo(2.5f).Within(.00001));
                for (int i = 1; i < course.Count; i++)
                {
                    var obstacle = course[i]; kinds[(int)obstacle.Kind]++;
                    if (obstacle.Kind == DinoObstacleKind.Cactus) cactus[obstacle.Variant]++;
                    if (obstacle.Kind == DinoObstacleKind.Rock) rocks[obstacle.Variant]++;
                    // 기존 추첨 범위와 해당 위치의 최소 회피 간격을 함께 확인합니다.
                    float gap = obstacle.CourseX - course[i-1].CourseX;
                    float minimum = DinoCourse.ReferenceSpacing(rules,course[i-1],obstacle,.85f)*.6f;
                    float maximum = DinoCourse.ReferenceSpacing(rules,course[i-1],obstacle,2.4f)*1.1f;
                    minimum = DinoCourse.PlayableSpacing(rules, course[i-1], obstacle, minimum);
                    maximum = DinoCourse.PlayableSpacing(rules, course[i-1], obstacle, maximum);
                    Assert.That(gap, Is.InRange(minimum-.003f,maximum+.003f));
                    Assert.That(obstacle.CourseX + rules.Size(obstacle.Kind, obstacle.Variant).x,
                        Is.LessThanOrEqualTo(rules.DinosaurFront + rules.GoalDistance - rules.finishClearance));
                }
            }
            foreach (int count in kinds) Assert.That((float)count / kinds.Sum(), Is.EqualTo(.2f).Within(.025));
            foreach (int count in cactus) Assert.That((float)count / cactus.Sum(), Is.EqualTo(1f/3).Within(.04));
            foreach (int count in rocks) Assert.That((float)count / rocks.Sum(), Is.EqualTo(.5f).Within(.04));
        }
    }
}
