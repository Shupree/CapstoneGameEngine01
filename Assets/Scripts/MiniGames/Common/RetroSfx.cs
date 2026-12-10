using System.Collections.Generic;
using UnityEngine;

namespace GE.MiniGames
{
    /// <summary>
    /// 미니게임 8bit 효과음 목록입니다. 공통 기본 소리 세 가지를 빼면 게임마다 소재·상황에 맞춘 전용 소리를 씁니다.
    /// 새 게임은 기존 소리를 빌려 쓰지 말고 이 목록 끝에 전용 항목을 추가한 뒤 RetroSfx.Layers에 음을 정의합니다.
    /// </summary>
    public enum RetroSound
    {
        // 공통 기본 소리: 게임별 연결이 없는 미니게임(UseDefaultSfx)이 사용합니다.
        Blip, Score, Wrong,
        // 01 스네이크
        SnakeTurn, SnakeEat, SnakeHitWall, SnakeHitBody,
        // 02 물고기(플래피): 물속
        FishSwim, FishPass, FishHit,
        // 03 좌우 분류: 곰 인형·로봇·새
        SortBear, SortRobot, SortBird, SortCorrect, SortWrong,
        // 04 공룡
        DinoJump, DinoLand, DinoDuck, DinoHit,
        // 05 길 건너기: 달팽이
        CrossHop, CrossStep, CrossSquish,
        // 06 우주 방어전
        InvLaser, InvEnemyLaser, InvAlienPop, InvShipHit, InvShipExplode, InvAlarm,
        // 07 폭탄 해체
        BombSelect, BombSnip, BombTick, BombBoom,
        // 08 구애의 춤
        DanceNote, DanceRound, DanceScratch,
        // 09 2048
        TileSlide, TileMerge, TileBlocked, TileLose,
        // 10 중심잡기
        RopeSpawn, RopeLand, RopeSlide, RopeDropFail, RopeTiltFail,
        // 11 낚시
        FishReel, FishHooked, FishProgress, FishLineSnap,
        // 12 안전지대
        ZoneWarn, ZoneStrike, ZoneDodge, ZoneZapped,
        // 13 야구
        BallPitch, BatSwing, BatCrack, BallMiss,
        // 14 블록 쌓기
        StackPlace, StackMiss,
        // 15 토마토 받기
        TomatoCatch, TomatoRock, TomatoSplat,
        // 16 돌풍
        GustWarn, GustBlow, GustWall,
        // 17 파리 잡기
        FlySwat, FlyWhiff, FlyBuzz,
        // 18 불량 화소 찾기
        PixelMove, PixelFound, PixelTick, PixelWrong,
    }

    /// <summary>
    /// 미니게임용 8bit 효과음을 코드로 합성합니다. 파일을 쓰지 않으며 (소리, 반음) 조합마다 처음 요청할 때 한 번 만들어 캐시합니다.
    /// 사각파(듀티 조절)·삼각파·잡음 채널의 음높이 스윕·떨림(비브라토)과 짧은 음 나열만 사용하고, 진폭을 16단계로 깎아 8bit 느낌을 냅니다.
    /// 반음 인자는 같은 소리를 진행에 따라 높이는 데 씁니다(예: 쌓은 높이·합친 숫자·춤 방향).
    /// 재생은 MiniGameController.PlaySfx가 씬의 MiniGame 그룹 AudioSource로 합니다(메인 SoundManager를 직접 참조하지 않음).
    /// </summary>
    public static class RetroSfx
    {
        private const int Rate = 22050;
        public const int MaxSemitones = 24;
        private enum Wave { Square, Triangle, Noise }

