// 保存早期红魔馆地图的区域坐标与景物摆放数据。
using UnityEngine;

namespace Suixingtan
{
    public partial class ExploreWorld
    {
        public bool IsRoof => GameRoot.I.Save.stage == 2 && GameRoot.I.Save.region == 1;
        public Rect Arena => SelectedMap ? SelectedArena : WildLake ? new Rect(18, 20, 26, 20) : IsRoof ? new Rect(-14, -9, 28, 18) : GameRoot.I.Save.stage == 1 ? new Rect(18, -9, 26, 15) : new Rect(18, -9, 26, 18);
        public bool ArenaLocked { get; private set; }

        public bool BossReady { get; private set; }

        public float Fade { get; private set; }

        public bool Transitioning { get; private set; }
    }
}
