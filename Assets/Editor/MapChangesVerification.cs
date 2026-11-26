// 从 Unity 编辑器验证新版地图的服务路线、巡逻和雷光。
using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Suixingtan.Editor
{
    [InitializeOnLoad]
    static class MapChangesVerification
    {
        static MapChangesVerification()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool("SXT.mapChanges", false))
                    EditorApplication.update += VerifyWhenReady;
            };
        }

        [MenuItem("东方碎星谭/检查新版巡逻与雷光")]
        static void Start()
        {
            SessionState.SetBool("SXT.mapChanges", true);
            EditorApplication.isPlaying = true;
        }

        static void Check(bool condition, string label)
        {
            if (!condition)
                throw new Exception(label);
            Debug.Log("SXT_MAP_CHANGES_PASS " + label);
        }

        static void CheckServiceRoutes(ExploreWorld world)
        {
            const float step = .45f;
            var queue = new System.Collections.Generic.Queue<Vector2Int>();
            var reached = new System.Collections.Generic.HashSet<Vector2Int>{Vector2Int.zero};
            var directions = new[]{Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right};
            queue.Enqueue(Vector2Int.zero);
            while (queue.Count > 0)
            {
                var cell = queue.Dequeue();
                Vector2 from = world.Entry + (Vector2)cell * step;
                foreach (var direction in directions)
                {
                    var next = cell + direction;
                    if (reached.Contains(next))
                        continue;
                    Vector2 to = world.Entry + (Vector2)next * step;
                    if (!world.Bounds.Contains(to) || world.SelectedFatal(to) || Vector2.Distance(world.ResolveMove(from, to), to) > .01f)
                        continue;
                    reached.Add(next);
                    queue.Enqueue(next);
                }
            }

            var game = GameRoot.I;
            var tick = typeof(ExploreWorld).GetMethod("TickSelectedMap", BindingFlags.Instance | BindingFlags.NonPublic);
            void Visit(Vector2 position)
            {
                game.Player.transform.position = position;
                tick.Invoke(world, null);
            }

            foreach (var service in world.Points.Where(p => p.kind == 0 || p.kind == 5))
            {
                bool house = service.go.transform.Find("外观");
                var reachable = reached.Select(cell => world.Entry + (Vector2)cell * step);
                Vector2 wanted = service.pos + Vector2.down * .75f;
                if (house)
                {
                    float side = service.pos.x > world.Entry.x ? -1 : 1;
                    wanted = service.pos + new Vector2(side * 2.4f, -.15f);
                }

                var range = typeof(ExploreWorld).GetMethod("ServiceDistance", BindingFlags.Static | BindingFlags.NonPublic);
                var approach = reachable.Where(at => (float)range.Invoke(null, new object[]{service, at}) < 1f).OrderBy(at => Vector2.Distance(at, wanted)).First();
                Check(!service.go.GetComponentsInChildren<TextMesh>(true).Any(label => label.GetComponent<MeshRenderer>().enabled), "no service label " + world.SelectedName + " " + service.kind);
                bool Open() => service.kind == 5 ? game.ShopOpen : game.UpgradeOpen;
                void Close()
                {
                    game.Items.Close();
                    game.UpgradeOpen = false;
                }

                Visit(approach);
                Check(Open(), "service opens from nearby walkable ground " + world.SelectedName + " " + service.kind);
                Close();
                Visit(approach);
                Check(!Open(), "service stays closed " + world.SelectedName + " " + service.kind);
                Vector2 outside = service.pos + Vector2.down * 1.1f;
                Visit(outside);
                Check(!Open(), "service stays closed just outside trigger " + world.SelectedName + " " + service.kind);
                Visit(approach);
                Check(Open(), "service rearms just outside trigger " + world.SelectedName + " " + service.kind);
                Close();
                var away = reached.Select(cell => world.Entry + (Vector2)cell * step).First(at => world.Points.Where(p => p.kind == 0 || p.kind == 5).All(p => Vector2.Distance(p.pos, at) > 6) && !world.Arena.Contains(at));
                Visit(away);
                Visit(approach);
                Check(Open(), "service reopens " + world.SelectedName + " " + service.kind);
                Close();
                Visit(away);
            }

            game.Player.transform.position = world.Entry;
        }

        static void VerifyWhenReady()
        {
            if (!EditorApplication.isPlaying)
                return;
            EditorApplication.update -= VerifyWhenReady;
            try
            {
                SaveStore.PreviewReadOnly = true;
                if (!GameRoot.I)
                    new GameObject("Map Test Root").AddComponent<GameRoot>();
                var game = GameRoot.I;
                game.StartGame(false);
                var world = game.World;
                var battle = game.Battle;
                var flags = BindingFlags.NonPublic | BindingFlags.Instance;
                int[] stages = {0, 1, 2, 2, 2, 2, 2}, regions = {0, 0, 0, 2, 3, 4, 1}, counts = {24, 36, 28, 0, 24, 0, 0};
                for (int i = 0; i < stages.Length; i++)
                {
                    game.Save = new SaveData{stage = stages[i], region = regions[i]};
                    world.Build(stages[i]);
                    game.Player.transform.position = world.Entry;
                    CheckServiceRoutes(world);
                    var mobs = battle.Enemies.Where(e => !e.Boss).ToArray();
                    Check(mobs.Length == counts[i] && mobs.All(e => e.go.activeInHierarchy && world.CanStand(e.home)), world.SelectedName + " visible patrols on walkable ground");
                    if (mobs.Length > 0)
                    {
                        var mob = mobs[0];
                        var tick = typeof(BattleDirector).GetMethod("Tick", flags);
                        game.Player.transform.position = mob.go.transform.position;
                        Check(mob.territory.width == 14 && mob.territory.height == 14, "fixed patrol bounds " + world.SelectedName);
                        Vector2 home = mob.home;
                        Vector2[] nearby = {Vector2.up, Vector2.right, Vector2.down, Vector2.left};
                        var direction = nearby.FirstOrDefault(d => world.HasLineOfSight(home, home + d));
                        Check(direction != Vector2.zero, "patrol has clear sight direction " + world.SelectedName);
                        mob.facing = direction;
                        game.Player.transform.position = home + direction;
                        tick.Invoke(battle, new object[]{mob});
                        Check(mob.awareness == Awareness.Chase, "patrol spots player " + world.SelectedName);
                        game.Player.transform.position = world.Entry;
                        mob.awareness = Awareness.Patrol;
                    }

                    var boss = battle.Enemies.Find(e => e.Boss);
                    if (boss != null)
                    {
                        Check(boss.go.activeInHierarchy && world.CanStand(boss.home) && battle.ActiveBoss == null, world.SelectedName + " boss visible before combat");
                        world.StartBoss();
                        Check(!world.ArenaLocked, world.SelectedName + " boss cannot start from map entry");
                        game.Player.transform.position = world.Arena.center;
                        world.StartBoss();
                        Check(world.ArenaLocked && battle.ActiveBoss == null, world.SelectedName + " boss intro starts inside arena");
                        while (game.DialogueOpen)
                            game.ContinueDialogue();
                        Check(battle.ActiveBoss == boss, world.SelectedName + " existing boss enters combat");
                    }

                    if (world.SelectedName == "floor2")
                    {
                        var shop = world.Points.Single(p => p.kind == 5);
                        var save = world.Points.Single(p => p.kind == 0);
                        Check(shop.pos.y < save.pos.y && world.CanStand(shop.pos) && world.CanStand(save.pos), "library interaction points on walkable ground");
                        Check(shop.go.GetComponentsInChildren<SpriteRenderer>().Length == 0 && save.go.GetComponentsInChildren<SpriteRenderer>().Length == 0, "library services use existing rooms");
                        var open = typeof(ExploreWorld).GetMethod("TryOpenNearbyService", flags);
                        bool Approach(Vector2 at)
                        {
                            game.Player.transform.position = at;
                            return (bool)open.Invoke(world, new object[]{at});
                        }

                        Check(!Approach(shop.pos + Vector2.right * 1.2f), "shop stays closed outside its close approach range");
                        Check(Approach(shop.pos) && game.ShopOpen, "lower library opens shop on approach");
                        game.Items.Close();
                        Check(!Approach(shop.pos) && !game.ShopOpen, "shop stays closed until player leaves");
                        Approach(world.Entry);
                        Check(Approach(shop.pos) && game.ShopOpen, "shop reopens on return");
                        game.Items.Close();
                        Check(Approach(save.pos) && game.UpgradeOpen, "upper library opens save service on approach");
                        game.UpgradeOpen = false;
                        Check(!Approach(save.pos) && !game.UpgradeOpen, "save service stays closed while nearby");
                    }

                    if (world.SelectedName == "stairs")
                    {
                        var thunder = typeof(ExploreWorld).GetField("selectedThunder", flags);
                        var update = typeof(ExploreWorld).GetMethod("UpdateStairLighting", flags);
                        var beam = (SpriteRenderer)typeof(ExploreWorld).GetField("stairBeams", flags).GetValue(world);
                        var player = game.Player.GetComponent<SpriteRenderer>();
                        var bossRenderer = boss.go.GetComponent<SpriteRenderer>();
                        thunder.SetValue(world, Time.time);
                        update.Invoke(world, null);
                        Check(beam.enabled && beam.color.a > .99f && player.color.r > .99f && bossRenderer.color.r > .99f, "thunder peak");
                        thunder = typeof(ExploreWorld).GetField("thunderStarted", flags);
                        thunder.SetValue(world, Time.time - 2f);
                        update.Invoke(world, null);
                        Check(beam.enabled && beam.color.a < .5f && player.color.r < .8f && bossRenderer.color.r < .8f, "window beams and actors fade");
                        thunder.SetValue(world, Time.time - 6f);
                        update.Invoke(world, null);
                        Check(!beam.enabled && player.color.r < .5f && bossRenderer.color.r < .5f, "no window beams between strikes");
                    }
                }

                Debug.Log("SXT_MAP_CHANGES_SUCCESS");
            }
            catch (Exception error)
            {
                Debug.LogException(error);
            }
            finally
            {
                SessionState.SetBool("SXT.mapChanges", false);
                EditorApplication.isPlaying = false;
            }
        }
    }
}