        // 한 구간: 시작·끝 주파수(잡음은 잡음 갱신 속도), 길이, 시작·끝 음량, 사각파 듀티, 떨림 깊이(주파수 비율)·속도(Hz).
        private readonly struct Seg
        {
            public readonly Wave Wave; public readonly float F0, F1, Duration, V0, V1, Duty, VibDepth, VibRate;
            public Seg(Wave wave, float f0, float f1, float duration, float v0, float v1, float duty, float vibDepth = 0f, float vibRate = 0f)
            { Wave = wave; F0 = f0; F1 = f1; Duration = duration; V0 = v0; V1 = v1; Duty = duty; VibDepth = vibDepth; VibRate = vibRate; }
        }

        private static readonly Dictionary<int, AudioClip> Cache = new Dictionary<int, AudioClip>();

        private static Seg Sq(float f0, float f1, float d, float v0 = 1f, float v1 = 0f, float duty = 0.5f) => new Seg(Wave.Square, f0, f1, d, v0, v1, duty);
        private static Seg SqV(float f0, float f1, float d, float v0, float v1, float duty, float vibDepth, float vibRate) => new Seg(Wave.Square, f0, f1, d, v0, v1, duty, vibDepth, vibRate);
        private static Seg Tri(float f0, float f1, float d, float v0 = 1f, float v1 = 0f) => new Seg(Wave.Triangle, f0, f1, d, v0, v1, 0.5f);
        private static Seg TriV(float f0, float f1, float d, float v0, float v1, float vibDepth, float vibRate) => new Seg(Wave.Triangle, f0, f1, d, v0, v1, 0.5f, vibDepth, vibRate);
        private static Seg Nz(float f0, float f1, float d, float v0 = 1f, float v1 = 0f) => new Seg(Wave.Noise, f0, f1, d, v0, v1, 0.5f);
        private static Seg Rest(float d) => new Seg(Wave.Square, 0f, 0f, d, 0f, 0f, 0.5f);

        /// <summary>요청한 효과음 클립을 돌려줍니다. semitones만큼 음높이(잡음은 거칠기)를 옮긴 변형도 각각 한 번만 합성합니다.</summary>
        public static AudioClip Get(RetroSound sound, int semitones = 0)
        {
            semitones = Mathf.Clamp(semitones, -MaxSemitones, MaxSemitones);
            int key = (int)sound * 64 + semitones + 32;
            if (Cache.TryGetValue(key, out var clip) && clip != null) return clip;
            clip = Build(sound + (semitones != 0 ? "_" + semitones : string.Empty), Layers(sound), Mathf.Pow(2f, semitones / 12f));
            Cache[key] = clip;
            return clip;
        }

