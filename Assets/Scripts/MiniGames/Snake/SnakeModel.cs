using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using UnityEngine;

namespace GE.MiniGames.Snake
{
    public enum SnakeStepResult
    {
        Moved,
        AteApple,
        Won,
        HitWall,
        HitBody,
        AlreadyFinished
    }

    /// <summary>
    /// 격자 규칙만 처리합니다. 시간·입력·화면·외부 결과 통지는 SnakeGame이 관리합니다.
    /// 좌표 원점은 왼쪽 아래이며 Body[0]이 머리입니다.
    /// </summary>
    public sealed class SnakeModel
    {
        private readonly List<Vector2Int> body = new List<Vector2Int>();
        private readonly ReadOnlyCollection<Vector2Int> bodyView;
        private readonly int initialLength;
        private readonly int? seed;
        private System.Random random;
        private Vector2Int pendingDirection;
        private bool hasPendingDirection;

        public IReadOnlyList<Vector2Int> Body => bodyView;
        public Vector2Int Direction { get; private set; }
        public Vector2Int Apple { get; private set; }
        public bool HasApple { get; private set; }
        public bool IsFinished { get; private set; }
        public int ApplesEaten { get; private set; }
        public int Width { get; }
        public int Height { get; }
        public int TargetApples { get; }

        public SnakeModel(int width, int height, int targetApples, int initialLength = 3, int? seed = null)
        {
            if (width < 2)
                throw new ArgumentOutOfRangeException(nameof(width), "The board must be at least two cells wide.");
            if (height < 2 || (long)width * height > int.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(height), "The board must have a valid cell count and at least two rows.");
            if (initialLength < 1)
                throw new ArgumentOutOfRangeException(nameof(initialLength), "The snake must have at least one segment.");

            // Leave one column in front of even the longest allowed starting snake.
            this.initialLength = Math.Min(initialLength, width - 1);
            if (targetApples < 1 || targetApples > width * height - this.initialLength)
                throw new ArgumentOutOfRangeException(nameof(targetApples), "The goal must fit in the board's free cells.");

            Width = width;
            Height = height;
            TargetApples = targetApples;
            this.seed = seed;
            bodyView = body.AsReadOnly();
            Reset();
        }

        /// <summary>시드를 지정하면 재시도 시 같은 사과 배치를 재현할 수 있습니다.</summary>
        public void Reset()
        {
            random = seed.HasValue ? new System.Random(seed.Value) : new System.Random();
            body.Clear();
            int headX = Math.Max(Math.Min(Width / 2, Width - 2), initialLength - 1);
            int headY = Height / 2;
            for (int i = 0; i < initialLength; i++)
                body.Add(new Vector2Int(headX - i, headY));

            Direction = Vector2Int.right;
            ApplesEaten = 0;
            IsFinished = false;
            HasApple = false;
            Apple = default;
            ClearPendingInput();
            SpawnApple();
        }

        /// <summary>
        /// 이동 한 번에 수직 방향 전환을 한 번만 예약합니다. 같은 방향 입력은 예약을 소비하지 않고,
        /// 짧은 시간에 두 키를 눌러 정반대로 꺾는 것도 차단합니다.
        /// </summary>
        public bool QueueDirection(Vector2Int direction)
        {
            if (IsFinished || hasPendingDirection || !IsCardinal(direction) ||
                direction == Direction || direction == -Direction)
                return false;

            pendingDirection = direction;
            hasPendingDirection = true;
            return true;
        }

        public void ClearPendingInput()
        {
            pendingDirection = default;
            hasPendingDirection = false;
        }

        public SnakeStepResult Step()
        {
            if (IsFinished)
                return SnakeStepResult.AlreadyFinished;

            if (hasPendingDirection)
                Direction = pendingDirection;
            ClearPendingInput();

            Vector2Int next = body[0] + Direction;
            if (next.x < 0 || next.x >= Width || next.y < 0 || next.y >= Height)
                return Finish(SnakeStepResult.HitWall);

            bool grows = HasApple && next == Apple;
            // 성장하지 않는 이동에서는 꼬리가 동시에 비워지므로, 현재 꼬리 칸으로 이동해도 충돌이 아닙니다.
            int occupiedCount = grows ? body.Count : body.Count - 1;
            for (int i = 0; i < occupiedCount; i++)
            {
                if (body[i] == next)
                    return Finish(SnakeStepResult.HitBody);
            }

            body.Insert(0, next);
            if (!grows)
            {
                body.RemoveAt(body.Count - 1);
                // 먼 빈칸이 없어서 생성을 보류했다면 머리가 이동한 뒤 다시 후보를 찾습니다.
                if (!HasApple) SpawnApple();
                return SnakeStepResult.Moved;
            }

            ApplesEaten++;
            HasApple = false;
            if (ApplesEaten >= TargetApples)
                return Finish(SnakeStepResult.Won);

            SpawnApple();
            return SnakeStepResult.AteApple;
        }

        private SnakeStepResult Finish(SnakeStepResult result)
        {
            IsFinished = true;
            ClearPendingInput();
            return result;
        }

        private void SpawnApple()
        {
            int freeCount = Width * Height - body.Count;
            if (freeCount <= 0)
            {
                HasApple = false;
                return;
            }

            // 머리에서 이동 거리 2칸 이내와 보드 바깥쪽 한 줄은 생성 후보에서 완전히 제외합니다.
            // 후보가 없으면 가까운 곳에 강제 생성하지 않고 다음 이동까지 보류합니다.
            int totalWeight = 0;
            for (int y = 0; y < Height; y++) for (int x = 0; x < Width; x++)
                totalWeight += AppleWeight(new Vector2Int(x, y));
            if (totalWeight == 0) { HasApple = false; return; }
            int selected = random.Next(totalWeight);
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    var cell = new Vector2Int(x, y);
                    selected -= AppleWeight(cell);
                    if (selected >= 0)
                        continue;

                    Apple = cell;
                    HasApple = true;
                    return;
                }
            }
        }

        // 몸통 점유와 머리 거리 제한은 초기 생성·섭취 후 생성·보류 재시도에 동일하게 적용합니다.
        private int AppleWeight(Vector2Int cell)
        {
            if (body.Contains(cell) || Math.Abs(cell.x-body[0].x)+Math.Abs(cell.y-body[0].y) <= 2) return 0;
            int edge = Math.Min(Math.Min(cell.x, Width-1-cell.x), Math.Min(cell.y, Height-1-cell.y));
            return edge < 1 ? 0 : 1;
        }

        private static bool IsCardinal(Vector2Int direction)
        {
            return direction == Vector2Int.up || direction == Vector2Int.down ||
                   direction == Vector2Int.left || direction == Vector2Int.right;
        }
    }
}
