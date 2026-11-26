using System.Collections.Generic;
using UnityEngine;

namespace Suixingtan
{
    public partial class ExploreWorld
    {
        const float CollisionCellSize = 4;
        sealed class SceneryFootprint
        {
            internal BoxCollider2D collider;
            internal Transform transform;
            internal Matrix4x4 inverse;
            internal Vector2 offset, half;
            internal Rect bounds;
            internal bool trigger, moving;
            // 把世界坐标转换到碰撞盒的局部坐标，所以旋转或缩放后的景物也能正确判断是否挡路。
        internal bool Contains(Vector2 point)
            {
                if (!moving && !bounds.Contains(point))
                    return false;
                if (!collider || !collider.enabled || !collider.gameObject.activeInHierarchy)
                    return false;
                var matrix = moving ? transform.worldToLocalMatrix : inverse;
                Vector2 local = (Vector2)matrix.MultiplyPoint3x4(point) - offset;
                return Mathf.Abs(local.x) < half.x && Mathf.Abs(local.y) < half.y;
            }
        }

        readonly Dictionary<Vector2Int, List<SceneryFootprint>> sceneryCells = new Dictionary<Vector2Int, List<SceneryFootprint>>();
        readonly List<SceneryFootprint> movingScenery = new List<SceneryFootprint>();
        bool sceneryIndexReady;
        static Vector2Int CollisionCell(Vector2 point) => new Vector2Int(Mathf.FloorToInt(point.x / CollisionCellSize), Mathf.FloorToInt(point.y / CollisionCellSize));
        void ClearSceneryCollisionIndex()
        {
            sceneryIndexReady = false;
            sceneryCells.Clear();
            movingScenery.Clear();
        }

        // 建图时把固定碰撞盒登记到它覆盖的网格里。查询脚下位置时只检查附近网格和会移动的景物。
        // 把静态碰撞体按所在网格登记。查询时只检查脚下格子的候选物件，可移动门扇单独查询。
        void BuildSceneryCollisionIndex()
        {
            ClearSceneryCollisionIndex();
            foreach (var collider in editableColliders)
            {
                if (!collider)
                    continue;
                var transform = collider.transform;
                var footprint = new SceneryFootprint{collider = collider, transform = transform, inverse = transform.worldToLocalMatrix, offset = collider.offset, half = collider.size * .5f, trigger = collider.isTrigger, moving = (doorLeft && transform.IsChildOf(doorLeft.transform)) || (doorRight && transform.IsChildOf(doorRight.transform))};
                if (footprint.moving)
                {
                    movingScenery.Add(footprint);
                    continue;
                }

                Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
                Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
                for (int x = -1; x <= 1; x += 2)
                    for (int y = -1; y <= 1; y += 2)
                    {
                        Vector2 world = transform.TransformPoint(footprint.offset + Vector2.Scale(footprint.half, new Vector2(x, y)));
                        min = Vector2.Min(min, world);
                        max = Vector2.Max(max, world);
                    }

                footprint.bounds = Rect.MinMaxRect(min.x - .0001f, min.y - .0001f, max.x + .0001f, max.y + .0001f);
                Vector2Int first = CollisionCell(min), last = CollisionCell(max);
                for (int x = first.x; x <= last.x; x++)
                    for (int y = first.y; y <= last.y; y++)
                    {
                        var key = new Vector2Int(x, y);
                        if (!sceneryCells.TryGetValue(key, out var cell))
                            sceneryCells.Add(key, cell = new List<SceneryFootprint>());
                        cell.Add(footprint);
                    }
            }

            sceneryIndexReady = true;
        }

        bool OnSceneryCollider(Vector2 point, bool trigger)
        {
            if (!sceneryIndexReady)
            {
                foreach (var collider in editableColliders)
                    if (collider && collider.enabled && collider.isTrigger == trigger && collider.gameObject.activeInHierarchy && InsideScenery(collider, point))
                        return true;
                return false;
            }

            if (sceneryCells.TryGetValue(CollisionCell(point), out var cell))
                foreach (var footprint in cell)
                    if (footprint.trigger == trigger && footprint.Contains(point))
                        return true;
            foreach (var footprint in movingScenery)
                if (footprint.trigger == trigger && footprint.Contains(point))
                    return true;
            return false;
        }
    }
}