        // 각 소리는 동시에 섞이는 층(layer) 목록이고, 층 안의 구간은 순서대로 이어집니다.
        // 음색을 고칠 때는 여기 숫자(주파수 Hz·길이 초·음량 0~1·듀티)만 바꾸면 됩니다.
        private static Seg[][] Layers(RetroSound sound)
        {
            switch (sound)
            {
                // ── 공통 기본 소리
                case RetroSound.Blip: return One(Sq(880f, 880f, 0.045f, 0.6f, 0f, 0.25f));
                case RetroSound.Score: return One(Sq(784f, 784f, 0.045f, 0.6f, 0.5f, 0.25f), Sq(1047f, 1047f, 0.09f, 0.6f, 0f, 0.25f));
                case RetroSound.Wrong: return One(Sq(196f, 196f, 0.1f, 0.75f, 0.6f), Sq(147f, 130f, 0.2f, 0.75f, 0f));

                // ── 01 스네이크: 부드러운 방향 틱, 아삭한 두 번 깨물기, 벽에 쿵, 제 몸을 물면 쉭 소리
                case RetroSound.SnakeTurn: return One(Tri(300f, 260f, 0.03f, 0.7f, 0f));
                case RetroSound.SnakeEat: return Mix(
                    new[] { Nz(2500f, 1200f, 0.035f, 1f, 0f), Rest(0.03f), Nz(2200f, 1000f, 0.035f, 0.9f, 0f) },
                    new[] { Sq(660f, 990f, 0.06f, 0.5f, 0.4f, 0.25f), Sq(1320f, 1320f, 0.08f, 0.5f, 0f, 0.25f) });
                case RetroSound.SnakeHitWall: return Mix(new[] { Sq(160f, 60f, 0.22f, 0.9f, 0f) }, new[] { Nz(900f, 200f, 0.12f, 0.8f, 0f) });
                case RetroSound.SnakeHitBody: return Mix(new[] { Nz(6000f, 4000f, 0.25f, 0.5f, 0f) }, new[] { Sq(400f, 120f, 0.2f, 0.6f, 0f, 0.125f) });

                // ── 02 물고기: 물방울 두 개, 통과 방울 터짐, 물속에서 둔탁하게 부딪힘
                case RetroSound.FishSwim: return One(Tri(400f, 1000f, 0.07f, 0.9f, 0f), Tri(700f, 1300f, 0.05f, 0.6f, 0f));
                case RetroSound.FishPass: return One(Tri(1200f, 1800f, 0.03f, 0.7f, 0.3f), Sq(1568f, 1568f, 0.1f, 0.5f, 0f, 0.25f));
                case RetroSound.FishHit: return Mix(new[] { TriV(300f, 80f, 0.25f, 1f, 0f, 0.15f, 25f) }, new[] { Nz(600f, 150f, 0.15f, 0.5f, 0f) });

                // ── 03 분류: 곰은 폭신한 뿌웅, 로봇은 삐빅삐, 새는 짹짹, 정답 딩, 오답 부저
                case RetroSound.SortBear: return One(TriV(220f, 330f, 0.12f, 1f, 0f, 0.06f, 18f));
                case RetroSound.SortRobot: return One(Sq(900f, 900f, 0.05f, 0.5f, 0.5f, 0.25f), Sq(600f, 600f, 0.05f, 0.5f, 0.5f, 0.25f), Sq(1200f, 1200f, 0.06f, 0.5f, 0f, 0.25f));
                case RetroSound.SortBird: return One(Sq(2000f, 3000f, 0.05f, 0.5f, 0.3f, 0.25f), Rest(0.02f), Sq(2200f, 3200f, 0.06f, 0.5f, 0f, 0.25f));
                case RetroSound.SortCorrect: return Mix(new[] { Tri(1760f, 1760f, 0.15f, 0.8f, 0f) }, new[] { Sq(1760f, 1760f, 0.04f, 0.3f, 0f, 0.125f) });
                case RetroSound.SortWrong: return Mix(new[] { Sq(110f, 110f, 0.35f, 0.8f, 0.6f) }, new[] { Sq(116f, 116f, 0.35f, 0.6f, 0.5f) });

                // ── 04 공룡: 고전 점프, 모래 착지, 숙일 때 스윽, 충돌
                case RetroSound.DinoJump: return One(Sq(300f, 750f, 0.14f, 0.8f, 0.1f, 0.25f));
                case RetroSound.DinoLand: return One(Nz(1500f, 600f, 0.05f, 0.5f, 0f));
                case RetroSound.DinoDuck: return One(Nz(800f, 400f, 0.06f, 0.3f, 0f));
                case RetroSound.DinoHit: return Mix(new[] { Sq(250f, 70f, 0.3f, 0.9f, 0f) }, new[] { Nz(2000f, 300f, 0.2f, 0.7f, 0f) });

                // ── 05 길 건너기: 앞으로 뾰잉, 옆·뒤로 톡, 달팽이에 철퍽
                case RetroSound.CrossHop: return One(Sq(350f, 700f, 0.06f, 0.6f, 0.4f, 0.25f), Sq(700f, 500f, 0.06f, 0.4f, 0f, 0.25f));
                case RetroSound.CrossStep: return One(Tri(500f, 500f, 0.03f, 0.6f, 0f));
                case RetroSound.CrossSquish: return Mix(new[] { Nz(1200f, 300f, 0.25f, 0.9f, 0f) }, new[] { TriV(200f, 90f, 0.25f, 0.7f, 0f, 0.2f, 30f) });

                // ── 06 우주 방어전: 레이저·적 탄·외계인 터짐·피격·격추 폭발·방어선 경보
                case RetroSound.InvLaser: return One(Sq(1800f, 400f, 0.1f, 0.5f, 0f, 0.125f));
                case RetroSound.InvEnemyLaser: return One(SqV(500f, 200f, 0.16f, 0.4f, 0f, 0.5f, 0.05f, 30f));
                case RetroSound.InvAlienPop: return Mix(new[] { Nz(4000f, 500f, 0.18f, 0.8f, 0f) }, new[] { Sq(800f, 200f, 0.1f, 0.4f, 0f, 0.25f) });
                case RetroSound.InvShipHit: return Mix(new[] { Sq(500f, 100f, 0.3f, 0.8f, 0f) }, new[] { Nz(1500f, 300f, 0.25f, 0.6f, 0f) });
                case RetroSound.InvShipExplode: return Mix(new[] { Nz(3000f, 60f, 0.6f, 1f, 0f) }, new[] { Sq(120f, 40f, 0.5f, 0.6f, 0f) });
                case RetroSound.InvAlarm: return One(Sq(880f, 880f, 0.1f, 0.6f, 0.6f), Sq(660f, 660f, 0.1f, 0.6f, 0.6f), Sq(880f, 880f, 0.1f, 0.6f, 0.6f), Sq(660f, 660f, 0.15f, 0.6f, 0f));

                // ── 07 폭탄: 딸깍 선택, 가위 싹둑, 째깍(급할수록 높게), 큰 폭발
                case RetroSound.BombSelect: return Mix(new[] { Nz(5000f, 5000f, 0.012f, 0.6f, 0f) }, new[] { Sq(1200f, 1200f, 0.02f, 0.4f, 0f, 0.125f) });
                case RetroSound.BombSnip: return Mix(new[] { Nz(8000f, 8000f, 0.02f, 0.8f, 0f), Rest(0.015f), Nz(6000f, 6000f, 0.03f, 0.7f, 0f) }, new[] { Sq(2500f, 1500f, 0.04f, 0.3f, 0f, 0.125f) });
                case RetroSound.BombTick: return Mix(new[] { Sq(2000f, 2000f, 0.02f, 0.5f, 0f) }, new[] { Tri(1000f, 1000f, 0.02f, 0.5f, 0f) });
                case RetroSound.BombBoom: return Mix(new[] { Nz(2500f, 40f, 0.8f, 1f, 0f) }, new[] { Sq(90f, 30f, 0.7f, 0.8f, 0f) });

                // ── 08 춤: 방향마다 다른 음(반음 인자), 라운드 팡파르, 틀리면 판 긁힘
                case RetroSound.DanceNote: return Mix(new[] { Sq(523f, 523f, 0.09f, 0.6f, 0.2f) }, new[] { Tri(523f, 523f, 0.09f, 0.5f, 0f) });
                case RetroSound.DanceRound: return Mix(
                    new[] { Sq(523f, 523f, 0.06f, 0.6f, 0.5f, 0.25f), Sq(659f, 659f, 0.06f, 0.6f, 0.5f, 0.25f), Sq(784f, 784f, 0.06f, 0.6f, 0.5f, 0.25f), Sq(1047f, 1047f, 0.14f, 0.6f, 0f, 0.25f) },
                    new[] { Tri(131f, 131f, 0.18f, 0.6f, 0.5f), Tri(196f, 196f, 0.14f, 0.6f, 0f) });
                case RetroSound.DanceScratch: return Mix(new[] { Nz(1200f, 3000f, 0.08f, 0.8f, 0.6f), Nz(3000f, 600f, 0.12f, 0.6f, 0f) }, new[] { Sq(300f, 150f, 0.2f, 0.4f, 0f) });

                // ── 09 2048: 미끄러짐, 합치기(큰 숫자일수록 높게), 막힘, 패배 하강음
                case RetroSound.TileSlide: return One(Nz(600f, 1800f, 0.06f, 0.35f, 0f));
                case RetroSound.TileMerge: return One(Sq(523f, 523f, 0.035f, 0.6f, 0.5f, 0.25f), Sq(784f, 784f, 0.06f, 0.6f, 0f, 0.25f));
                case RetroSound.TileBlocked: return One(Tri(140f, 110f, 0.07f, 0.8f, 0f));
                case RetroSound.TileLose: return One(Sq(392f, 392f, 0.12f, 0.6f, 0.5f), Sq(330f, 330f, 0.12f, 0.6f, 0.5f), Sq(262f, 262f, 0.25f, 0.6f, 0f));

                // ── 10 중심잡기: 떨어지는 휘파람, 나무 판 쿵, 미끄러지는 긁힘, 떨어져 부서짐, 판이 넘어감
                case RetroSound.RopeSpawn: return One(Tri(1600f, 900f, 0.1f, 0.3f, 0f));
                case RetroSound.RopeLand: return Mix(new[] { Tri(180f, 120f, 0.07f, 1f, 0f) }, new[] { Nz(1000f, 500f, 0.04f, 0.5f, 0f) });
                case RetroSound.RopeSlide: return One(Nz(2500f, 1500f, 0.1f, 0.2f, 0.5f), Nz(1500f, 800f, 0.15f, 0.5f, 0f));
                case RetroSound.RopeDropFail: return One(Sq(800f, 150f, 0.35f, 0.6f, 0.2f, 0.25f), Nz(700f, 100f, 0.2f, 0.9f, 0f));
                case RetroSound.RopeTiltFail: return One(SqV(120f, 100f, 0.2f, 0.5f, 0.5f, 0.125f, 0.1f, 15f), Nz(1800f, 150f, 0.3f, 1f, 0f));

                // ── 11 낚시: 릴 딸깍, 물고기가 영역에 들면 찰방, 25%마다 상승음(반음), 시간 초과면 줄 끊김
                case RetroSound.FishReel: return One(Sq(1500f, 1500f, 0.012f, 0.6f, 0f, 0.125f), Rest(0.015f), Sq(1500f, 1500f, 0.012f, 0.5f, 0f, 0.125f));
                case RetroSound.FishHooked: return Mix(new[] { Nz(3000f, 800f, 0.12f, 0.6f, 0f) }, new[] { Tri(600f, 900f, 0.06f, 0.3f, 0f) });
                case RetroSound.FishProgress: return One(Tri(880f, 1320f, 0.08f, 0.7f, 0f));
                case RetroSound.FishLineSnap: return Mix(new[] { Sq(900f, 2500f, 0.04f, 0.6f, 0.6f, 0.125f), Nz(5000f, 1000f, 0.1f, 0.8f, 0f) }, new[] { Rest(0.04f), Tri(300f, 100f, 0.2f, 0.4f, 0f) });

                // ── 12 안전지대: 경고 삐삐, 광선 지직, 회피 안도음, 감전
                case RetroSound.ZoneWarn: return One(Sq(1000f, 1000f, 0.07f, 0.55f, 0.5f), Rest(0.04f), Sq(1000f, 1000f, 0.07f, 0.55f, 0f));
                case RetroSound.ZoneStrike: return Mix(new[] { SqV(2000f, 200f, 0.2f, 0.6f, 0f, 0.5f, 0.3f, 60f) }, new[] { Nz(3000f, 1000f, 0.2f, 0.5f, 0f) });
                case RetroSound.ZoneDodge: return One(Tri(660f, 990f, 0.1f, 0.6f, 0f));
                case RetroSound.ZoneZapped: return Mix(new[] { SqV(120f, 120f, 0.35f, 0.8f, 0f, 0.5f, 0.5f, 40f) }, new[] { Nz(4000f, 2000f, 0.3f, 0.6f, 0f) });

                // ── 13 야구: 투구 휙, 배트 스윙, 딱!, 놓치면 두 음 하강
                case RetroSound.BallPitch: return One(Nz(300f, 1500f, 0.15f, 0.1f, 0.4f), Nz(1500f, 900f, 0.05f, 0.4f, 0f));
                case RetroSound.BatSwing: return One(Nz(600f, 3000f, 0.1f, 0.5f, 0f));
                case RetroSound.BatCrack: return Mix(new[] { Nz(6000f, 2000f, 0.05f, 1f, 0f) }, new[] { Sq(1600f, 600f, 0.08f, 0.6f, 0f, 0.25f) });
                case RetroSound.BallMiss: return One(Sq(330f, 330f, 0.15f, 0.6f, 0.5f), Sq(247f, 247f, 0.3f, 0.6f, 0f));

                // ── 14 쌓기: 블록 안착(높을수록 높게), 빗나가면 떨어지는 휘파람 후 쿵
                case RetroSound.StackPlace: return Mix(new[] { Tri(220f, 160f, 0.08f, 1f, 0f) }, new[] { Nz(1200f, 400f, 0.04f, 0.4f, 0f) });
                case RetroSound.StackMiss: return One(Sq(600f, 150f, 0.3f, 0.5f, 0.2f, 0.25f), Nz(800f, 100f, 0.15f, 0.8f, 0f));

                // ── 15 토마토: 바구니에 퐁(받을수록 높게), 돌 덜컹, 놓친 토마토 철퍽
                case RetroSound.TomatoCatch: return Mix(new[] { Tri(500f, 250f, 0.07f, 1f, 0f) }, new[] { Nz(1800f, 800f, 0.03f, 0.3f, 0f) });
                case RetroSound.TomatoRock: return Mix(new[] { Sq(150f, 90f, 0.12f, 0.8f, 0f, 0.25f) }, new[] { Nz(2500f, 600f, 0.1f, 0.9f, 0f) });
                case RetroSound.TomatoSplat: return Mix(new[] { Nz(1500f, 200f, 0.25f, 1f, 0f) }, new[] { Tri(300f, 60f, 0.2f, 0.6f, 0f) });

                // ── 16 돌풍: 바람 예고 휘파람, 역풍 쏴아, 벽에 철썩
                case RetroSound.GustWarn: return One(TriV(600f, 1200f, 0.2f, 0.4f, 0.6f, 0.05f, 8f), Tri(1200f, 1200f, 0.05f, 0.6f, 0f));
                case RetroSound.GustBlow: return One(Nz(200f, 700f, 0.25f, 0.05f, 0.5f), Nz(700f, 250f, 0.35f, 0.5f, 0f));
                case RetroSound.GustWall: return Mix(new[] { Nz(3000f, 400f, 0.1f, 1f, 0f) }, new[] { Tri(200f, 80f, 0.15f, 0.8f, 0f) });

                // ── 17 파리: 철썩, 헛스윙, 파리가 날아오르는 윙
                case RetroSound.FlySwat: return Mix(new[] { Nz(2500f, 400f, 0.12f, 1f, 0f) }, new[] { Sq(300f, 100f, 0.1f, 0.6f, 0f, 0.25f) });
                case RetroSound.FlyWhiff: return One(Nz(400f, 2000f, 0.1f, 0.4f, 0f));
                case RetroSound.FlyBuzz: return One(SqV(220f, 260f, 0.25f, 0.25f, 0f, 0.5f, 0.08f, 35f));

                // ── 18 불량 화소: 커서 톡, 찾음 반짝, 째깍, 오답 지직
                case RetroSound.PixelMove: return One(Sq(1200f, 1200f, 0.02f, 0.4f, 0f, 0.125f));
                case RetroSound.PixelFound: return One(Sq(1568f, 1568f, 0.03f, 0.5f, 0.4f, 0.25f), Sq(2093f, 2093f, 0.03f, 0.5f, 0.4f, 0.25f), Sq(2637f, 2637f, 0.06f, 0.5f, 0f, 0.25f));
                case RetroSound.PixelTick: return One(Tri(1400f, 1400f, 0.03f, 0.7f, 0f));
                case RetroSound.PixelWrong: return One(Nz(9000f, 9000f, 0.05f, 0.7f, 0.7f), Sq(200f, 200f, 0.05f, 0.6f, 0.6f, 0.125f), Nz(3000f, 3000f, 0.08f, 0.7f, 0f));

                default: return One(Sq(880f, 880f, 0.04f));
            }
        }

