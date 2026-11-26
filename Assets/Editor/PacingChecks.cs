// 验证路线、战斗波次、首领阶段与关卡推进的节奏。
using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Suixingtan.Editor
{
    [InitializeOnLoad]
    public static class PacingChecks
    {
        static double next;
        static int step;
        static string report;
        static bool failed;
        static PacingChecks()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (s == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool("SXT.pacing", false))
                {
                    step = 0;
                    report = "";
                    next = EditorApplication.timeSinceStartup + 3;
                    EditorApplication.update += Tick;
                }
            };
        }

        public static void Run()
        {
            foreach (string suffix in new[]{"", ".bak", ".v1-backup", ".v2-backup"})
                SessionState.SetString("SXT.pacing" + suffix, File.Exists(SaveStore.PathName + suffix) ? File.ReadAllText(SaveStore.PathName + suffix) : "");
            SessionState.SetBool("SXT.pacing", true);
            EditorApplication.isPlaying = true;
        }

        static void Check(bool b, string name)
        {
            if (!b)
                throw new Exception(name);
            report += "PASS " + name + "\n";
        }

        static void Dialog(GameRoot g)
        {
            for (int i = 0; g.DialogueOpen && i < 20; i++)
                g.ContinueDialogue();
        }

        static void SnapCamera(GameRoot g)
        {
            var c = Camera.main;
            c.GetComponent<Cinemachine.CinemachineBrain>().enabled = false;
            c.transform.position = new Vector3(g.Player.transform.position.x, g.Player.transform.position.y, -10);
            c.orthographicSize = 7.2f;
            c.aspect = 16f / 9;
        }

        static void SetPhase(GameRoot g, EnemyActor boss, int phase)
        {
            boss.phase = phase;
            boss.hp = boss.maxHp * (boss.PhaseCount - phase + .5f) / boss.PhaseCount;
            boss.state = EnemyState.Attack;
            boss.next = 0;
        }

        static void FinishBoss(GameRoot g, EnemyActor boss)
        {
            for (int i = 0; i < boss.PhaseCount; i++)
            {
                g.Battle.Damage(boss, 100000);
                if (boss.state == EnemyState.Transition)
                {
                    typeof(BattleDirector).GetField("clock", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(g.Battle, boss.transitionUntil + .01f);
                    typeof(BattleDirector).GetMethod("Tick", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(g.Battle, new object[]{boss});
                }
            }
        }

        static void Wave(GameRoot g, int id)
        {
            g.Save.storyStep = id == 0 ? 1 : 3;
            g.World.RefreshStory();
            g.Player.transform.position = g.World.RoutePosition(new Vector2(id == 0 ? -31 : 1, 0));
            SnapCamera(g);
            g.World.SpawnWave(id);
            int total = 0;
            var origins = new System.Collections.Generic.List<Vector2>();
            for (int k = 0; k < g.World.ReinforcementGroups; k++)
            {
                var alive = g.Battle.Enemies.FindAll(e => e.state != EnemyState.Dead);
                total += alive.Count;
                foreach (var enemy in alive)
                {
                    Check(g.World.CanStand(enemy.home), "spawn on walkable ground");
                    Check(Vector2.Distance(enemy.home, g.Player.transform.position) >= 3.5f, "spawn away from player");
                    var viewport = Camera.main.WorldToViewportPoint(enemy.home);
                    Check(viewport.x < 0 || viewport.x > 1 || viewport.y < 0 || viewport.y > 1, "spawn beyond viewport");
                    if (!origins.Exists(p => Vector2.Distance(p, enemy.home) < .2f))
                        origins.Add(enemy.home);
                }

                foreach (var e in alive)
                    g.Battle.Damage(e, 100000);
                if (k < g.World.ReinforcementGroups - 1)
                    Check(g.Save.storyStep == (id == 0 ? 1 : 3), "remaining reinforcements keep mainline gate closed");
                typeof(ExploreWorld).GetField("reinforcementTimer", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(g.World, 0f);
                typeof(ExploreWorld).GetMethod("TickReinforcements", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(g.World, new object[]{new Vector2(id == 0 ? -31 : 1, 0)});
            }

            Check(origins.Count >= 6, "multiple rotated spawn positions");
            Check(total == g.World.ReinforcementGroups * 3, "all finite reinforcement groups spawned");
            Check(g.Save.storyStep == (id == 0 ? 2 : 4), "final group unlocks next objective");
            Dialog(g);
        }

        static void Pattern(GameRoot g, EnemyActor boss)
        {
            var field = typeof(BattleDirector).GetField("bullets", BindingFlags.NonPublic | BindingFlags.Instance);
            var fire = typeof(BattleDirector).GetMethod("Fire", BindingFlags.NonPublic | BindingFlags.Instance);
            g.Battle.ClearProjectiles();
            boss.volley = 0;
            fire.Invoke(g.Battle, new object[]{boss});
            var bullets = (System.Collections.Generic.List<Bullet>)field.GetValue(g.Battle);
            var velocities = bullets.ConvertAll(b => b.velocity);
            Check(velocities.Count >= 14 && velocities.Count <= 80, "bounded structured volley " + boss.style + "/" + boss.phase);
            g.Battle.ClearProjectiles();
            boss.volley = 0;
            fire.Invoke(g.Battle, new object[]{boss});
            Check(bullets.Count == velocities.Count, "repeatable volley size");
            for (int i = 0; i < bullets.Count; i++)
                Check(Vector2.Distance(velocities[i], bullets[i].velocity) < .0001f, "repeatable bullet direction and speed");
            g.Battle.ClearProjectiles();
            boss.volley = 0;
            for (int beat = 0; beat < 6; beat++)
            {
                int start = bullets.Count;
                fire.Invoke(g.Battle, new object[]{boss});
                for (int j = start; j < bullets.Count; j++)
                {
                    var b = bullets[j];
                    b.go.transform.position += (Vector3)(b.velocity * (.8f + (5 - beat) * .4f));
                }
            }

            Capture(g, "pattern-" + boss.style + "-" + boss.phase, boss.go.transform.position, 7.2f);
            g.Battle.ClearProjectiles();
        }

        static bool WalkTo(GameRoot g, float destination)
        {
            float x = g.World.RouteLocal(g.Player.transform.position).x;
            int count = 0;
            while (Mathf.Abs(x - destination) > .001f && count++ < 5000)
            {
                float next = Mathf.MoveTowards(x, destination, .035f);
                var target = g.World.RoutePosition(new Vector2(next, 0));
                var actual = g.World.ResolveMove(g.Player.transform.position, target);
                g.Player.transform.position = actual;
                if (Vector2.Distance(actual, target) > .04f)
                    return false;
                x = next;
                SnapCamera(g);
                g.World.SendMessage("Update");
            }

            return count < 5000;
        }

        static void Entrance(GameRoot g, int stage)
        {
            if (stage == 0)
                g.StartGame(false);
            else
            {
                g.Save = new SaveData{stage = stage};
                g.World.Build(stage);
                g.Player.transform.position = g.World.SafeSpawn(new Vector2(-51, 0));
            }

            Check(Vector2.Distance(g.Player.transform.position, g.World.Entry) < .01f, "real start uses mapped entrance " + stage);
            Check(Vector2.Distance(g.World.SafeSpawn(new Vector2(-48.75318f, .5029973f)), g.World.Entry) < .01f, "trapped legacy coordinate repaired " + stage);
            Check(WalkTo(g, -48), "walk from entrance to friendly NPC " + stage);
            var npc = g.World.Points.Find(p => p.kind == 4 && p.id == 0);
            Check(Vector2.Distance(g.Player.transform.position, npc.pos) < 1.8f, "entrance NPC within interaction range " + stage);
            Check(!WalkTo(g, -39), "first gate blocks until dialogue " + stage);
            Check(WalkTo(g, -48), "can return to NPC before opening gate " + stage);
            g.World.Interact(npc);
            Dialog(g);
            Check(g.Save.storyStep == 1, "entrance dialogue opens first gate " + stage);
            Check(WalkTo(g, -35.5f), "walk through opened gate into first encounter " + stage);
            Check(g.Battle.Enemies.Exists(e => !e.Boss && e.state != EnemyState.Dead), "walking triggers first mob wave " + stage);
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
            File.WriteAllBytes("Logs/pacing-" + name + ".png", image.EncodeToPNG());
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
            next = EditorApplication.timeSinceStartup + 1;
            try
            {
                var g = GameRoot.I;
                g.SuppressAutoSave = true;
                g.Player.enabled = false;
                g.Battle.enabled = false;
                if (step < 6)
                {
                    int stage = step / 2;
                    if (step % 2 == 0)
                    {
                        Entrance(g, stage);
                        g.Save = new SaveData{stage = stage, storyStep = 4};
                        g.Mode = Flow.Explore;
                        g.Player.gameObject.SetActive(true);
                        g.World.Build(stage);
                        g.Player.transform.position = g.World.Entry;
                        Check(g.World.RouteLength > 150 + stage * 120, "distinct progressively longer route " + stage + " length=" + g.World.RouteLength);
                        for (float x = -50; x < 9; x += .5f)
                            Check(g.World.CanStand(g.World.RoutePosition(new Vector2(x, 0))), "route center walkable " + stage + " " + x);
                        Wave(g, 0);
                        Wave(g, 1);
                        Capture(g, "route-" + stage, g.World.RoutePosition(new Vector2(-18, 0)), 18);
                        g.Save.storyStep = 4;
                        g.Player.transform.position = new Vector2(21, 0);
                        g.World.StartBoss();
                        Dialog(g);
                        next = EditorApplication.timeSinceStartup + 2;
                    }
                    else
                    {
                        g.World.SendMessage("Update");
                        Check(g.World.BossReady, "arena arms locked=" + g.World.ArenaLocked + " mode=" + g.Mode + " dialogue=" + g.DialogueOpen + " step=" + g.Save.storyStep + " enemies=" + g.Battle.Enemies.Count);
                        var boss = g.Battle.Enemies.Find(e => e.Boss && e.state != EnemyState.Dead);
                        Check(Camera.main.GetComponent<Cinemachine.CinemachineBrain>() != null, "normal gameplay camera");
                        for (int phase = 1; phase <= boss.PhaseCount; phase++)
                        {
                            SetPhase(g, boss, phase);
                            boss.next = 0;
                            g.Battle.SendMessage("Update");
                            Check(boss.phase == phase, "boss phase transition " + phase);
                            typeof(BattleDirector).GetMethod("Fire", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(g.Battle, new object[]{boss});
                            Check(g.Battle.ActiveBullets > 0, "spell emits bullets " + phase);
                            Pattern(g, boss);
                        }

                        Capture(g, "boss-" + stage, g.Player.transform.position, 7.2f);
                        FinishBoss(g, boss);
                        Dialog(g);
                        Check(!g.World.ArenaLocked, "boss releases arena");
                    }
                }
                else if (step == 6)
                {
                    g.Save = new SaveData{stage = 2, region = 1, storyStep = 4};
                    g.World.Build(2);
                    g.Player.transform.position = new Vector2(-11, 0);
                    g.World.StartBoss();
                    Dialog(g);
                    next = EditorApplication.timeSinceStartup + 2;
                }
                else if (step == 7)
                {
                    g.World.SendMessage("Update");
                    var boss = g.Battle.Enemies.Find(e => e.Boss);
                    for (int phase = 1; phase <= boss.PhaseCount; phase++)
                    {
                        SetPhase(g, boss, phase);
                        g.Battle.SendMessage("Update");
                        typeof(BattleDirector).GetMethod("Fire", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(g.Battle, new object[]{boss});
                        Check(boss.phase == phase, "Remilia phase " + phase);
                        Pattern(g, boss);
                    }

                    GameplayVfx.Burst(g.Player.transform.position, Color.red, 20, .8f, 4);
                    Check(GameplayVfx.ActiveCount > 0 && GameplayVfx.ActiveCount <= 320, "event particles obey budget");
                    Capture(g, "roof", Vector2.zero, 7.2f);
                    Finish();
                    return;
                }

                step++;
            }
            catch (Exception e)
            {
                failed = true;
                report += "FAIL " + e;
                Finish();
            }
        }

        static void Finish()
        {
            foreach (string suffix in new[]{"", ".bak", ".v1-backup", ".v2-backup"})
            {
                var s = SessionState.GetString("SXT.pacing" + suffix, "");
                if (s != "")
                    File.WriteAllText(SaveStore.PathName + suffix, s);
                else if (File.Exists(SaveStore.PathName + suffix))
                    File.Delete(SaveStore.PathName + suffix);
            }

            File.WriteAllText("Logs/pacing-checks.txt", (failed ? "SXT_PACING_FAILED" : "SXT_PACING_SUCCESS") + "\n" + report);
            EditorApplication.update -= Tick;
            SessionState.SetBool("SXT.pacing", false);
            EditorApplication.isPlaying = false;
            EditorApplication.delayCall += () => EditorApplication.Exit(failed ? 1 : 0);
        }
    }
}
