using System;
using System.Collections.Generic;
using UnityEngine;

namespace GE.MiniGames.Dino
{
    [Serializable] public sealed class DinoPolygon { public Vector2[] points; }
    [Serializable] public sealed class DinoFrame
    {
        public Sprite sprite;
        [Tooltip("0~1 좌표의 실루엣. 비우면 읽기 가능한 스프라이트의 알파 윤곽을 사용합니다.")]
        public DinoPolygon[] collisionPolygons;

        [NonSerialized] private DinoPolygon[] opaqueRuns;

        // 명시한 실루엣을 우선하며 읽기가 꺼진 스프라이트에는 임포트된 Physics Shape를 사용합니다.
        public DinoPolygon[] Shapes()
        {
            if (collisionPolygons != null && collisionPolygons.Length > 0) return collisionPolygons;
            if (sprite == null) return Array.Empty<DinoPolygon>();
            // 작은 도트 그림의 불투명 가로 구간을 그대로 사각형으로 보관해 발·날개 사이의 틈도 살립니다.
            if (sprite.texture.isReadable)
            {
                if (opaqueRuns != null) return opaqueRuns;
                var runs = new List<DinoPolygon>();
                var pixels = sprite.texture.GetPixels32();
                Rect rect = sprite.rect;
                int width = (int)rect.width, height = (int)rect.height;
                for (int y = 0; y < height; y++)
                {
                    int row = ((int)rect.y + y) * sprite.texture.width + (int)rect.x;
                    int left = 0;
                    for (int x = 0; x <= width; x++)
                    {
                        if (x < width && pixels[row + x].a >= 128) continue;
                        if (left < x)
                        {
                            float a = (float)left / width, b = (float)x / width;
                            float low = (float)y / height, high = (float)(y + 1) / height;
                            runs.Add(new DinoPolygon { points = new[] { new Vector2(a, low), new Vector2(a, high),
                                new Vector2(b, high), new Vector2(b, low) } });
                        }
                        left = x + 1;
                    }
                }
                return opaqueRuns = runs.ToArray();
            }
            var shapes = new DinoPolygon[sprite.GetPhysicsShapeCount()];
            var points = new List<Vector2>();
            for (int i = 0; i < shapes.Length; i++)
            {
                sprite.GetPhysicsShape(i, points);
                var normalized = new Vector2[points.Count];
                for (int j = 0; j < points.Count; j++)
                    normalized[j] = (points[j] * sprite.pixelsPerUnit + sprite.pivot) / sprite.rect.size;
                shapes[i] = new DinoPolygon { points = normalized };
            }
            return shapes;
        }
    }

    // 씬의 이 에셋 참조만 교체하면 표시와 판정 실루엣이 함께 바뀝니다. 크기·속도는 DinoRules에서 조정합니다.
    [CreateAssetMenu(menuName = "Mini Games/Dino Art")]
    public sealed class DinoArt : ScriptableObject
    {
        public DinoFrame[] dinosaurRun, bird;
        public DinoFrame dinosaurJump, dinosaurSlide;
        public Sprite start;
        public DinoFrame[] cactus, rocks;
        public Sprite ground, flag;
        public DinoFrame[] Frames(DinoObstacleKind kind, int variant) => kind == DinoObstacleKind.Cactus
            ? new[] { cactus[variant % cactus.Length] } : kind == DinoObstacleKind.Rock
            ? new[] { rocks[variant % rocks.Length] } : bird;
    }
}