        private static Seg[][] One(params Seg[] segments) => new[] { segments };
        private static Seg[][] Mix(params Seg[][] layers) => layers;

        private static AudioClip Build(string name, Seg[][] layers, float pitch)
        {
            float length = 0f;
            foreach (var layer in layers)
            {
                float sum = 0f;
                foreach (var seg in layer) sum += seg.Duration;
                length = Mathf.Max(length, sum);
            }
            int count = Mathf.Max(1, Mathf.CeilToInt(length * Rate));
            var data = new float[count];
            // 잡음은 고정 씨앗의 LFSR(15비트)로 만들어 매번 같은 소리가 나게 합니다.
            foreach (var layer in layers)
            {
                int start = 0;
                float phase = 0f, noiseValue = 1f;
                int lfsr = 0x4001;
                foreach (var seg in layer)
                {
                    int n = Mathf.CeilToInt(seg.Duration * Rate);
                    for (int i = 0; i < n && start + i < count; i++)
                    {
                        float p = n > 1 ? (float)i / (n - 1) : 0f;
                        // 음높이는 지수 곡선으로 스윕해 귀에 고르게 들리게 하고, 떨림은 사인 곡선으로 주파수를 흔듭니다.
                        float freq = seg.F0 > 0f && seg.F1 > 0f ? seg.F0 * Mathf.Pow(seg.F1 / seg.F0, p) * pitch : 0f;
                        if (seg.VibDepth > 0f) freq *= 1f + seg.VibDepth * Mathf.Sin(2f * Mathf.PI * seg.VibRate * i / Rate);
                        freq = Mathf.Min(freq, Rate * 0.45f);
                        float amp = Mathf.Lerp(seg.V0, seg.V1, p);
                        float before = phase;
                        phase += freq / Rate;
                        if (phase >= 1f) phase -= Mathf.Floor(phase);
                        float value;
                        switch (seg.Wave)
                        {
                            case Wave.Square: value = phase < seg.Duty ? 1f : -1f; break;
                            case Wave.Triangle: value = 1f - 4f * Mathf.Abs(phase - 0.5f); break;
                            default:
                                // 위상이 한 바퀴 돌 때마다 잡음 값을 갱신해 주파수로 잡음의 거칠기를 바꿉니다.
                                if (phase < before)
                                {
                                    int bit = (lfsr ^ (lfsr >> 1)) & 1;
                                    lfsr = (lfsr >> 1) | (bit << 14);
                                    noiseValue = (lfsr & 1) == 0 ? 1f : -1f;
                                }
                                value = noiseValue;
                                break;
                        }
                        data[start + i] += value * amp;
                    }
                    start += n;
                }
            }
            // 층을 섞은 뒤 넘치는 경우만 피크를 맞추고 16단계로 깎습니다. 끝 3ms는 줄여 딸깍임을 막습니다.
            float peak = 0.0001f;
            for (int i = 0; i < count; i++) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            float gain = Mathf.Min(1f, 1f / peak) * 0.8f;
            int fade = Mathf.Min(count, Rate * 3 / 1000);
            for (int i = 0; i < count; i++)
            {
                float v = Mathf.Round(data[i] * gain * 8f) / 8f;
                if (i >= count - fade) v *= (float)(count - 1 - i) / fade;
                data[i] = v;
            }
            var clip = AudioClip.Create("RetroSfx_" + name, count, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
