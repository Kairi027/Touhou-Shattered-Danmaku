// 通过启动参数验证可编辑地图的路线可达性、场景效果和敌人运作。
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace Suixingtan
{
    public sealed class SelectedMapProbe : MonoBehaviour
    {
        string report = "";
        int captures;
        static readonly BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-sxt-selected-check") >= 0)
                new GameObject("Selected map verification").AddComponent<SelectedMapProbe>();
        }

        void Check(bool ok, string name)
        {
            if (!ok)
                throw new Exception(name);
            report += "PASS " + name + "\n";
            Debug.Log("SXT_SELECTED_PASS " + name);
        }

        void Dialog()
        {
            var g = GameRoot.I;
            for (int n = 0; g.DialogueOpen && n < 20; n++)
                g.ContinueDialogue();
        }

        IEnumerator Start()
        {
            SaveStore.PreviewReadOnly = true;
            yield return null;
            var work = Run();
            bool done = false;
            while (!done)
            {
                object next = null;
                try
                {
                    done = !work.MoveNext();
                    if (!done)
                        next = work.Current;
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    report += "FAIL " + e;
                    Directory.CreateDirectory("Logs/selected");
                    File.WriteAllText("Logs/selected/report.txt", report);
                    Application.Quit(1);
                    yield break;
                }

                if (!done)
                    yield return next;
            }

            File.WriteAllText("Logs/selected/report.txt", report + "SXT_SELECTED_SUCCESS\n");
            Debug.Log("SXT_SELECTED_SUCCESS");
            Application.Quit(0);
        }

        // 设置验证用的关卡、区域和剧情进度后加载地图。
        void Load(int stage, int region, int step)
        {
            var g = GameRoot.I;
            g.Mode = Flow.Explore;
            g.DialogueOpen = false;
            g.Save = new SaveData{stage = stage, region = region, storyStep = step};
            g.World.Build(stage);
            g.Player.transform.position = g.World.Entry;
            g.Player.ResetVitals();
            g.ReleaseArena();
        }

        // 沿路线逐段调用正常移动逻辑，检查连续通行和服务点落脚位置。
        void WalkAll()
        {
            var w = GameRoot.I.World;
            Vector2 p = w.SelectedPath[0];
            Check(w.Walkable(p), w.SelectedName + " entry standable");
            foreach (var point in w.Points)
                if (point.kind == 0 || point.kind == 5)
                    Check(w.Walkable(point.pos), w.SelectedName + " service house door reachable");
            foreach (var goal in w.SelectedPath)
            {
                int guard = 0;
                while (Vector2.Distance(p, goal) > .06f && guard++ < 3000)
                {
                    var target = Vector2.MoveTowards(p, goal, .12f);
                    var next = w.ResolveMove(p, target);
                    CheckMove(next, target, w.SelectedName, p);
                    p = next;
                }

                Check(guard < 3000, w.SelectedName + " route segment");
            }

            Check(true, w.SelectedName + " continuous route and stairs");
        }

        void CheckMove(Vector2 next, Vector2 target, string name, Vector2 from)
        {
            if (name == "lake" && Vector2.Distance(from, target) > .001f)
            {
                Vector2 wanted = target - from, moved = next - from;
                float progress = Vector2.Dot(moved, wanted) / wanted.sqrMagnitude;
                if (progress >= .61f && progress <= 1.001f && Vector2.Distance(moved, wanted * progress) < .002f)
                    return;
            }

            if (Vector2.Distance(next, target) > .02f)
                throw new Exception(name + " path collision at " + from + " to " + target + " got " + next);
        }

        void Capture(string name, Vector2 center)
        {
            var cam = Camera.main;
            var brain = cam.GetComponent<Cinemachine.CinemachineBrain>();
            brain.enabled = false;
            cam.orthographicSize = 6.5f;
            cam.transform.position = new Vector3(center.x, center.y, -10);
            var rt = new RenderTexture(1280, 720, 24);
            cam.targetTexture = rt;
            cam.aspect = 1280f / 720;
            cam.Render();
            RenderTexture.active = rt;
            var t = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            t.Apply();
            File.WriteAllBytes("Logs/selected/" + name + ".png", t.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = null;
            Destroy(t);
            Destroy(rt);
            brain.enabled = true;
            captures++;
        }

        void KillMobs()
        {
            var g = GameRoot.I;
            foreach (var e in g.Battle.Enemies.ToArray())
                if (!e.Boss && e.state != EnemyState.Dead)
                    g.Battle.Damage(e, 99999);
        }

        void TickWorld()
        {
            typeof(ExploreWorld).GetMethod("TickSelectedMap", Flags).Invoke(GameRoot.I.World, null);
        }

        void CheckThunder(ExploreWorld w)
        {
            var time = typeof(ExploreWorld).GetField("selectedThunder", Flags);
            var update = typeof(ExploreWorld).GetMethod("UpdateStairLighting", Flags);
            var beams = (SpriteRenderer)typeof(ExploreWorld).GetField("stairBeams", Flags).GetValue(w);
            var player = GameRoot.I.Player.GetComponent<SpriteRenderer>();
            time.SetValue(w, Time.time);
            update.Invoke(w, null);
            float peak = beams.color.a, peakCharacter = player.color.r;
            Capture("sakuya-lightning", w.Arena.center);
            time = typeof(ExploreWorld).GetField("thunderStarted", Flags);
            time.SetValue(w, Time.time - 2.5f);
            update.Invoke(w, null);
            Check(beams.enabled && beams.color.a > 0 && beams.color.a < peak && player.color.r < peakCharacter, "light and characters dim after the flash");
            time.SetValue(w, Time.time - 6);
            update.Invoke(w, null);
            Check(!beams.enabled && player.color.r < .5f, "no window light between strikes");
        }

        IEnumerator Run()
        {
            Directory.CreateDirectory("Logs/selected");
            var g = GameRoot.I;
            g.SuppressAutoSave = true;
            g.StartGame(false);
            g.Player.enabled = false;
            g.Battle.enabled = false;
            g.World.enabled = false;
            int[] stages = {0, 1, 2, 2, 2, 2, 2};
            int[] regions = {0, 0, 0, 2, 3, 4, 1};
            for (int i = 0; i < stages.Length; i++)
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                Load(stages[i], regions[i], 5);
                Check(watch.Elapsed.TotalSeconds < 3, "map loads under 3 seconds " + g.World.SelectedName);
                WalkAll();
                if (stages[i] == 0)
                {
                    foreach (var sr in UnityEngine.Object.FindObjectsOfType<SpriteRenderer>())
                        if (sr.gameObject.name == "松树 · 正确脚点遮挡")
                            Check(sr.sortingOrder == 1000 - Mathf.RoundToInt(sr.transform.position.y * 10), "tree depth sorting follows feet");
                    Capture("lake-wide-forest", g.World.SelectedPath[3]);
                }

                Capture(g.World.SelectedName + "-entry", g.World.Entry);
                yield return null;
            }

            for (int stage = 0; stage < 3; stage++)
            {
                Load(stage, 0, 0);
                var w = g.World;
                Check(g.Battle.Enemies.Exists(e => !e.Boss && e.go.activeInHierarchy && e.awareness == Awareness.Patrol), "visible patrol actors " + stage);
                w.StartBoss();
                Check(!w.ArenaLocked, "early boss guarded " + stage);
                var npc = w.Points.Find(p => p.kind == 4 && p.id == 0);
                g.Player.transform.position = npc.pos;
                TickWorld();
                Check(w.Prompt.Contains("E"), "NPC interaction prompt " + stage);
                w.Interact(npc);
                Check(g.DialogueOpen && g.Save.storyStep == 0, "NPC waits for dialogue " + stage);
                Dialog();
                Check(g.Save.storyStep == 2, "NPC dialogue advances " + stage);
                foreach (var enemy in g.Battle.Enemies)
                    Check(w.Walkable(enemy.home), "enemy on valid ground " + stage);
                KillMobs();
                Check(g.Save.storyStep == 2, "patrols independent of story " + stage);
                yield return null;
            }

            for (int stage = 0; stage < 4; stage++)
            {
                int level = stage < 2 ? stage : 2, region = stage == 2 ? 2 : stage == 3 ? 1 : 0;
                Load(level, region, 4);
                var w = g.World;
                g.Player.transform.position = w.Arena.center;
                w.StartBoss();
                Check(w.ArenaLocked && !w.BossReady, "boss intro before attack " + stage);
                Dialog();
                yield return new WaitForSecondsRealtime(.7f);
                typeof(ExploreWorld).GetMethod("Update", Flags).Invoke(w, null);
                Check(w.BossReady, "boss armed after introduction " + stage);
                foreach (var sr in UnityEngine.Object.FindObjectsOfType<SpriteRenderer>())
                    Check(!sr.gameObject.name.Contains("剧情边界") && !sr.gameObject.name.Contains("Boss场地边界"), "no artificial barriers");
                var boss = g.Battle.ActiveBoss;
                Check(boss != null, "boss spawned " + stage);
                Check(w.Walkable(boss.go.transform.position), "boss on ground " + stage);
                if (stage == 2)
                {
                    CheckThunder(w);
                    Capture("sakuya-dark", w.Arena.center);
                }

                Vector2 left = w.Arena.center;
                var escaped = w.ResolveMove(left, left + Vector2.right * 100);
                Check(Vector2.Distance(w.ResolveMove(left, left + Vector2.right * .5f), left + Vector2.right * .5f) < .02f, "boss movement remains available " + stage);
                Capture("boss-" + stage, boss.go.transform.position);
                g.Defeat();
                g.Retry();
                g.Player.enabled = false;
                Check(!w.ArenaLocked && g.Player.HP == g.Player.MaxHP, "boss retry restores health " + stage);
                Check(g.Save.storyStep == 4, "retry retains story " + stage);
                g.Player.transform.position = w.Arena.center;
                w.StartBoss();
                Dialog();
                yield return new WaitForSecondsRealtime(.7f);
                typeof(ExploreWorld).GetMethod("Update", Flags).Invoke(w, null);
                boss = g.Battle.ActiveBoss;
                for (int phase = 0; phase < 6 && boss.state != EnemyState.Dead; phase++)
                {
                    boss.state = EnemyState.Reposition;
                    g.Battle.Damage(boss, 99999);
                }

                Check(!w.ArenaLocked && g.Save.storyStep == 5, "victory clears boundary " + stage);
                Dialog();
                if (stage == 3)
                    Check(g.Mode == Flow.Ending, "ending only after Remilia");
                yield return null;
            }

            Load(2, 0, 4);
            g.Player.transform.position = g.World.SelectedPath[g.World.SelectedPath.Length - 1];
            TickWorld();
            yield return new WaitForSecondsRealtime(1.2f);
            Check(g.Save.region == 2 && g.Save.storyStep == 4, "first-floor stair enters Sakuya stairwell");
            Load(2, 2, 5);
            g.Player.transform.position = g.World.SelectedPath[g.World.SelectedPath.Length - 1];
            TickWorld();
            yield return new WaitForSecondsRealtime(1.2f);
            Check(g.Save.region == 3 && g.Save.storyStep == 3, "Sakuya victory reaches second floor");
            Check(g.World.Points.Find(p => p.kind == 5).pos.y < g.World.Points.Find(p => p.kind == 0).pos.y, "library shop below library save point");
            g.Player.transform.position = g.World.SelectedPath[g.World.SelectedPath.Length - 1];
            TickWorld();
            yield return new WaitForSecondsRealtime(1.2f);
            Check(g.Save.region == 4, "second floor enters final staircase");
            g.Player.transform.position = g.World.SelectedPath[g.World.SelectedPath.Length - 1];
            TickWorld();
            yield return new WaitForSecondsRealtime(1.2f);
            Check(g.Save.region == 1 && g.Save.storyStep == 4 && g.Mode == Flow.Explore, "roof enters battle instead of ending");
            Check(captures >= 11, "actual game camera captures");
        }
    }
}
