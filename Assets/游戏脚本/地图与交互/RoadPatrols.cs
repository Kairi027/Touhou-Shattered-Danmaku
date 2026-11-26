using System.Collections.Generic;
using UnityEngine;

namespace Suixingtan
{
    public partial class ExploreWorld
    {
        bool OutdoorGateLand(Vector2 at)
        {
            Vector2 pixel = new Vector2(at.x * MapPPU + selectedData.width * .5f, selectedData.height * .5f - at.y * MapPPU);
            if (pixel.y < 390)
                return SelectedPixel(at, selectedCells);
            if (OnSceneryCollider(at, true))
                return true;
            bool moat = new Rect(65, 676, 870, 89).Contains(pixel);
            bool wall = new Rect(64, 1002, 385, 23).Contains(pixel) || new Rect(573, 1002, 365, 23).Contains(pixel);
            return !moat && !wall;
        }

        // 从期望位置投影到主路，沿路向两侧找可行位置。候选点还需与其他敌人保持距离，并能沿路迈步。
        // 沿主路向前后搜索，并尝试道路中线和两侧。候选点要能落脚、避开其他敌人，并留出移动空间。
        public bool TryRoadSpawn(Vector2 wanted, IList<Vector2> occupied, out Vector2 position)
        {
            position = wanted;
            if (selectedPath == null || selectedPath.Length < 2)
                return false;
            float along = SelectedAlong(wanted);
            int rings = Mathf.CeilToInt(selectedLength / .8f);
            for (int ring = 0; ring <= rings; ring++)
                for (int side = 0; side < (ring == 0 ? 1 : 2); side++)
                {
                    float distance = along + ring * .8f * (side == 0 ? 1 : -1);
                    if (distance < 1 || distance > selectedLength - 2)
                        continue;
                    Vector2 center = SelectedAt(distance);
                    Vector2 direction = (SelectedAt(distance + .2f) - SelectedAt(distance - .2f)).normalized;
                    Vector2 normal = Vector2.Perpendicular(direction);
                    for (int lane = 0; lane < 3; lane++)
                    {
                        Vector2 at = center + normal * (lane == 0 ? 0 : lane == 1 ? .55f : -.55f);
                        if (!Fits(at) || SelectedFatal(at))
                            continue;
                        bool clear = true;
                        foreach (var other in occupied)
                            clear &= Vector2.Distance(at, other) >= 1.1f;
                        // A valid center also needs room to take a real movement step.
                        if (!clear || Vector2.Distance(ResolveMove(at, at + direction * .55f), at) < .3f || Vector2.Distance(ResolveMove(at, at - direction * .55f), at) < .3f)
                            continue;
                        position = at;
                        return true;
                    }
                }

            return false;
        }

        void PlaceRoadPatrols()
        {
            editableColliders = root.GetComponentsInChildren<BoxCollider2D>(true);
            BuildSceneryCollisionIndex();
            var occupied = new List<Vector2>();
            foreach (var enemy in GameRoot.I.Battle.Enemies)
            {
                if (enemy.Boss || enemy.state == EnemyState.Dead)
                    continue;
                Vector2 home = enemy.go.transform.position;
                bool fits = Fits(home) && !SelectedFatal(home);
                foreach (var other in occupied)
                    fits &= Vector2.Distance(home, other) >= 1.1f;
                if (!fits && !TryRoadSpawn(home, occupied, out home))
                    throw new System.InvalidOperationException("No traversable main-road spawn in " + selectedName);
                enemy.go.transform.position = home;
                enemy.home = enemy.target = enemy.lastSeen = home;
                enemy.territory = SelectedBounds;
                enemy.awareness = Awareness.Patrol;
                enemy.patrolNext = 0;
                occupied.Add(home);
            }
        }
    }
}
