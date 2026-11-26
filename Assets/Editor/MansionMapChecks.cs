// 在启用旧版地图验证宏时，检查早期红魔馆区域及其切换流程。
#if SXT_LEGACY_MAP_TESTS
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Suixingtan.Editor
{
    [InitializeOnLoad]
    public static class MansionMapChecks
    {
        static double next;
        static int phase;
        static bool failed;
        static MansionMapChecks()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (s == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool("SXT.maps", false))
                {
                    phase = 0;
                    next = EditorApplication.timeSinceStartup + 3;
                    EditorApplication.update += Tick;
                }
            };
        }

        public static void Run()
        {
            SessionState.SetString("SXT.maps.save", File.Exists(SaveStore.PathName) ? File.ReadAllText(SaveStore.PathName) : "");
            SessionState.SetString("SXT.maps.bak", File.Exists(SaveStore.PathName + ".bak") ? File.ReadAllText(SaveStore.PathName + ".bak") : "");
            SessionState.SetBool("SXT.maps", true);
            EditorApplication.isPlaying = true;
        }

        static void Check(bool b, string name)
        {
            if (!b)
                throw new Exception(name);
            Debug.Log("SXT_MAP_ART_PASS " + name);
        }

        static void Routes(GameRoot g)
        {
            var w = g.World;
            var start = new Vector2Int(-30, -20);
            var seen = new HashSet<Vector2Int>
            {
                start
            };
            var q = new Queue<Vector2Int>();
            q.Enqueue(start);
            while (q.Count > 0)
            {
                var p = q.Dequeue();
                foreach (var d in new[]
                {
                    Vector2Int.left,
                    Vector2Int.right,
                    Vector2Int.up,
                    Vector2Int.down
                }

                )
                {
                    var n = p + d;
                    if (seen.Contains(n) || !w.CanStand(n))
                        continue;
                    seen.Add(n);
                    q.Enqueue(n);
                }
            }

            foreach (var p in w.Points)
                Check(w.CanStand(p.pos) && seen.Contains(Vector2Int.RoundToInt(p.pos)), "stage " + g.Save.stage + " reachable " + p.title);
            Check(w.MapTexture != null && w.Bounds.width == 80, "map texture and bounds");
            Check(!w.CanStand(new Vector2(39, 0)), "outer boundary");
            var source = new Vector2(-30, -20);
            var dest = w.ResolveMove(source, new Vector2(55, -20));
            Check(dest.x < 38, "dash cannot cross walls/bounds");
            if (g.Save.stage == 1)
                Check(!w.HasLineOfSight(new Vector2(28, 15), new Vector2(32, 15)), "gatehouse blocks sight");
            else
                Check(!w.HasLineOfSight(new Vector2(10, 4), new Vector2(14, 4)), "indoor wall blocks sight");
            foreach (var e in g.Battle.Enemies)
                Check(w.CanStand(e.home), "enemy spawn " + e.name);
        }

        static void Tick()
        {
            if (EditorApplication.timeSinceStartup < next)
                return;
            next = EditorApplication.timeSinceStartup + 2;
            try
            {
                var g = GameRoot.I;
                if (phase == 0)
                {
                    g.StartGame(false);
                    g.DialogueOpen = true;
                    LakeMapChecks.Run(g);
                    Check(WorldArt.Get("ice-floor") != null && WorldArt.Get("column") != null, "ice and ruin art");
                }

                if (phase == 1 || phase == 3)
                {
                    int stage = phase == 1 ? 1 : 2;
                    g.Save.stage = stage;
                    g.World.Build(stage);
                    g.Player.transform.position = new Vector2(-30, -20);
                    g.DialogueOpen = true;
                    Routes(g);
                    var brain = Camera.main.GetComponent<Cinemachine.CinemachineBrain>();
                    brain.enabled = false;
                    Camera.main.orthographicSize = 29;
                    Camera.main.transform.position = new Vector3(0, 0, -10);
                }

                if (phase == 2 || phase == 4)
                    Capture("Logs/" + (phase == 2 ? "garden-map" : "hall-map") + ".png");
                if (phase++ == 5)
                {
                    File.WriteAllText("Logs/maps-checks.txt", "SXT_ALL_MAPS_SUCCESS");
                    Finish();
                }
            }
            catch (Exception e)
            {
                failed = true;
                Debug.LogException(e);
                File.WriteAllText("Logs/maps-checks.txt", "SXT_MAPS_FAILED " + e);
                Finish();
            }
        }

        static void Capture(string path)
        {
            var cam = Camera.main;
            var rt = new RenderTexture(1600, 1120, 24);
            cam.targetTexture = rt;
            cam.aspect = 1600f / 1120;
            cam.Render();
            RenderTexture.active = rt;
            var image = new Texture2D(1600, 1120, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1600, 1120), 0, 0);
            image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = null;
            UnityEngine.Object.Destroy(image);
            UnityEngine.Object.Destroy(rt);
        }

        static void Finish()
        {
            foreach (var suffix in new[]
            {
                "",
                ".bak"
            }

            )
            {
                var saved = SessionState.GetString(suffix == "" ? "SXT.maps.save" : "SXT.maps.bak", "");
                if (saved != "")
                    File.WriteAllText(SaveStore.PathName + suffix, saved);
                else if (File.Exists(SaveStore.PathName + suffix))
                    File.Delete(SaveStore.PathName + suffix);
            }

            SessionState.SetBool("SXT.maps", false);
            EditorApplication.update -= Tick;
            EditorApplication.isPlaying = false;
            EditorApplication.delayCall += () => EditorApplication.Exit(failed ? 1 : 0);
        }
    }
}
#endif
