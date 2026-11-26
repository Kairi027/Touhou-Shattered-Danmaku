// 在启用旧版地图验证宏时，检查早期雾之湖的路线、封印与存档。
#if SXT_LEGACY_MAP_TESTS
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Suixingtan.Editor
{
    public static class LakeMapChecks
    {
        static void Check(bool ok, string text)
        {
            if (!ok)
                throw new Exception("地图检查失败：" + text);
            Debug.Log("SXT_MAP_PASS " + text);
        }

        static HashSet<Vector2Int> Reach(ExploreWorld w)
        {
            var seen = new HashSet<Vector2Int>();
            var todo = new Queue<Vector2Int>();
            var start = Vector2Int.RoundToInt(ExploreWorld.LakeSpawn);
            seen.Add(start);
            todo.Enqueue(start);
            var dirs = new[]
            {
                Vector2Int.right,
                Vector2Int.left,
                Vector2Int.up,
                Vector2Int.down
            };
            while (todo.Count > 0)
            {
                var a = todo.Dequeue();
                foreach (var d in dirs)
                {
                    var b = a + d;
                    if (b.x < -79 || b.x > 79 || b.y < -49 || b.y > 49 || seen.Contains(b))
                        continue;
                    if (Vector2.Distance(w.ResolveMove(a, b), b) > .05f)
                        continue;
                    seen.Add(b);
                    todo.Enqueue(b);
                }
            }

            return seen;
        }

        public static void Run(GameRoot g)
        {
            var w = g.World;
            Check(w.Bounds.width == 160 && w.Bounds.height == 100, "地图范围160×100");
            Check(Vector2.Distance(g.Player.transform.position, ExploreWorld.LakeSpawn) < .1f, "新旅程森林出生点");
            var closed = Reach(w);
            foreach (var p in w.Points)
            {
                if (p.kind == 3 || p.kind == 1 && p.id == 2)
                    continue;
                Check(closed.Contains(Vector2Int.RoundToInt(p.pos)), "封印前可到达 " + p.title);
            }

            Check(!closed.Contains(new Vector2Int(48, 13)), "机关开启前无法进入Boss冰岛");
            Check(w.ResolveMove(new Vector2(31, 12), new Vector2(39, 12)).x < 33, "冲刺不能穿透冰桥封印");
            Check(!w.Walkable(new Vector2(30, 0)), "湖水不可通行");
            g.Save.iceBridge = true;
            g.Save.forestShortcut = true;
            var open = Reach(w);
            foreach (var p in w.Points)
                Check(open.Contains(Vector2Int.RoundToInt(p.pos)), "开启后可到达 " + p.title);
            g.Persist();
            var saved = SaveStore.Read();
            Check(saved.iceBridge && saved.forestShortcut && saved.lakeRevision == 1, "机关与地图版本存档往返");
            g.Save.iceBridge = false;
            g.Save.forestShortcut = false;
            Debug.Log("SXT_MAP_SUCCESS");
        }
    }
}
#endif
