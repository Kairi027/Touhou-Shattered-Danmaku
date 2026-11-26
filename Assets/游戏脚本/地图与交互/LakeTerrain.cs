using System;
using UnityEngine;

namespace Suixingtan
{
    // The original route and placement coordinates stay in XY. The land mesh,
    // river bed, and ridges give those coordinates a physical surface height.
    internal sealed class LakeTerrain
    {
        internal readonly struct Outline
        {
            internal readonly Vector2[] Points;
            internal readonly float Radius;
            internal Outline(Vector2[] points, float radius = 0)
            {
                Points = points;
                Radius = radius;
            }

            internal float SignedDistance(Vector2 point)
            {
                float distance = PathDistance(point, Points, Radius == 0);
                if (Radius > 0)
                    return distance - Radius;
                return Contains(point, Points) ? -distance : distance;
            }
        }

        internal const float WaterLevel = -1.45f;
        readonly Outline[] waters, ridges, chasms;
        readonly Vector2[] trail;
        readonly Rect bounds;
        float[, ] heights;
        int columns, rows;
        internal LakeTerrain(Rect bounds, Vector2[] trail, Outline[] waters, Outline[] ridges, Outline[] chasms)
        {
            this.bounds = bounds;
            this.trail = trail;
            this.waters = waters;
            this.ridges = ridges;
            this.chasms = chasms;
        }

        internal void Build(Transform parent)
        {
            columns = Mathf.CeilToInt(bounds.width / .82f);
            rows = Mathf.CeilToInt(bounds.height / .82f);
            heights = new float[columns + 1, rows + 1];
            var colors = new Color[columns, rows];
            for (int x = 0; x <= columns; x++)
                for (int y = 0; y <= rows; y++)
                {
                    var at = GridPoint(x, y);
                    heights[x, y] = Sample(at, out Color color);
                    if (x < columns && y < rows)
                        colors[x, y] = color;
                }

            const int tile = 32;
            for (int x0 = 0; x0 < columns; x0 += tile)
                for (int y0 = 0; y0 < rows; y0 += tile)
                {
                    var shape = new LakeMesh.Shape(true);
                    for (int x = x0; x < Mathf.Min(columns, x0 + tile); x++)
                        for (int y = y0; y < Mathf.Min(rows, y0 + tile); y++)
                        {
                            Vector3 a = Vertex(x, y), b = Vertex(x, y + 1);
                            Vector3 c = Vertex(x + 1, y + 1), d = Vertex(x + 1, y);
                            Vector3 normal = Vector3.Cross(b - a, d - a).normalized;
                            float light = .75f + Mathf.Max(0, Vector3.Dot(normal, new Vector3(-.38f, .87f, -.31f))) * .27f;
                            shape.Quad(a, b, c, d, colors[x, y] * light);
                        }

                    shape.AddTo(parent, "地形网格", -12);
                }
        }

        internal float Height(Vector2 p)
        {
            float x = Mathf.InverseLerp(bounds.xMin, bounds.xMax, p.x) * columns;
            float y = Mathf.InverseLerp(bounds.yMin, bounds.yMax, p.y) * rows;
            int i = Mathf.Min(Mathf.FloorToInt(x), columns - 1);
            int j = Mathf.Min(Mathf.FloorToInt(y), rows - 1);
            float fx = x - i, fy = y - j;
            float a = heights[i, j], c = heights[i + 1, j + 1];
            return fx > fy ? a + (heights[i + 1, j] - a) * (fx - fy) + (c - a) * fy : a + (heights[i, j + 1] - a) * (fy - fx) + (c - a) * fx;
        }

        Vector2 GridPoint(int x, int y) => new Vector2(bounds.xMin + x * bounds.width / columns, bounds.yMin + y * bounds.height / rows);
        Vector3 Vertex(int x, int y) => LakeMesh.Shape.Point(GridPoint(x, y), heights[x, y]);
        float Sample(Vector2 at, out Color color)
        {
            float noise = Mathf.PerlinNoise(at.x * .075f + 30, at.y * .075f + 30);
            float grain = Mathf.PerlinNoise(at.x * .47f + 90, at.y * .47f + 90);
            float trailDistance = PathDistance(at, trail, false);
            float path = 1 - Smooth(1.8f, 3.6f + noise * .85f, trailDistance);
            float field = Mathf.PerlinNoise(at.x * .024f + 80, at.y * .024f + 80);
            float land = .14f + noise * .65f + (field - .4f) * 1.9f;
            float height = Mathf.Lerp(land, .22f + noise * .34f, path);
            color = Color.Lerp(new Color(.24f, .42f, .26f), new Color(.51f, .60f, .33f), Mathf.Clamp01(.15f + field * .78f + grain * .20f));
            color = Color.Lerp(color, new Color(.66f, .54f, .37f) * (.88f + grain * .18f), path);
            float ridge = 0;
            for (int i = 0; i < ridges.Length; i++)
            {
                float inside = -ridges[i].SignedDistance(at);
                float rise = Smooth(-1f, 3.2f, inside) * (5.9f + i % 3 * 1.65f + noise * 2.8f);
                ridge = Mathf.Max(ridge, rise);
            }

            ridge *= Smooth(3.35f, 8.3f, trailDistance);
            height += ridge;
            var rock = Color.Lerp(new Color(.42f, .40f, .34f), new Color(.58f, .55f, .46f), grain);
            rock *= .94f + Mathf.Sin(height * 2.9f + field * 4) * .06f;
            color = Color.Lerp(color, rock, Smooth(.25f, 3.1f, ridge));
            float hole = float.PositiveInfinity;
            foreach (var chasm in chasms)
                hole = Mathf.Min(hole, chasm.SignedDistance(at));
            float drop = 1 - Smooth(-1.35f, .15f, hole);
            height = Mathf.Lerp(height, -5.5f + grain * .45f, drop);
            color = Color.Lerp(color, new Color(.27f, .28f, .27f), drop);
            float shore = float.PositiveInfinity;
            foreach (var water in waters)
                shore = Mathf.Min(shore, water.SignedDistance(at));
            height = Mathf.Lerp(WaterLevel - .8f + Mathf.Clamp(shore, -5f, 0) * .28f, height, Smooth(-1.05f, 1.75f, shore));
            color = Color.Lerp(new Color(.57f, .52f, .37f), color, Smooth(-.2f, 2.35f, shore));
            return height;
        }

        static float Smooth(float a, float b, float t)
        {
            float u = Mathf.InverseLerp(a, b, t);
            return u * u * (3 - 2 * u);
        }

        internal static float PathDistance(Vector2 point, Vector2[] path, bool closed)
        {
            float nearest = float.PositiveInfinity;
            for (int i = closed ? 0 : 1; i < path.Length; i++)
            {
                Vector2 a = path[(i + path.Length - 1) % path.Length], segment = path[i] - a;
                float t = Mathf.Clamp01(Vector2.Dot(point - a, segment) / Mathf.Max(.0001f, segment.sqrMagnitude));
                nearest = Mathf.Min(nearest, (point - a - segment * t).sqrMagnitude);
            }

            return Mathf.Sqrt(nearest);
        }

        internal static bool Contains(Vector2 point, Vector2[] outline)
        {
            bool inside = false;
            for (int i = 0, j = outline.Length - 1; i < outline.Length; j = i++)
            {
                Vector2 a = outline[i], b = outline[j];
                if ((a.y > point.y) != (b.y > point.y) && point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }

            return inside;
        }
    }
}
