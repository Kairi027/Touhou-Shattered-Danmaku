// 根据路线和战斗进度安排增援批次，管理刷怪候选点与生成时机。
using UnityEngine;

namespace Suixingtan
{
    public partial class ExploreWorld
    {
        int activeWave = -1, groupsSpawned;
        float reinforcementTimer, furthest = -54, clearedAt, spacing;
        bool waiting, finished;
        public int ReinforcementGroups => 3 + GameRoot.I.Save.stage * 3;
        void ResetReinforcements()
        {
            activeWave = -1;
            groupsSpawned = 0;
            reinforcementTimer = 0;
            furthest = -54;
            waiting = finished = false;
        }

        void BeginReinforcements(int id)
        {
            activeWave = id;
            groupsSpawned = 1;
            waiting = finished = false;
            var cam = Camera.main;
            spacing = 1.5f * 2 * cam.orthographicSize * Mathf.Max(1, cam.aspect);
        }

        public bool ReinforcementsDone(int id) => activeWave == id && (finished || groupsSpawned >= ReinforcementGroups);
        // Candidates lie just beyond the actual camera viewport, along an already open section of road.
        // 筛选增援可用的落脚位置。
        Vector2[] SpawnPositions(int id, int batch)
        {
            var g = GameRoot.I;
            var cam = Camera.main;
            if (!cam)
                return null;
            float max = id == 0 ? -25.6f : 9.4f;
            var candidates = new System.Collections.Generic.List<Vector2>();
            float ahead = Mathf.Max(furthest, RouteLocal(g.Player.transform.position).x);
            for (float x = ahead + 64 / RouteLength * 3; x < max; x += .10f)
                for (int side = -2; side <= 2; side++)
                {
                    var logical = new Vector2(x, side * .3f);
                    var world = RoutePosition(logical);
                    if (!Fits(world) || Vector2.Distance(world, g.Player.transform.position) < 5)
                        continue;
                    Vector3 v = cam.WorldToViewportPoint(world);
                    float outside = Mathf.Max(-v.x, v.x - 1, -v.y, v.y - 1);
                    if (v.z <= 0 || outside < .045f || outside > .13f)
                        continue;
                    candidates.Add(logical);
                }

            if (candidates.Count < 3)
                return null;
            var chosen = new Vector2[3];
            int count = 0;
            int offset = (batch * 37 + g.Save.stage * 17) % candidates.Count;
            for (int k = 0; k < candidates.Count && count < 3; k++)
            {
                var logical = candidates[(k + offset) % candidates.Count];
                var world = RoutePosition(logical);
                bool spaced = true;
                for (int j = 0; j < count; j++)
                    if (Vector2.Distance(RoutePosition(chosen[j]), world) < 1.25f)
                        spaced = false;
                if (spaced)
                    chosen[count++] = logical;
            }

            return count == 3 ? chosen : null;
        }

        bool SpawnMobGroup(int id, int batch)
        {
            var positions = SpawnPositions(id, batch);
            if (positions == null)
                return false;
            foreach (var logical in positions)
            {
                var p = Add(logical, 1, id, batch == 0 ? "巡逻妖精" : "增援妖精", null);
                GameRoot.I.Battle.AddEnemy(p, GameRoot.I.Save.stage);
                var enemy = GameRoot.I.Battle.Enemies[GameRoot.I.Battle.Enemies.Count - 1];
                enemy.state = EnemyState.Entrance;
                enemy.territory = Bounds;
                enemy.memory = float.PositiveInfinity;
            }

            GameRoot.I.Battle.AlertEncounter(id);
            return true;
        }

        // 逐帧检查增援进入条件与当前波次状态。
        void TickReinforcements(Vector2 local)
        {
            furthest = Mathf.Max(furthest, local.x);
            if (activeWave < 0 || GameRoot.I.Save.storyStep != (activeWave == 0 ? 1 : 3))
                return;
            var g = GameRoot.I;
            if (g.Battle.Enemies.Exists(e => !e.summoned && e.encounter == activeWave && e.state != EnemyState.Dead))
                return;
            if (!waiting)
            {
                waiting = true;
                clearedAt = furthest;
            }

            float max = activeWave == 0 ? -25.6f : 9.4f;
            if (groupsSpawned >= ReinforcementGroups || (max - clearedAt) / 64 * RouteLength < spacing + 18 || (max - furthest) / 64 * RouteLength < 18)
            {
                finished = true;
                int id = activeWave;
                activeWave = -1;
                AdvanceStory();
                if (id == 1 && g.Save.stage == 0)
                    g.Say("灵梦", "湖岸的妖精退去了，冰桥正在凝结。");
                return;
            }

            if ((furthest - clearedAt) / 64 * RouteLength < spacing)
                return;
            if (SpawnMobGroup(activeWave, groupsSpawned))
            {
                groupsSpawned++;
                waiting = false;
            }
        }
    }
}
