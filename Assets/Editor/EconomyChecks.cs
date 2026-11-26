// 验证商店花费、背包物品与成长状态的变动。
using System;
using System.IO;
using UnityEngine;
using UnityEditor;

namespace Suixingtan.Editor
{
    [InitializeOnLoad]
    public static class EconomyChecks
    {
        static EconomyChecks()
        {
            EditorApplication.playModeStateChanged += Changed;
        }

        public static void Run()
        {
            SessionState.SetBool("SXT.economy", true);
            EditorApplication.isPlaying = true;
        }

        static void Changed(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool("SXT.economy", false))
                EditorApplication.delayCall += Test;
        }

        static void Check(bool b, string s)
        {
            if (!b)
                throw new Exception(s);
            Debug.Log("ECONOMY_PASS " + s);
        }

        static void Test()
        {
            var original = File.Exists(SaveStore.PathName) ? File.ReadAllText(SaveStore.PathName) : null;
            var backup = File.Exists(SaveStore.PathName + ".bak") ? File.ReadAllText(SaveStore.PathName + ".bak") : null;
            int exit = 0;
            try
            {
                var g = GameRoot.I;
                g.SuppressAutoSave = true;
                g.StartGame(false);
                g.DialogueOpen = false;
                for (int map = 0; map < 4; map++)
                {
                    g.Save.stage = Mathf.Min(map, 2);
                    g.Save.region = map == 3 ? 1 : 0;
                    g.World.Build(g.Save.stage);
                    Check(g.World.Points.Exists(p => p.kind == 5), "shop on map " + map);
                    foreach (var p in g.World.Points)
                        if (p.kind == 5)
                            Check(g.World.CanStand(p.pos), "walkable shop");
                }

                g.StartGame(false);
                g.DialogueOpen = false;
                g.Items.OpenShop();
                Check(!g.Items.Buy(0) && g.Save.inventory[0] == 0, "insufficient money atomic");
                g.Save.money = 1000;
                for (int i = 0; i < 7; i++)
                    Check(g.Items.Buy(i) && g.Save.inventory[i] == 1, "purchase " + i);
                Check(g.Save.money == 696, "exact prices");
                g.Items.OpenBag();
                Check(Time.timeScale == 0, "inventory pauses world");
                g.Items.Use(0);
                Check(g.Player.MaxHP == 6 && g.Player.HP == 6, "full health potion grows max");
                g.Player.Hit();
                int hp = g.Player.HP;
                g.Save.inventory[0] = 1;
                g.Items.OpenBag();
                g.Items.Use(0);
                Check(g.Player.HP > hp && g.Player.MaxHP == 6, "injured potion heals");
                for (int i = 1; i < 7; i++)
                {
                    g.Items.OpenBag();
                    Check(g.Items.Use(i) && g.Save.inventory[i] == 0 && Time.timeScale == 1, "consume " + i);
                }

                Check(g.Player.MaxSpirit == 120 && g.Player.Spirit == 120, "spirit upgrade");
                Check(g.Save.waterLevel == 1, "three lane upgrade");
                Check(g.Player.Empowered, "empower active");
                hp = g.Player.HP;
                g.Player.Hit();
                Check(g.Player.HP == hp, "barrier protects");
                g.Persist();
                var save = SaveStore.Read();
                Check(save.money == 696 && save.waterLevel == 1 && save.spiritLevel == 1 && save.healthLevel == 1, "save round trip");
                g.Save.storyStep = 1;
                g.World.RefreshStory();
                g.Player.transform.position = g.World.RoutePosition(new Vector2(-31, 0));
                g.World.SpawnWave(0);
                var enemy = g.Battle.Enemies.Find(e => !e.Boss);
                Check(enemy != null, "reward target");
                int money = g.Save.money;
                g.Battle.Damage(enemy, 99999);
                Check(g.Save.money == money + 8, "small enemy reward");
                g.Battle.Damage(enemy, 99999);
                Check(g.Save.money == money + 8, "no duplicate reward");
                Debug.Log("SXT_ECONOMY_SUCCESS");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                exit = 1;
            }
            finally
            {
                if (original != null)
                    File.WriteAllText(SaveStore.PathName, original);
                else if (File.Exists(SaveStore.PathName))
                    File.Delete(SaveStore.PathName);
                if (backup != null)
                    File.WriteAllText(SaveStore.PathName + ".bak", backup);
                else if (File.Exists(SaveStore.PathName + ".bak"))
                    File.Delete(SaveStore.PathName + ".bak");
                SessionState.SetBool("SXT.economy", false);
                Time.timeScale = 1;
                EditorApplication.Exit(exit);
            }
        }
    }
}
