// 提供线性路线的坐标转换，将沿路距离和横向偏移换算成世界坐标。
using UnityEngine;

namespace Suixingtan
{
    public partial class ExploreWorld
    {
        // Each route has its own silhouette; the final segment joins the existing arena baseline.
        static readonly Vector2[][] Spines = new Vector2[][]{new[]{new Vector2(-106, -24), new Vector2(-72, -24), new Vector2(-72, 0), new Vector2(-35, 0), new Vector2(-35, 24), new Vector2(0, 24), new Vector2(0, 0), new Vector2(10, 0)}, new[]{new Vector2(-110, -52), new Vector2(-45, -52), new Vector2(-45, -24), new Vector2(-108, -24), new Vector2(-108, 8), new Vector2(-42, 8), new Vector2(-42, 36), new Vector2(10, 36), new Vector2(10, 0)}, new[]{new Vector2(-150, -64), new Vector2(-60, -64), new Vector2(-60, -36), new Vector2(-148, -36), new Vector2(-148, -8), new Vector2(-60, -8), new Vector2(-60, 20), new Vector2(-148, 20), new Vector2(-148, 48), new Vector2(10, 48), new Vector2(10, 0)}};
        public Vector2[] RouteSpine => SelectedMap ? SelectedPath : Spines[Mathf.Clamp(GameRoot.I.Save.stage, 0, 2)];
        public float RouteLength
        {
            get
            {
                float n = 0;
                var a = RouteSpine;
                for (int i = 1; i < a.Length; i++)
                    n += Vector2.Distance(a[i - 1], a[i]);
                return n;
            }
        }

        public Vector2 RoutePosition(Vector2 p)
        {
            if (SelectedMap)
                return SelectedPosition(p);
            if (WildLake || IsRoof || p.x >= 10)
                return p;
            var a = RouteSpine;
            float t = Mathf.Clamp01((p.x + 54) / 64) * RouteLength;
            for (int i = 1; i < a.Length; i++)
            {
                float d = Vector2.Distance(a[i - 1], a[i]);
                if (t <= d)
                {
                    var dir = (a[i] - a[i - 1]).normalized;
                    return a[i - 1] + dir * t + new Vector2(-dir.y, dir.x) * p.y;
                }

                t -= d;
            }

            return a[a.Length - 1];
        }

        public Vector2 RouteLocal(Vector2 p)
        {
            if (SelectedMap)
                return SelectedLocal(p);
            if (WildLake || IsRoof || p.x > 10.5f && p.y < 12 && p.y > -12)
                return p;
            var a = RouteSpine;
            float best = float.MaxValue, along = 0, bestAlong = 0, side = 0;
            for (int i = 1; i < a.Length; i++)
            {
                var v = a[i] - a[i - 1];
                float d = v.magnitude, t = Mathf.Clamp01(Vector2.Dot(p - a[i - 1], v) / (d * d));
                var q = a[i - 1] + v * t;
                float distance = (p - q).sqrMagnitude;
                if (distance < best)
                {
                    best = distance;
                    bestAlong = along + t * d;
                    var normal = new Vector2(-v.y, v.x).normalized;
                    side = Vector2.Dot(p - q, normal);
                    if (t == 0 || t == 1)
                    {
                        if (Mathf.Abs(side) < Mathf.Sqrt(distance) * .7f)
                            side = Mathf.Sqrt(distance);
                    }
                }

                along += d;
            }

            return new Vector2(-54 + bestAlong / along * 64, side);
        }
    }
}
