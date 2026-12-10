using System;
using System.Collections.Generic;

namespace GE.MiniGames.Stack
{
    public enum StackStep { Running, Success, Missed }
    public readonly struct StackBlock
    {
        public readonly float X, Y, Width, ArtOffset;
        public readonly int Variant;

        public StackBlock(float x, float y, float width, int variant, float artOffset)
        { X = x; Y = y; Width = width; Variant = variant; ArtOffset = artOffset; }

        public StackBlock AtX(float x) => new StackBlock(x, Y, Width, Variant, ArtOffset);
    }
    // 위치 확정·겹침 판정만 담당합니다. 떨어지는 연출 없이 입력 순간 바로 쌓는 원본 규칙입니다.
    public sealed class StackModel
    {
        private readonly Random random;
        private readonly List<StackBlock> blocks = new List<StackBlock>();
        private float speed;
        private int direction = 1;
        public const int Goal = 7;
        public const float UnitsPerPixel = 4, FieldWidth = 100 * UnitsPerPixel;
        public const float BlockHeight = 14 * UnitsPerPixel, MinimumWidth = 14;
        private static readonly int[] SpriteWidths = { 29, 27, 21, 21 };

        // 너비와 잘릴 위치는 원본 스프라이트의 픽셀 폭과 같은 비율로 계산합니다.
        public static float ArtWidth(int variant) => SpriteWidths[variant] * UnitsPerPixel;
        public IReadOnlyList<StackBlock> Blocks { get; }
        public StackBlock Current { get; private set; }
        public int Count => blocks.Count - 1;
        public StackStep Result { get; private set; }
        public StackModel(int? seed = null)
        {
            random = seed.HasValue ? new Random(seed.Value) : new Random(); Blocks = blocks.AsReadOnly();
            // 배경의 받침대가 67픽셀 높이에서 시작하므로 밑상자 아랫면을 맞춥니다.
            blocks.Add(new StackBlock(36 * UnitsPerPixel, 53 * UnitsPerPixel, ArtWidth(0), 0, 0));
            Spawn();
        }
        private void Spawn()
        {
            // 첫 블록은 왼쪽, 이후 좌우 끝을 번갈아 사용합니다. 재시도도 왼쪽부터 안쪽으로 출발합니다.
            var top = blocks[blocks.Count - 1]; bool fromLeft = Count % 2 == 0;
            int variant = random.Next(1, SpriteWidths.Length);
            float artWidth = ArtWidth(variant), width = Math.Min(top.Width, artWidth);
            Current = new StackBlock(fromLeft ? 0 : FieldWidth - width, top.Y - BlockHeight, width, variant, (artWidth - width) * .5f);
            speed = 180 + (float)random.NextDouble() * 150 + blocks.Count * 25; direction = fromLeft ? 1 : -1;
        }
        public void Step(float dt)
        {
            if (Result != StackStep.Running || dt <= 0) return;
            float x = Current.X + speed * direction * dt;
            if (x <= 0) { x = 0; direction = 1; }
            if (x + Current.Width >= FieldWidth) { x = FieldWidth - Current.Width; direction = -1; }
            Current = Current.AtX(x);
        }
        // 조금이라도 겹치면 원본처럼 최소 14px를 보장합니다. 경계만 맞닿은 경우는 실패입니다.
        public void Drop()
        {
            if (Result != StackStep.Running) return;
            var top = blocks[blocks.Count - 1];
            float left = Math.Max(Current.X, top.X), right = Math.Min(Current.X + Current.Width, top.X + top.Width);
            float width = right - left;
            if (width <= 0) { Result = StackStep.Missed; return; }
            if (width < MinimumWidth)
            {
                width = MinimumWidth;
                left = Math.Min(left, top.X + top.Width - width);
            }
            // 붙은 쪽 그림을 보존합니다. 최소 폭 보정이 원본 밖까지 나가면 잘라낼 범위만 안쪽에 맞춥니다.
            float offset = Current.ArtOffset + left - Current.X;
            offset = Math.Max(0, Math.Min(ArtWidth(Current.Variant) - width, offset));
            blocks.Add(new StackBlock(left, Current.Y, width, Current.Variant, offset));
            if (Count >= Goal) Result = StackStep.Success; else Spawn();
        }
    }
}
