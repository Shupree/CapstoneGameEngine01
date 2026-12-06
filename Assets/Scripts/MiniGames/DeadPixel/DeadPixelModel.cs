using System;
using UnityEngine;

namespace GE.MiniGames.DeadPixel
{
    public enum DeadPixelStep { Running, Success, Wrong, Timeout }
    // 정답 수에 따라 판을 확장하며 명도가 다른 한 칸을 찾습니다. Score는 이미 맞힌 문제 수입니다.
    public sealed class DeadPixelModel
    {
        // 18문제를 맞히면 성공하며 15번째부터 마지막까지 6×6 판을 유지합니다.
        public const int Goal = 18;
        private readonly System.Random random;
        public int CursorX { get; private set; } = 1;
        public int CursorY { get; private set; } = 1;
        public int TargetIndex { get; private set; }
        public int Score { get; private set; }
        public double TimeLeft { get; private set; } = 18;
        // 6번째/10번째/15번째 문제부터 각각 4×4/5×5/6×6을 사용합니다.
        public int BoardSize => Score >= 14 ? 6 : Score >= 9 ? 5 : Score >= 5 ? 4 : 3;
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
            float hue = random.Next(360) / 360f;
            BaseColor = Hsl(hue, .5f); TargetColor = Hsl(hue, .62f);
        }
        // HTML HSL(채도 60%)을 HSV로 변환해 원본과 같은 색 차이를 표시합니다.
        private static Color Hsl(float hue, float lightness)
        { float value = lightness + .6f * Mathf.Min(lightness, 1 - lightness); return Color.HSVToRGB(hue, 2 * (1 - lightness / value), value); }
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
