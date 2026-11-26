// 在启用旧版地图验证宏时，运行完整流程的基础冒烟检查。
#if SXT_LEGACY_MAP_TESTS
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Suixingtan.Editor
{
    [InitializeOnLoad]
    public static class SuixingtanSmoke
    {
        static double next;
        static int step;
        static string original;
        static SuixingtanSmoke()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool("SXT.smoke", false))
                {
                    step = 0;
                    next = EditorApplication.timeSinceStartup + 3;
                    EditorApplication.update += Tick;
                }
            };
        }

        [MenuItem("东方碎星谭/验证/运行流程冒烟检查")]
        static void Begin()
        {
            if (EditorApplication.isPlaying)
                throw new Exception("请先退出运行模式");
            original = File.Exists(SaveStore.PathName) ? File.ReadAllText(SaveStore.PathName) : null;
            SessionState.SetString("SXT.saved", original ?? "");
            SessionState.SetString("SXT.backup", File.Exists(SaveStore.PathName + ".bak") ? File.ReadAllText(SaveStore.PathName + ".bak") : "");
            SessionState.SetBool("SXT.smoke", true);
            EditorApplication.isPlaying = true;
        }

        static void Check(bool ok, string name)
        {
            if (!ok)
                throw new Exception(name);
            Debug.Log("SXT_PASS " + name);
        }

        static void Tick()
        {
            if (EditorApplication.timeSinceStartup < next)
                return;
            next = EditorApplication.timeSinceStartup + .5;
            try
            {
                var g = GameRoot.I;
                Check(g != null, "游戏根节点存在");
                switch (step++)
                {
                    case 0:
                        g.StartGame(false);
                        g.DialogueOpen = false;
                        Check(g.Mode == Flow.Explore && g.World.Points.Count >= 8, "新游戏探索加载");
                        Check(g.Player.HP == 5, "初始生命5点");
                        Check(g.Player.GetComponent<SpriteRenderer>().sprite.texture.name == "reimu" && g.Player.GetComponent<SpriteRenderer>().sprite.rect.width == 32, "灵梦使用单帧角色切片");
                        break;
                    case 1:
                        LakeMapChecks.Run(g);
                        g.Save.stars = 4;
                        g.Persist();
                        Check(SaveStore.Read().stars == 4, "存档往返");
                        Check(g.Battle.Enemies.Count == 3, "地图敌人加载");
                        Check(g.Battle.Enemies[0].art.Character == "daiyousei" && g.Battle.Enemies[1].art.Character == "lily_black", "小怪贴图映射");
                        var e = g.Battle.Enemies[0];
                        e.facing = Vector2.right;
                        Vector2 pos = e.go.transform.position;
                        Check(g.Battle.CanSee(e, pos + Vector2.right), "正面近距离发现");
                        Check(!g.Battle.CanSee(e, pos - Vector2.right), "背面不发现");
                        Check(!g.Battle.CanSee(e, pos + Vector2.right * 20), "远距离不发现");
                        Check(!g.World.HasLineOfSight(new Vector2(-59, 33), new Vector2(-55, 33)), "帐篷遮挡视线");
                        Check(!g.World.HasLineOfSight(new Vector2(32, 12), new Vector2(36, 12)), "封印遮挡视线");
                        g.Player.transform.position = pos + Vector2.right;
                        g.EnterEncounter(0);
                        Check(g.Mode == Flow.Explore && Vector2.Distance(g.Player.transform.position, pos + Vector2.right) < .01f, "开战不切图不传送");
                        g.Battle.SendMessage("Update");
                        Check(e.awareness == Awareness.Chase, "敌人进入追击");
                        e.next = 0;
                        g.Battle.SendMessage("Update");
                        Check(g.Battle.ActiveBullets > 0, "地图敌人朝主角发射弹幕");
                        g.Player.transform.position = e.home + Vector2.right * 20;
                        g.Battle.SendMessage("Update");
                        Check(e.awareness == Awareness.Return, "离开活动区域后敌人返回");
                        g.DialogueOpen = true;
                        break;
                    case 2:
                        g.DialogueOpen = false;
                        g.Player.Hit();
                        int hp = g.Player.HP;
                        g.Player.Hit();
                        Check(g.Player.HP == hp, "受击无敌防连伤");
                        g.Defeat();
                        Check(g.Mode == Flow.Result && !g.Won, "失败结算");
                        g.Retry();
                        Check(g.Player.HP == g.Player.MaxHP && g.Mode == Flow.Explore, "重试返回地图恢复生命");
                        var boss = g.Battle.Enemies.Find(x => x.Boss);
                        Check(boss.art.Character == "cirno", "琪露诺角色映射");
                        g.Player.transform.position = boss.home + Vector2.down * 2;
                        g.EnterEncounter(2);
                        Check(g.Battle.ActiveBoss == boss, "Boss战顶部血条目标");
                        g.Battle.Damage(boss, 10000);
                        Check(g.Mode == Flow.Explore && g.Save.cleared[2] && boss.state == EnemyState.Dead, "地图击败Boss保存进度并继续探索");
                        g.World.Build(0);
                        Check(!g.Battle.Enemies.Exists(x => x.encounter == 2), "击败敌人重建后不复活");
                        g.DialogueOpen = true;
                        break;
                    case 3:
                        g.NextStage();
                        g.DialogueOpen = false;
                        Check(g.Save.stage == 1 && g.Battle.Enemies.Find(x => x.Boss).art.Character == "meiling", "第二关地图Boss映射");
                        g.NextStage();
                        g.DialogueOpen = false;
                        Check(g.Save.stage == 2, "第三关推进");
                        Check(g.Battle.Enemies.Find(x => x.style == 4).art.Character == "sakuya" && g.Battle.Enemies.Find(x => x.style == 5).art.Character == "remilia", "第三关两个Boss映射");
                        g.NextStage();
                        Check(g.Mode == Flow.Ending, "结局可达");
                        g.Menu();
                        Check(g.Mode == Flow.Menu && Time.timeScale == 1, "返回菜单恢复时间");
                        Finish("SXT_SMOKE_SUCCESS");
                        break;
                }
            }
            catch (Exception e)
            {
                Debug.LogError("SXT_SMOKE_FAILED " + e);
                Finish("SXT_SMOKE_FAILED");
            }
        }

        static void Finish(string result)
        {
            var saved = SessionState.GetString("SXT.saved", "");
            if (saved != "")
                File.WriteAllText(SaveStore.PathName, saved);
            else if (File.Exists(SaveStore.PathName))
                File.Delete(SaveStore.PathName);
            var backup = SessionState.GetString("SXT.backup", "");
            if (backup != "")
                File.WriteAllText(SaveStore.PathName + ".bak", backup);
            else if (File.Exists(SaveStore.PathName + ".bak"))
                File.Delete(SaveStore.PathName + ".bak");
            SessionState.SetBool("SXT.smoke", false);
            EditorApplication.update -= Tick;
            File.WriteAllText("Logs/suixingtan-smoke.txt", result);
            Debug.Log(result);
            EditorApplication.isPlaying = false;
        }
    }
}
#endif
