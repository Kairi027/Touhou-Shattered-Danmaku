// 检查战斗行为、敌人状态及镜头和场地的交互。
using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Suixingtan.Editor
{
    [InitializeOnLoad]
    public static class CombatRevisionChecks
    {
        static CombatRevisionChecks()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (s == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool("SXT.combatRevision", false))
                    EditorApplication.delayCall += Test;
            };
        }

        public static void Run()
        {
            SessionState.SetBool("SXT.combatRevision", true);
            EditorApplication.isPlaying = true;
        }

        static int checks;
        static string report = "";
        static void Check(bool ok, string name)
        {
            if (!ok)
                throw new Exception(name);
            checks++;
            report += "PASS " + name + "\n";
        }

        static FieldInfo Field(string name) => typeof(BattleDirector).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
        static void Tick(BattleDirector b, EnemyActor e) => typeof(BattleDirector).GetMethod("Tick", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(b, new object[]{e});
        static void CameraAt(Vector2 p)
        {
            var c = Camera.main;
            c.GetComponent<Cinemachine.CinemachineBrain>().enabled = false;
            c.transform.position = new Vector3(p.x, p.y, -10);
            c.orthographicSize = 7.2f;
            c.aspect = 16f / 9;
        }

        static void Dialog(GameRoot g)
        {
            for (int i = 0; i < 30 && g.DialogueOpen; i++)
                g.ContinueDialogue();
        }

        static void Capture(string name)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            var cam = Camera.main;
            var rt = new RenderTexture(1600, 900, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var img = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            img.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            img.Apply();
            File.WriteAllBytes("Logs/combat-" + name + ".png", img.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = null;
            UnityEngine.Object.DestroyImmediate(img);
            UnityEngine.Object.DestroyImmediate(rt);
        }

        static void Test()
        {
            string saved = File.Exists(SaveStore.PathName) ? File.ReadAllText(SaveStore.PathName) : null;
            string backup = File.Exists(SaveStore.PathName + ".bak") ? File.ReadAllText(SaveStore.PathName + ".bak") : null;
            bool failed = false;
            try
            {
                var g = GameRoot.I;
                g.SuppressAutoSave = true;
                g.StartGame(false);
                g.Player.enabled = g.Battle.enabled = g.World.enabled = false;
                Dialog(g);
                var spawn = typeof(ExploreWorld).GetMethod("SpawnPositions", BindingFlags.NonPublic | BindingFlags.Instance);
                for (int stage = 0; stage < 3; stage++)
                    for (int wave = 0; wave < 2; wave++)
                    {
                        g.Save = new SaveData{stage = stage, storyStep = wave == 0 ? 1 : 3};
                        g.World.Build(stage);
                        foreach (float x in wave == 0 ? new[]{-35.5f, -33, -30, -27} : new[]{-2.5f, 0, 4, 8})
                        {
                            g.Player.transform.position = g.World.RoutePosition(new Vector2(x, 0));
                            CameraAt(g.Player.transform.position);
                            for (int batch = 0; batch < 3; batch++)
                            {
                                var points = (Vector2[])spawn.Invoke(g.World, new object[]{wave, batch});
                                Check(points != null, "edge candidates stage=" + stage + " wave=" + wave + " x=" + x + " batch=" + batch);
                                foreach (var local in points)
                                {
                                    var world = g.World.RoutePosition(local);
                                    var v = Camera.main.WorldToViewportPoint(world);
                                    Check(v.x < -.04f || v.x > 1.04f || v.y < -.04f || v.y > 1.04f, "offscreen with sprite margin");
                                    Check(g.World.CanStand(world), "walkable edge");
                                    Check(local.x < (wave == 0 ? -25 : 10), "same unlocked route");
                                }
                            }
                        }

                        g.Player.transform.position = g.World.RoutePosition(new Vector2(wave == 0 ? -31 : 1, 0));
                        CameraAt(g.Player.transform.position);
                        g.World.SpawnWave(wave);
                        Check(g.Battle.Enemies.Count == 3, "edge wave creates three enemies");
                        foreach (var e in g.Battle.Enemies)
                        {
                            Check(e.state == EnemyState.Entrance, "walking entrance state");
                            var before = e.go.transform.position;
                            Tick(g.Battle, e);
                            Check(Vector2.Distance(before, e.go.transform.position) > 0, "entrance moves toward route");
                            Check(g.Battle.ActiveBullets == 0, "entrance does not shoot");
                        }
                    }

                for (int style = 2; style <= 5; style++)
                {
                    int stage = style == 2 ? 0 : style == 3 ? 1 : 2;
                    g.Save = new SaveData{stage = stage, region = style == 5 ? 1 : 0, storyStep = 4};
                    g.Mode = Flow.Explore;
                    g.World.Build(stage);
                    g.Player.transform.position = style == 5 ? new Vector2(-11, 0) : new Vector2(21, 0);
                    g.World.StartBoss();
                    Dialog(g);
                    typeof(ExploreWorld).GetField("<BossReady>k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(g.World, true);
                    var boss = g.Battle.Enemies.Find(e => e.Boss);
                    Check(boss != null && boss.style == style, "correct boss " + style);
                    boss.awareness = Awareness.Chase;
                    int phases = style == 5 ? 5 : 4;
                    Check(boss.PhaseCount == phases, "phase count " + style);
                    for (int phase = 1; phase <= phases; phase++)
                    {
                        Check(boss.phase == phase, "phase order " + style + "/" + phase);
                        boss.state = EnemyState.Attack;
                        g.Player.transform.position = (Vector2)boss.go.transform.position + Vector2.left * 5;
                        Vector2 before = boss.go.transform.position;
                        Tick(g.Battle, boss);
                        Check(phase == 1 ? Vector2.Distance(before, boss.go.transform.position) < .0001f : Vector2.Distance(before, boss.go.transform.position) > 0, "phase pursuit " + style + "/" + phase);
                        CameraAt(boss.go.transform.position);
                        g.Battle.ClearProjectiles();
                        boss.volley = 0;
                        typeof(BattleDirector).GetMethod("Fire", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(g.Battle, new object[]{boss});
                        var bullets = (System.Collections.Generic.List<Bullet>)Field("bullets").GetValue(g.Battle);
                        Check(bullets.Count >= 30 && bullets.Count <= 80, "pattern budget " + style + "/" + phase);
                        var velocities = bullets.ConvertAll(b => b.velocity);
                        foreach (var b in bullets)
                            Check(b.radius >= .12f && b.radius <= .17f, "larger bullets with fair core");
                        g.Battle.ClearProjectiles();
                        boss.volley = 0;
                        typeof(BattleDirector).GetMethod("Fire", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(g.Battle, new object[]{boss});
                        Check(bullets.Count == velocities.Count, "repeatable count");
                        for (int i = 0; i < bullets.Count; i++)
                            Check(Vector2.Distance(bullets[i].velocity, velocities[i]) < .0001f, "repeatable direction");
                        g.Battle.ClearProjectiles();
                        boss.volley = 0;
                        for (int beat = 0; beat < 4; beat++)
                        {
                            int first = bullets.Count;
                            typeof(BattleDirector).GetMethod("Fire", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(g.Battle, new object[]{boss});
                            for (int j = first; j < bullets.Count; j++)
                                bullets[j].go.transform.position += (Vector3)(bullets[j].velocity * (.9f + (3 - beat) * .65f));
                        }

                        Capture("boss-" + style + "-phase-" + phase);
                        g.Battle.Damage(boss, 999999);
                        if (phase < phases)
                        {
                            float hp = boss.maxHp * (phases - phase) / phases;
                            Check(Mathf.Abs(boss.hp - hp) < .01f, "damage clamps to phase boundary");
                            Check(boss.phase == phase + 1 && boss.state == EnemyState.Transition, "one phase per hit");
                            float locked = boss.hp;
                            g.Battle.Damage(boss, 999999);
                            g.Battle.Spell();
                            Check(boss.hp == locked, "all damage locked");
                            Check(g.Battle.ActiveBullets == 0, "transition clears hostile bullets");
                            before = boss.go.transform.position;
                            Tick(g.Battle, boss);
                            Check(Vector2.Distance(before, boss.go.transform.position) < .0001f, "transition cannot pursue");
                            Field("clock").SetValue(g.Battle, boss.transitionUntil + .01f);
                            Tick(g.Battle, boss);
                            Check(boss.state != EnemyState.Transition, "transition unlocks");
                        }
                        else
                            Check(boss.state == EnemyState.Dead, "only final phase can die");
                    }
                }
            }
            catch (Exception e)
            {
                failed = true;
                report += "FAIL " + e;
                Debug.LogException(e);
            }
            finally
            {
                if (saved != null)
                    File.WriteAllText(SaveStore.PathName, saved);
                else if (File.Exists(SaveStore.PathName))
                    File.Delete(SaveStore.PathName);
                if (backup != null)
                    File.WriteAllText(SaveStore.PathName + ".bak", backup);
                else if (File.Exists(SaveStore.PathName + ".bak"))
                    File.Delete(SaveStore.PathName + ".bak");
                SessionState.SetBool("SXT.combatRevision", false);
                Time.timeScale = 1;
                string status = failed ? "SXT_COMBAT_REVISION_FAILED" : "SXT_COMBAT_REVISION_SUCCESS";
                File.WriteAllText("Logs/combat-revision-checks.txt", status + " checks=" + checks + "\n" + report);
                Debug.Log(status + " checks=" + checks);
                EditorApplication.Exit(failed ? 1 : 0);
            }
        }
    }
}
