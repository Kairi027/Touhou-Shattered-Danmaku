// 为移动、索敌和弹道提供共用的地图遮挡判断。
using UnityEngine;

namespace Suixingtan
{
    public partial class ExploreWorld
    {
        // 结合地面和障碍信息检查角色是否能站在指定位置。
        public bool CanStand(Vector2 p)
        {
            if (!SelectedMap && ArenaLocked && !new Rect(Arena.xMin + .35f, Arena.yMin + .35f, Arena.width - .7f, Arena.height - .7f).Contains(p))
                return false;
            return BaseLand(p) && !Solid(p);
        }

        public bool BlocksSight(Vector2 p) => !BaseLand(p) || Solid(p) || (!SelectedMap && ArenaLocked && !Arena.Contains(p));
        // 采样两点连线，检查中途是否被遮挡。
        public bool HasLineOfSight(Vector2 a, Vector2 b)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / .15f));
            // 将两点间线段分成小段并沿线检查遮挡，供视线和弹道判定使用。
            for (int i = 1; i <= n; i++)
                if (BlocksSight(Vector2.Lerp(a, b, (float)i / n)))
                    return false;
            return true;
        }

        // 检查弹道经过的线段是否碰到障碍。
        public bool ProjectileBlocked(Vector2 a, Vector2 b) => !HasLineOfSight(a, b) || !Bounds.Contains(b);
        public float ProjectileClearFraction(Vector2 a, Vector2 b)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / .08f));
            for (int i = 1; i <= steps; i++)
                if (!Bounds.Contains(Vector2.Lerp(a, b, (float)i / steps)) || BlocksSight(Vector2.Lerp(a, b, (float)i / steps)))
                    return (float)(i - 1) / steps;
            return 1;
        }
    }
}
