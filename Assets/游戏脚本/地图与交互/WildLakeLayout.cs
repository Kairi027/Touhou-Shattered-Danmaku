// 保留早期开放式雾之湖地图布局，包括野外波次、封印和地形规则。
using UnityEngine;

namespace Suixingtan
{
    public partial class ExploreWorld
    {
        public bool WildLake => GameRoot.I.Save.stage == 0;
        public string WildObjective => GameRoot.I.Save.storyStep == 0 ? "向北前进，与森林入口的小妖精交谈" : GameRoot.I.Save.storyStep <= 4 ? "沿东北森林、东侧山谷、西北平原前进，清除妖精" : GameRoot.I.Save.storyStep == 5 ? "穿过江桥，沿融化的冰面前进" : "踏上大冰面，面对琪露诺";
        Vector2 WildSafeSpawn(Vector2 p) => WildLand(p) && !WildSolid(p) ? p : new Vector2(-78, -52);
        string WildRegion(Vector2 p) => p.y > 35 ? "冰湖" : p.x > 5 && p.y > 5 ? "山谷" : p.x < -35 && p.y > 0 ? "森林" : p.x < -20 ? "平原" : "江桥与冰面";
        bool WildLand(Vector2 p)
        {
            return new Rect(-90, -58, 28, 55).Contains(p) || new Rect(-70, -35, 70, 16).Contains(p) || new Rect(-4, -2, 34, 42).Contains(p) || new Rect(-35, 7, 30, 18).Contains(p) || new Rect(28, 20, 18, 12).Contains(p) || new Rect(8, 30, 42, 16).Contains(p) || new Rect(35, 20, 18, 10).Contains(p);
        }

        public bool FatalGround(Vector2 p)
        {
            if (SelectedMap)
                return SelectedFatal(p);
            return WildLake && p.x > 5 && p.y > 5 && p.y < 20 && !new Rect(9, 7, 24, 5).Contains(p);
        }

        bool WildSolid(Vector2 p)
        {
            var s = GameRoot.I.Save.storyStep;
            if ((p.x > 5 && p.y > 5 && p.y < 20) && !new Rect(9, 7, 24, 5).Contains(p))
                return true;
            if (s < 5 && new Rect(8, 26, 20, 2).Contains(p))
                return true;
            return false;
        }

        int WildTile(Vector2 p)
        {
            if (p.y > 30)
                return 6;
            if (p.x > 5 && p.y > 5)
                return 3;
            if (p.x < -35)
                return 1;
            return 0;
        }

        Color32 WildShade(Vector2 p, Color32 c)
        {
            if (p.x > 5 && p.y > 5 && p.y < 20)
            {
                c.r = (byte)(c.r * .58f);
                c.g = (byte)(c.g * .58f);
                c.b = (byte)(c.b * .62f);
            }

            return c;
        }

        void BuildWildLake()
        {
            route.Clear();
            route.Add(new Rect(-90, -58, 28, 55));
            route.Add(new Rect(-70, -35, 70, 16));
            route.Add(new Rect(-4, -2, 34, 42));
            route.Add(new Rect(-35, 7, 30, 18));
            route.Add(new Rect(28, 20, 18, 12));
            route.Add(new Rect(8, 30, 42, 16));
            route.Add(new Rect(35, 20, 18, 10));
            Decor("森林树木", "pine", new Vector2(-62, -12), new Vector2(4, 5));
            Decor("森林树木", "oak", new Vector2(-48, -4), new Vector2(4, 5));
            Decor("山峦阴影", "rock", new Vector2(12, 15), new Vector2(8, 5));
            Decor("山峦阴影", "rock", new Vector2(25, 20), new Vector2(7, 5));
            Decor("平原岩石", "rock", new Vector2(-20, 15), new Vector2(3, 2));
            Decor("平原灌木", "tuft", new Vector2(-8, 8), new Vector2(2, 1));
            for (int i = 0; i < 5; i++)
                Decor("森林树木", i % 2 == 0 ? "oak" : "pine", new Vector2(-78 + i * 7, -23 + (i % 3) * 7), new Vector2(3.5f, 4));
            Add(new Vector2(-78, -48), 4, 0, "森林入口小妖精", null);
            Add(new Vector2(-76, -51), 0, 0, "野外营地", "route-rest");
            bridge = Art("江桥", "route-stone", new Vector2(34, 25), new Vector2(10, 3), 600);
            water = Art("江水", "route-water", new Vector2(34, 17), new Vector2(32, 7), -1);
            Art("大冰面", "ice-floor", new Vector2(28, 38), new Vector2(42, 14), -2);
            for (int i = 0; i < 4; i++)
                Add(new Vector2(-57 + i * 8, -24 + i * 2), 1, 0, "森林第" + (i + 1) + "波", null);
        }

        void RefreshWildGates()
        {
        }

        void TickWildLake()
        {
            var g = GameRoot.I;
            if (g.Mode != Flow.Explore || g.Paused || g.DialogueOpen || g.UpgradeOpen || g.MapOpen || g.ItemOpen)
                return;
            var p = g.Player.transform.position;
            int step = g.Save.storyStep;
            if (step == 1 && g.Save.wildWaves < 4 && !waveSpawned && p.x > -58 + g.Save.wildWaves * 5)
            {
                SpawnWildWave(g.Save.wildWaves);
            }

            if (step == 2 && g.Save.wildWaves < 7 && !waveSpawned && p.x > 8 + (g.Save.wildWaves - 4) * 5)
            {
                SpawnWildWave(g.Save.wildWaves);
            }

            if (step == 3 && g.Save.wildWaves < 8 && !waveSpawned && p.x < -18)
            {
                SpawnWildWave(g.Save.wildWaves);
            }

            if (step == 4 && p.x > 25 && !bossSpawned)
            {
                StartBoss();
            }
        }

        void SpawnWildWave(int number)
        {
            waveSpawned = true;
            int id = number < 4 ? 0 : 1;
            float x = number < 4 ? -54 + number * 7 : number < 7 ? 10 + (number - 4) * 5 : -22;
            float y = number < 4 ? -22 + number * 4 : number < 7 ? 10 + (number - 4) * 5 : 14;
            for (int i = 0; i < 3; i++)
            {
                var q = new Vector2(x + i * 1.3f, y + i * .8f);
                var point = Add(q, 1, id, "野外妖精", null);
                GameRoot.I.Battle.AddEnemy(point, 0);
            }

            GameRoot.I.Battle.AlertEncounter(id);
        }

        void WildWaveCleared()
        {
            var g = GameRoot.I;
            g.Save.wildWaves++;
            waveSpawned = false;
            if (g.Save.wildWaves == 4 || g.Save.wildWaves == 7 || g.Save.wildWaves == 8)
            {
                g.Save.storyStep++;
            }

            g.Persist();
        }

        void ResetWildLake()
        {
        }
    }
}
