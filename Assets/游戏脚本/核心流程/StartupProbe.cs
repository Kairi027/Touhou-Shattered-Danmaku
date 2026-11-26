// 通过启动参数运行启动验证，覆盖标题入口和首个可玩状态。
using System;
using System.Collections;
using UnityEngine;

namespace Suixingtan
{
    // Opt-in standalone regression probe; never runs during normal play.
    public sealed class StartupProbe : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (Debug.isDebugBuild && Array.IndexOf(Environment.GetCommandLineArgs(), "-sxt-startup-check") >= 0)
                new GameObject("Startup regression probe").AddComponent<StartupProbe>();
        }

        IEnumerator Start()
        {
            yield return null;
            var g = GameRoot.I;
            g.SuppressAutoSave = true;
            bool success = true;
            for (int stage = 0; stage < 4; stage++)
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                if (stage == 0)
                {
                    g.StartGame(false);
                    if (Vector2.Distance(g.Player.transform.position, g.World.Entry) > .01f)
                        success = false;
                    if (Vector2.Distance(g.World.SafeSpawn(new Vector2(-48.75318f, .5029973f)), g.World.Entry) > .01f)
                        success = false;
                    Debug.Log("SXT_STARTUP_CHECK entrance=" + g.Player.transform.position + " expected=" + g.World.Entry);
                }
                else
                {
                    g.Save = new SaveData{stage = Mathf.Min(stage, 2), region = stage == 3 ? 1 : 0};
                    g.World.Build(g.Save.stage);
                    g.Player.transform.position = g.World.Entry;
                }

                double elapsed = watch.Elapsed.TotalSeconds;
                if (elapsed > 3)
                    success = false;
                Debug.Log("SXT_STARTUP_CHECK load=" + stage + " seconds=" + elapsed.ToString("F3"));
                int frames = 0;
                float end = Time.realtimeSinceStartup + 3;
                float maxFrame = 0;
                while (Time.realtimeSinceStartup < end)
                {
                    float before = Time.realtimeSinceStartup;
                    yield return null;
                    maxFrame = Mathf.Max(maxFrame, Time.realtimeSinceStartup - before);
                    frames++;
                }

                Debug.Log("SXT_STARTUP_CHECK live=" + stage + " frames=" + frames + " maxFrame=" + maxFrame.ToString("F3"));
                if (frames < 20)
                    success = false;
                g.DialogueOpen = false;
            }

            Debug.Log(success ? "SXT_STARTUP_SUCCESS" : "SXT_STARTUP_FAILED");
            Application.Quit(success ? 0 : 1);
        }
    }
}
