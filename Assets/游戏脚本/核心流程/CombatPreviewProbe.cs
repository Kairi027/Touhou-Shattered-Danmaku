// 通过启动参数进入战斗美术预览，用于观察战斗画面与演出。
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace Suixingtan
{
    public sealed class CombatPreviewProbe : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (Debug.isDebugBuild && Array.IndexOf(Environment.GetCommandLineArgs(), "-sxt-combat-preview") >= 0)
                new GameObject("Combat preview probe").AddComponent<CombatPreviewProbe>();
        }

        IEnumerator Start()
        {
            SaveStore.PreviewReadOnly = true;
            yield return null;
            var g = GameRoot.I;
            g.SuppressAutoSave = true;
            g.StartGame(false);
            g.Player.enabled = g.Battle.enabled = g.World.enabled = false;
            for (int style = 2; style <= 5; style++)
            {
                g.Save = new SaveData{stage = style == 2 ? 0 : style == 3 ? 1 : 2, region = style == 5 ? 1 : 0, storyStep = 4};
                g.World.Build(g.Save.stage);
                g.Player.transform.position = style == 5 ? new Vector2(-11, 0) : new Vector2(21, 0);
                g.World.StartBoss();
                while (g.DialogueOpen)
                    g.ContinueDialogue();
                var boss = g.Battle.Enemies.Find(e => e.Boss);
                boss.phase = boss.PhaseCount;
                boss.hp = boss.maxHp / boss.PhaseCount * .7f;
                boss.awareness = Awareness.Chase;
                var cam = Camera.main;
                cam.GetComponent<Cinemachine.CinemachineBrain>().enabled = false;
                Vector2 center = boss.go.transform.position;
                g.Player.transform.position = center + Vector2.left * 5;
                cam.transform.position = new Vector3(center.x, center.y, -10);
                cam.orthographicSize = 7.2f;
                boss.skill = style == 2 ? BossSkill.Laser : style == 3 ? BossSkill.Dash : style == 4 ? BossSkill.TimeStop : BossSkill.TrackingLaser;
                boss.skillAt = 0;
                boss.skillAim = Vector2.left;
                boss.skillShots = 0;
                var tick = typeof(BattleDirector).GetMethod("TickBossSkill", BindingFlags.NonPublic | BindingFlags.Instance);
                var clock = typeof(BattleDirector).GetField("clock", BindingFlags.NonPublic | BindingFlags.Instance);
                clock.SetValue(g.Battle, 0f);
                tick.Invoke(g.Battle, new object[]{boss});
                for (int frame = 1; frame <= (style == 2 ? 55 : style == 3 ? 30 : style == 5 ? 65 : 60); frame++)
                {
                    float t = frame * .02f;
                    clock.SetValue(g.Battle, t);
                    tick.Invoke(g.Battle, new object[]{boss});
                }

                yield return null;
                var rt = new RenderTexture(1600, 900, 24);
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var img = new Texture2D(1600, 900, TextureFormat.RGB24, false);
                img.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                img.Apply();
                System.IO.File.WriteAllBytes(Application.dataPath + "/../../../Logs/combat-preview-" + style + ".png", img.EncodeToPNG());
                cam.targetTexture = null;
                RenderTexture.active = null;
                Destroy(img);
                Destroy(rt);
                yield return null;
            }

            Debug.Log("SXT_COMBAT_PREVIEW_SUCCESS");
            Application.Quit();
        }
    }
}
