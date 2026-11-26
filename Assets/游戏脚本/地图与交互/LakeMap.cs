// 保留早期雾之湖地图常量与分区数据，并提供共用的出生点和通行判断入口。
using UnityEngine;

namespace Suixingtan
{
    public partial class ExploreWorld
    {
        public static readonly Vector2 LakeSpawn = new Vector2(-51, 0);
        public Rect Bounds => SelectedMap ? SelectedBounds : IsRoof ? new Rect(-25, -15, 50, 33) : GameRoot.I.Save.stage == 0 ? new Rect(-100, -65, 165, 135) : GameRoot.I.Save.stage == 1 ? new Rect(-120, -64, 176, 116) : new Rect(-160, -76, 216, 140);
        public Texture2D MapTexture { get; private set; }

        public string Region(Vector2 p) => SelectedMap ? SelectedRegion : WildLake ? WildRegion(p) : IsRoof ? "血月露台" : GameRoot.I.Save.stage == 0 ? (p.x < -25 ? "雾隐森林" : p.x < 0 ? "妖精营地" : p.x < 18 ? "湖岸冰桥" : "冰封湖面") : GameRoot.I.Save.stage == 1 ? (p.x < -25 ? "雾中林道" : p.x < 18 ? "蔷薇庭园" : "红魔馆正门") : "红魔馆长廊";
        // A geometrically valid old coordinate can lie beyond a still-closed story gate.
        // 按生效的地图实现修正出生坐标。
        public Vector2 SafeSpawn(Vector2 p)
        {
            if (SelectedMap)
                return SelectedSafeSpawn(p);
            if (WildLake)
                return WildSafeSpawn(p);
            if (!Fits(p))
                return Entry;
            if (!IsRoof)
            {
                int step = GameRoot.I.Save.storyStep;
                float limit = step == 0 ? -40 : step == 1 ? -25 : step == 2 ? -8 : step == 3 ? 10 : step == 4 ? 44 : float.PositiveInfinity;
                if (RouteLocal(p).x >= limit - .8f)
                    return Entry;
            }

            return p;
        }

        // 向其他模块提供统一的地面通行判断。
        public bool Walkable(Vector2 p) => CanStand(p);
    }
}
