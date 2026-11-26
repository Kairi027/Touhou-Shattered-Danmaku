// 验证线性剧情的对白、遭遇、区域切换及首领流程。
using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Suixingtan.Editor
{
    [InitializeOnLoad]
    public static class LinearStoryChecks
    {
        static double next;
        static int step;
        static bool failed;
        static string report = "";
        static LinearStoryChecks()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool("SXT.linear", false))
                {
                    next = EditorApplication.timeSinceStartup + 3;
                    step = 0;
                    report = "";
                    failed = false;
                    EditorApplication.update += Tick;
                }
            };
        }

        public static void Run()
        {
            foreach (var suffix in new[]{"", ".bak", ".v1-backup"})
                SessionState.SetString("SXT.linear.save" + suffix, File.Exists(SaveStore.PathName + suffix) ? File.ReadAllText(SaveStore.PathName + suffix) : "");
            SessionState.SetBool("SXT.linear", true);
            EditorApplication.isPlaying = true;
        }

        static void Check(bool ok, string name)
        {
            if (!ok)
                throw new Exception(name);
            report += "PASS " + name + "\n";
            Debug.Log("SXT_LINEAR_PASS " + name);
        }

        static void Dialog(GameRoot g)
        {
            int n = 0;
            while (g.DialogueOpen && n++ < 20)
                g.ContinueDialogue();
            Check(!g.DialogueOpen, "dialogue completion");
        }

        static HashSet<Vector2Int> Reach(ExploreWorld w, Vector2 entry)
        {
            var first = Vector2Int.RoundToInt(entry * 2);
            var visited = new HashSet<Vector2Int>{first};
            var q = new Queue<Vector2Int>();
            q.Enqueue(first);
            while (q.Count > 0)
            {
                var p = q.Dequeue();
                foreach (var d in new[]{Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down})
                {
                    var n = p + d;
                    var a = (Vector2)p / 2;
                    var b = (Vector2)n / 2;
                    if (visited.Contains(n) || !w.Bounds.Contains(b) || Vector2.Distance(w.ResolveMove(a, b), b) > .01f)
                        continue;
                    visited.Add(n);
                    q.Enqueue(n);
                }
            }

            return visited;
        }

        static void Progress(GameRoot g, int stage)
        {
            g.Save = new SaveData{stage = stage};
            g.World.Build(stage);
            g.Player.transform.position = g.World.Entry;
            var w = g.World;
            Check(g.Battle.Enemies.Count == 0, "stage " + stage + " future enemies absent");
            var visited = Reach(w, w.Entry);
            Check(!visited.Contains(new Vector2Int(-39 * 2, 0)), "initial NPC gate cannot be bypassed");
            w.Interact(w.Points.Find(p => p.kind == 4 && p.id == 1));
            Check(!g.DialogueOpen && g.Save.storyStep == 0, "second NPC cannot skip story");
            w.Interact(w.Points.Find(p => p.kind == 4 && p.id == 0));
            Check(g.Save.storyStep == 0 && g.DialogueOpen, "NPC advances only after dialogue");
            Dialog(g);
            Check(g.Save.storyStep == 1, "first NPC unlocks first fight");
            w.StartBoss();
            Check(!w.ArenaLocked && g.Battle.Enemies.Count == 0, "boss cannot be started early");
            w.SpawnWave(0);
            Check(g.Battle.Enemies.Count == 3, "finite wave has three enemies");
            g.Battle.Damage(g.Battle.Enemies[0], 10000);
            Check(g.Save.storyStep == 1, "partial wave does not unlock gate");
            foreach (var e in g.Battle.Enemies.ToArray())
                g.Battle.Damage(e, 10000);
            Check(g.Save.storyStep == 2, "whole wave unlocks NPC2");
            visited = Reach(w, w.Entry);
            Check(visited.Contains(new Vector2Int(-23 * 2, 11 * 2)), "reward branch reachable");
            Check(!visited.Contains(new Vector2Int(-7 * 2, 0)), "reward branch cannot bypass NPC2");
            w.Interact(w.Points.Find(p => p.kind == 4 && p.id == 1));
            Dialog(g);
            Check(g.Save.storyStep == 3, "second NPC unlocks wave2");
            w.SpawnWave(1);
            foreach (var e in g.Battle.Enemies.ToArray())
                g.Battle.Damage(e, 10000);
            Dialog(g);
            Check(g.Save.storyStep == 4, "second wave unlocks boss path");
            visited = Reach(w, w.Entry);
            Check(visited.Contains(new Vector2Int(21 * 2, 0)), "arena approach reachable");
            Check(!visited.Contains(new Vector2Int(49 * 2, 0)), "exit locked before boss");
            g.Player.transform.position = new Vector2(21, 0);
            w.StartBoss();
            var boss = g.Battle.Enemies.Find(e => e.Boss && e.state != EnemyState.Dead);
            Check(boss != null && w.ArenaLocked && !w.BossReady, "arena locks before boss activation");
            float hp = boss.hp;
            g.Battle.Damage(boss, 1000);
            Check(boss.hp == hp, "boss immune before boundary introduction");
            g.Persist();
            var save = SaveStore.Read();
            Check(save.storyStep == 4 && save.x == 14, "boss checkpoint stored outside arena");
            Dialog(g);
        }

        static void Boss(GameRoot g, int stage)
        {
            var w = g.World;
            Check(w.BossReady, "boss armed after boundary presentation");
            Check(!w.CanStand(w.Arena.center + Vector2.right * 30), "player and enemies cannot leave arena");
            Check(w.ResolveMove(g.Player.transform.position, w.Arena.center + Vector2.left * 100).x >= w.Arena.xMin, "dash cannot escape arena");
            Check(w.ProjectileBlocked(w.Arena.center, w.Arena.center + Vector2.up * 30), "projectiles stop at arena boundary");
            var e = g.Battle.Enemies.Find(x => x.Boss && x.state != EnemyState.Dead);
            float before = e.hp;
            g.Battle.Emit(e.go.transform.position, Vector2.zero, true, 2, Color.white, .16f);
            g.Battle.SendMessage("Update");
            Check(e.hp < before, "friendly projectile collision damages armed boss");
            g.Player.transform.position = new Vector2(w.Arena.xMin + 1, w.Arena.yMin + 1);
            e.memory = -100;
            e.awareness = Awareness.Return;
            g.Battle.SendMessage("Update");
            Check(e.awareness == Awareness.Chase, "boss never disengages in arena");
            g.Defeat();
            g.Retry();
            Check(!w.ArenaLocked && Vector2.Distance(g.Player.transform.position, w.BossCheckpoint) < .01f && g.Player.HP == g.Player.MaxHP, "retry preserves mainline and restores boss checkpoint");
            Check(g.Battle.Enemies.Count == 0, "retry does not respawn cleared waves");
            g.Player.transform.position = w.IsRoof ? new Vector2(-11, 0) : new Vector2(21, 0);
            w.StartBoss();
            Check(g.Save.bossIntroSeen, "retry remembers seen boss intro");
            Dialog(g);
        }

        static void Victory(GameRoot g, int stage)
        {
            var w = g.World;
            var e = g.Battle.Enemies.Find(x => x.Boss && x.state != EnemyState.Dead);
            Check(w.BossReady, "retry arena armed");
            g.Battle.Emit(e.home, Vector2.one, false, 1, Color.red, .1f);
            g.Battle.Damage(e, 10000);
            Check(g.Save.storyStep == 5 && !w.ArenaLocked && g.Battle.ActiveBullets == 0, "victory clears bullets and opens arena");
            Dialog(g);
            if (stage == 1)
            {
                Check(w.CanStand(new Vector2(36, 9)) && !w.CanStand(new Vector2(30, 8)), "castle doorway open but facade remains solid");
            }

            if (stage == 2 && !w.IsRoof)
                Check(w.CanStand(new Vector2(49, 0)), "stairs unlock only after Sakuya");
        }

        static void Capture(GameRoot g, string name, Vector2 center, float size)
        {
            var cam = Camera.main;
            var brain = cam.GetComponent<Cinemachine.CinemachineBrain>();
            brain.enabled = false;
            cam.transform.position = new Vector3(center.x, center.y, -10);
            cam.orthographicSize = size;
            cam.aspect = 16f / 9;
            var rt = new RenderTexture(1600, 900, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            image.Apply();
            File.WriteAllBytes("Logs/linear-" + name + ".png", image.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = null;
            UnityEngine.Object.Destroy(image);
            UnityEngine.Object.Destroy(rt);
            brain.enabled = true;
        }

        static void Tick()
        {
            if (EditorApplication.timeSinceStartup < next)
                return;
            next = EditorApplication.timeSinceStartup + 1.2;
            try
            {
                var g = GameRoot.I;
                g.SuppressAutoSave = true;
                g.Player.enabled = false;
                g.Battle.enabled = false;
                switch (step++)
                {
                    case 0:
                        g.StartGame(false);
                        Check(g.Save.version == 2, "new story save version");
                        var old = new SaveData{version = 1, stage = 1, healthLevel = 2, spellLevel = 1, stars = 7, x = 32, y = 3};
                        old.cleared[6] = true;
                        SaveStore.Write(old);
                        var migrated = SaveStore.Read();
                        Check(migrated.version == 2 && migrated.storyStep == 0 && migrated.x == -51 && !migrated.cleared[6] && migrated.healthLevel == 2 && migrated.stars == 7 && File.Exists(SaveStore.PathName + ".v1-backup"), "legacy migration preserves upgrades and backs up original");
                        Progress(g, 0);
                        break;
                    case 1:
                        Capture(g, "ice-boss", g.World.Arena.center, 10.5f);
                        Boss(g, 0);
                        break;
                    case 2:
                        Victory(g, 0);
                        g.Player.transform.position = new Vector2(49, 0);
                        g.World.SendMessage("Update");
                        Check(g.Save.stage == 1, "lake exit advances to castle");
                        Dialog(g);
                        Progress(g, 1);
                        break;
                    case 3:
                        Capture(g, "castle-gate", new Vector2(30, 6), 15);
                        Boss(g, 1);
                        break;
                    case 4:
                        Victory(g, 1);
                        next += 1.2;
                        break;
                    case 5:
                        g.Player.transform.position = new Vector2(36, 10);
                        g.World.SendMessage("Update");
                        Check(g.Save.stage == 2 && g.Save.region == 0, "castle door enters corridor after opening animation");
                        Dialog(g);
                        Progress(g, 2);
                        break;
                    case 6:
                        Capture(g, "corridor", new Vector2(27, 1), 11);
                        Boss(g, 2);
                        break;
                    case 7:
                        Victory(g, 2);
                        g.Player.transform.position = new Vector2(49, 0);
                        g.World.SendMessage("Update");
                        break;
                    case 8:
                        Check(g.Save.stage == 2 && g.Save.region == 1 && g.Save.storyStep == 4 && !g.World.Transitioning, "stairs fade to roof without skipping final boss");
                        Dialog(g);
                        g.Persist();
                        var roofSave = SaveStore.Read();
                        Check(roofSave.stage == 2 && roofSave.region == 1 && roofSave.storyStep == 4, "roof region and checkpoint persist");
                        Check(g.World.CanStand(Vector2.zero) && g.World.CanStand(new Vector2(6, 3)), "roof shallow water remains walkable");
                        g.Player.transform.position = new Vector2(-11, 0);
                        g.World.StartBoss();
                        Dialog(g);
                        break;
                    case 9:
                        Capture(g, "blood-moon", new Vector2(0, 3), 16);
                        Boss(g, 2);
                        break;
                    case 10:
                        Victory(g, 2);
                        Check(g.Mode == Flow.Ending, "final boss dialogue leads to ending");
                        Finish();
                        break;
                }
            }
            catch (Exception e)
            {
                failed = true;
                report += "FAIL " + e;
                Debug.LogException(e);
                Finish();
            }
        }

        static void Finish()
        {
            foreach (var suffix in new[]{"", ".bak", ".v1-backup"})
            {
                var saved = SessionState.GetString("SXT.linear.save" + suffix, "");
                if (saved != "")
                    File.WriteAllText(SaveStore.PathName + suffix, saved);
                else if (File.Exists(SaveStore.PathName + suffix))
                    File.Delete(SaveStore.PathName + suffix);
            }

            File.WriteAllText("Logs/linear-checks.txt", (failed ? "SXT_LINEAR_FAILED" : "SXT_LINEAR_SUCCESS") + "\n" + report);
            SessionState.SetBool("SXT.linear", false);
            EditorApplication.update -= Tick;
            EditorApplication.isPlaying = false;
            EditorApplication.delayCall += () => EditorApplication.Exit(failed ? 1 : 0);
        }
    }
}
