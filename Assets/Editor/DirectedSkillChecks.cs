// 检查首领定向技能的运行状态与弹道行为。
using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Suixingtan.Editor
{
    [InitializeOnLoad]
    public static class DirectedSkillChecks
    {
        static int count;
        static string report = "";
        static DirectedSkillChecks()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (s == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool("SXT.directed", false))
                    EditorApplication.delayCall += Test;
            };
        }

        public static void Run()
        {
            SessionState.SetBool("SXT.directed", true);
            EditorApplication.isPlaying = true;
        }

        static void Check(bool b, string s)
        {
            if (!b)
                throw new Exception(s);
            count++;
            report += "PASS " + s + "\n";
        }

        static object Call(object o, string s, params object[] args) => o.GetType().GetMethod(s, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(o, args);
        static void Set(object o, string s, object v) => o.GetType().GetField(s, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(o, v);
        static void Test()
        {
            string saved = File.Exists(SaveStore.PathName) ? File.ReadAllText(SaveStore.PathName) : null;
            string bak = File.Exists(SaveStore.PathName + ".bak") ? File.ReadAllText(SaveStore.PathName + ".bak") : null;
            bool fail = false;
            try
            {
                var g = GameRoot.I;
                g.SuppressAutoSave = true;
                g.StartGame(false);
                g.Player.enabled = g.World.enabled = g.Battle.enabled = false;
                for (int style = 2; style <= 5; style++)
                {
                    g.Save = new SaveData{stage = style == 2 ? 0 : style == 3 ? 1 : 2, region = style == 5 ? 1 : 0, storyStep = 4};
                    g.World.Build(g.Save.stage);
                    g.World.StartBoss();
                    while (g.DialogueOpen)
                        g.ContinueDialogue();
                    typeof(ExploreWorld).GetField("<BossReady>k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(g.World, true);
                    var e = g.Battle.Enemies.Find(x => x.Boss);
                    g.Player.transform.position = (Vector2)e.go.transform.position + Vector2.left * 5;
                    Check(e.PhaseCount == (style == 5 ? 5 : 4), "retained phase count");
                    for (int phase = 2; phase <= e.PhaseCount; phase++)
                    {
                        e.phase = phase;
                        e.state = EnemyState.Attack;
                        var cycle = (BossSkill[])Call(g.Battle, "SkillCycle", e);
                        Check(cycle[0] == BossSkill.Burst && cycle[1] == BossSkill.Fan, "base directed cycle");
                        foreach (var skill in cycle)
                        {
                            g.Player.ResetVitals();
                            g.Battle.ClearProjectiles();
                            e.skill = skill;
                            e.skillAt = 0;
                            e.skillShots = 0;
                            e.skillAim = Vector2.left;
                            Set(g.Battle, "clock", 0f);
                            Call(g.Battle, "TickBossSkill", e);
                            Check(e.skill == skill || e.skill == BossSkill.None, "skill begins " + style + "/" + phase + "/" + skill);
                            if (skill == BossSkill.TimeStop)
                            {
                                Set(g.Battle, "clock", 0f);
                                Call(g.Battle, "TickBossSkill", e);
                                Check(g.Battle.TimeStopped, "time stop locks player");
                                Check(e.telegraph == null, "time stop has no warning");
                                Check((float)typeof(PlayerActor).GetField("invincible", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(g.Player) == 0, "time stop grants no protection");
                                Set(g.Battle, "clock", 1.5f);
                                Call(g.Battle, "TickBossSkill", e);
                                Check(!g.Battle.TimeStopped, "time stop releases");
                            }

                            if (skill == BossSkill.Laser || skill == BossSkill.TrackingLaser || skill == BossSkill.Spear)
                            {
                                Check(e.telegraph != null && e.telegraph.widthMultiplier < .1f, "thin harmless preview");
                                Set(g.Battle, "clock", skill == BossSkill.TrackingLaser ? 1.3f : 1.1f);
                                Call(g.Battle, "TickBossSkill", e);
                                Check(e.telegraph == null || e.telegraph.widthMultiplier > .1f, "beam fires");
                            }

                            if (skill == BossSkill.Summon)
                            {
                                Set(g.Battle, "clock", 1.1f);
                                Call(g.Battle, "TickBossSkill", e);
                                var summons = g.Battle.Enemies.FindAll(x => x.summoned && x.state != EnemyState.Dead);
                                Check(summons.Count > 0 && summons.Count <= 2, "bounded bat summon");
                                int money = g.Save.money;
                                foreach (var bat in summons)
                                {
                                    Check(bat.owner == e && Vector2.Distance(bat.go.transform.position, g.Player.transform.position) >= 4, "safe summon ownership");
                                    g.Battle.Damage(bat, 999);
                                }

                                Check(g.Save.money == money, "summons give no money");
                            }

                            Check(g.Battle.ActiveBullets <= 7, "single cast budget");
                            if (skill == BossSkill.Homing)
                            {
                                var bs = (System.Collections.Generic.List<Bullet>)typeof(BattleDirector).GetField("bullets", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(g.Battle);
                                foreach (var b in bs)
                                {
                                    Check(Mathf.Abs(b.velocity.magnitude - 3.2f) < .01f, "homing speed");
                                    Check(b.homingUntil == 1.5f, "finite tracking window");
                                }
                            }

                            g.Battle.ClearHostile();
                            Check(!g.Battle.TimeStopped && e.skill == BossSkill.None && e.telegraph == null, "interrupt cleans all skill state");
                        }
                    }
                }

                for (int stage = 0; stage < 3; stage++)
                {
                    g.Save = new SaveData{stage = stage, storyStep = 1};
                    g.World.Build(stage);
                    g.DialogueOpen = false;
                    g.Player.transform.position = g.World.RoutePosition(new Vector2(-35, 0));
                    var cam = Camera.main;
                    cam.GetComponent<Cinemachine.CinemachineBrain>().enabled = false;
                    cam.transform.position = g.Player.transform.position + Vector3.back * 10;
                    cam.orthographicSize = 7.2f;
                    cam.aspect = 16f / 9;
                    Call(g.World, "TickReinforcements", new Vector2(-35, 0));
                    var points = (Vector2[])Call(g.World, "SpawnPositions", 0, 0);
                    Check(points != null, "forward candidate exists " + stage);
                    foreach (var p in points)
                        Check(p.x > -35, "no past-road spawn");
                    Call(g.World, "TickReinforcements", new Vector2(-37, 0));
                    points = (Vector2[])Call(g.World, "SpawnPositions", 0, 1);
                    if (points != null)
                        foreach (var p in points)
                            Check(p.x > -35, "backtracking retains furthest");
                    g.World.SpawnWave(0);
                    int n = g.Battle.Enemies.Count;
                    for (int i = 0; i < 50; i++)
                        Call(g.World, "TickReinforcements", new Vector2(-35, 0));
                    Check(g.Battle.Enemies.Count == n, "standing never adds waves");
                    foreach (var enemy in g.Battle.Enemies.ToArray())
                        g.Battle.Damage(enemy, 99999);
                    Call(g.World, "TickReinforcements", new Vector2(-35, 0));
                    if (g.Save.storyStep == 1)
                    {
                        int before = g.Battle.Enemies.Count;
                        float distance = 1.5f * 2 * cam.orthographicSize * Mathf.Max(1, cam.aspect);
                        float shortX = -35 + (distance - 1) * 64 / g.World.RouteLength;
                        g.Player.transform.position = g.World.RoutePosition(new Vector2(shortX, 0));
                        cam.transform.position = g.Player.transform.position + Vector3.back * 10;
                        Call(g.World, "TickReinforcements", new Vector2(shortX, 0));
                        Check(g.Battle.Enemies.Count == before, "under 1.5 screens cannot spawn");
                        float nextX = -35 + (distance + 1) * 64 / g.World.RouteLength;
                        g.Player.transform.position = g.World.RoutePosition(new Vector2(nextX, 0));
                        cam.transform.position = g.Player.transform.position + Vector3.back * 10;
                        Call(g.World, "TickReinforcements", new Vector2(nextX, 0));
                        Check(g.Battle.Enemies.Count == before + 3 || g.Save.storyStep == 2, "spacing advances or safely finishes short route");
                    }
                    else
                        Check(g.Save.storyStep == 2, "short segment finishes without deadlock");
                }

                g.Battle.Clear();
                Check(!g.Battle.TimeStopped, "map cleanup releases player");
            }
            catch (Exception e)
            {
                fail = true;
                report += "FAIL " + e;
                Debug.LogException(e);
            }
            finally
            {
                if (saved != null)
                    File.WriteAllText(SaveStore.PathName, saved);
                else if (File.Exists(SaveStore.PathName))
                    File.Delete(SaveStore.PathName);
                if (bak != null)
                    File.WriteAllText(SaveStore.PathName + ".bak", bak);
                else if (File.Exists(SaveStore.PathName + ".bak"))
                    File.Delete(SaveStore.PathName + ".bak");
                SessionState.SetBool("SXT.directed", false);
                Time.timeScale = 1;
                File.WriteAllText("Logs/directed-checks.txt", (fail ? "FAILED" : "SUCCESS") + " checks=" + count + "\n" + report);
                EditorApplication.Exit(fail ? 1 : 0);
            }
        }
    }
}
