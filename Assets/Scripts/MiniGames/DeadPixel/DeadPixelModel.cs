using System;
using UnityEngine;

namespace GE.MiniGames.DeadPixel
{
    public enum DeadPixelStep { Running, Success, Wrong, Timeout }
    // 정답 수에 따라 판을 확장하며 명도가 다른 한 칸을 찾습니다. Score는 이미 맞힌 문제 수입니다.
    public sealed class DeadPixelModel
    {
        // 18문제를 맞히면 성공하며 마지막 문제에서만 6×6 판을 사용합니다.
        public const int Goal = 18;
        // 하늘·풀·나무·토마토 등 앞선 미니게임의 원화 색 중 한 가지를 문제마다 선택합니다.
        private static readonly Color32[] Palette = {
            new Color32(72,115,186,255), new Color32(108,171,208,255), new Color32(96,193,90,255),
            new Color32(158,112,55,255), new Color32(255,105,71,255), new Color32(128,84,49,255)
        };
        private readonly System.Random random;
        public int CursorX { get; private set; } = 1;
        public int CursorY { get; private set; } = 1;
        public int TargetIndex { get; private set; }
        public int Score { get; private set; }
        public const int Duration = 18;
        public double TimeLeft { get; private set; } = Duration;
        // 8번째/12번째/18번째 문제부터 각각 4×4/5×5/6×6을 사용합니다.
        public int BoardSize => Score >= 17 ? 6 : Score >= 11 ? 5 : Score >= 7 ? 4 : 3;
        public Color BaseColor { get; private set; }
        public Color TargetColor { get; private set; }
        public DeadPixelStep Result { get; private set; }
        public DeadPixelModel(int? seed = null) { random = seed.HasValue ? new System.Random(seed.Value) : new System.Random(); NextPixel(); }
        private void NextPixel()
        {
            // 첫 문제만 중앙(1,1)에서 시작하며 정답은 중앙을 뺀 여덟 칸 중 균등 추첨합니다.
            // 다음 문제와 판 확장에서는 마지막 커서의 행·열을 그대로 이어갑니다.
            if (Score == 0)
            {
                TargetIndex = random.Next(8);
                if (TargetIndex >= 4) TargetIndex++;
            }
            else TargetIndex = random.Next(BoardSize * BoardSize);
            BaseColor = Palette[random.Next(Palette.Length)];
            // 원화마다 명도가 달라도 정답은 기존처럼 HSL 명도 0.12만큼 밝아집니다.
            float lightness = (BaseColor.maxColorComponent + Mathf.Min(BaseColor.r, BaseColor.g, BaseColor.b)) * .5f;
            TargetColor = Color.Lerp(BaseColor, Color.white, .12f / (1f - lightness));
        }
        public void Move(int horizontal, int vertical)
        {
            if (Result != DeadPixelStep.Running) return;
            CursorX = Math.Max(0, Math.Min(BoardSize-1, CursorX + Math.Sign(horizontal)));
            CursorY = Math.Max(0, Math.Min(BoardSize-1, CursorY + Math.Sign(vertical)));
        }
        public void Select()
        {
            if (Result != DeadPixelStep.Running) return;
            if (CursorY * BoardSize + CursorX != TargetIndex) { Result = DeadPixelStep.Wrong; return; }
            if (++Score >= Goal) Result = DeadPixelStep.Success; else NextPixel();
        }
        // 다음 문제·판 크기로 넘어가도 18초 전체 제한 시간을 초기화하지 않습니다.
        public void Step(double dt)
        {
            if (Result != DeadPixelStep.Running || dt <= 0) return;
            TimeLeft = Math.Max(0, TimeLeft - dt);
            if (TimeLeft <= 1e-9) { TimeLeft = 0; Result = DeadPixelStep.Timeout; }
        }
    }
}
