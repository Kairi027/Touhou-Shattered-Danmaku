// 管理背包和商店窗口、购买与使用物品，以及符卡施放时的游戏反馈。
using UnityEngine;

namespace Suixingtan
{
    public class ShopInventory : MonoBehaviour
    {
        public static readonly string[] Names = {"生命药水", "灵药", "巫女之水", "灵符 · 梦想封印", "护符 · 博丽结界", "封魔 · 八方封魔阵", "神技 · 神灵降临"};
        public static readonly int[] Prices = {24, 40, 65, 35, 40, 45, 55};
        public static readonly string[] Descriptions = {"残血恢复随机1～2点生命；满血使用：生命上限永久+1。", "灵气上限永久+20，并恢复全部灵气。", "永久提升攻速；首次使用将单列射击升级为三列扇射。", "清除全场敌弹，对视线内10单位敌人造成35点伤害。", "获得6秒无敌，展开守护结界。", "冻结全场敌人与敌弹5秒；Boss同样有效。", "8秒内普通攻击伤害翻倍，攻速额外提升50%。"};
        public static readonly Color[] Colors = {new Color(1, .35f, .4f), Color.cyan, new Color(.5f, 1, .7f), new Color(1, .35f, .65f), new Color(1, .8f, .25f), new Color(.5f, .5f, 1), Color.white};
        string notice = "", cast = "";
        float noticeEnd, castEnd, fxEnd, fxNext;
        int fxKind;
        public void Notify(string text)
        {
            notice = text;
            noticeEnd = Time.unscaledTime + 2.5f;
        }

        // 按当前流程打开背包并更新窗口状态。
        public void OpenBag()
        {
            var g = GameRoot.I;
            g.InventoryOpen = true;
            g.ShopOpen = false;
            g.MapOpen = false;
            Time.timeScale = 0;
        }

        // 按服务点类型打开商店。
        public void OpenShop()
        {
            OpenBag();
            GameRoot.I.InventoryOpen = false;
            GameRoot.I.ShopOpen = true;
        }

        public void Close()
        {
            GameRoot.I.InventoryOpen = GameRoot.I.ShopOpen = false;
            Time.timeScale = 1;
        }

        void Update()
        {
            var g = GameRoot.I;
            if (g.Mode != Flow.Explore)
                return;
            if (Input.GetKeyDown(KeyCode.Tab) && !g.Paused && !g.DialogueOpen && !g.UpgradeOpen && !g.World.Transitioning)
            {
                if (g.ItemOpen)
                    Close();
                else
                    OpenBag();
            }

            if (!g.ItemOpen && !g.Paused && !g.DialogueOpen && Time.time < fxEnd && Time.time > fxNext)
            {
                fxNext = Time.time + .14f;
                DrawRing(g.Player.transform.position, Colors[fxKind], 1.1f, 16);
            }
        }

        // 检查价格、余额和物品状态，更新货币与背包。
        public bool Buy(int id)
        {
            var g = GameRoot.I;
            if (id < 0 || id >= 7 || !g.ShopOpen)
                return false;
            if (g.Save.money < Prices[id])
            {
                Notify("香火钱不足");
                return false;
            }

            g.Save.money -= Prices[id];
            g.Save.inventory[id]++;
            // 购买检查已通过，前一行扣钱，这里加库存，随后保存。
            g.Persist();
            Notify("已放入背包：" + Names[id]);
            return true;
        }

        // 按物品类型执行回复、强化或符卡效果，并更新库存。
        public bool Use(int id)
        {
            var g = GameRoot.I;
            if (id < 0 || id >= 7 || !g.InventoryOpen || g.Save.inventory[id] <= 0 || g.Player.Dead)
                return false;
            g.Save.inventory[id]--;
            // 校验通过后消耗一个，接下来按物品编号执行对应效果。
            Close();
            var p = g.Player;
            if (id == 0)
            {
                if (p.HP == p.MaxHP)
                {
                    g.Save.healthLevel++;
                    p.Heal(1);
                }
                else
                    p.Heal(Random.Range(1, 3));
            }

            if (id == 1)
            {
                g.Save.spiritLevel++;
                p.RefillSpirit();
            }

            if (id == 2)
                g.Save.waterLevel++;
            if (id == 3)
                g.Battle.Spell();
            if (id == 4)
                p.Protect(6);
            if (id == 5)
                g.Battle.Seal();
            // 封印符卡的实际效果由战斗模块执行，库存由这里扣除和保存。
            if (id == 6)
                p.EmpoweredUntil = Time.time + 8;
            if (id >= 3)
            {
                cast = Names[id];
                castEnd = Time.time + 2;
                fxKind = id;
                fxEnd = Time.time + (id == 4 ? 6 : id == 5 ? 5 : id == 6 ? 8 : 1.5f);
                SpellAura.Cast(id, fxEnd - Time.time);
                for (int ring = 0; ring < 4; ring++)
                    DrawRing(p.transform.position, Colors[id], .7f + ring * .7f, 24);
                g.Shake();
                GameAudio.Instance.Tone(750 + id * 100, .4f);
                g.AdvanceTutorial(5);
            }
            else
                GameplayVfx.Burst(p.transform.position, Colors[id], 32, .9f, 3);
            g.Persist();
            Notify("使用了 " + Names[id]);
            return true;
        }

        static void DrawRing(Vector2 p, Color c, float radius, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = i * Mathf.PI * 2 / count;
                GameplayVfx.Burst(p + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, c, 1, .7f, .7f);
            }
        }

        public string ActiveNotice => Time.unscaledTime < noticeEnd ? notice : "";
        public string ActiveCast => Time.time < castEnd ? cast : "";
        public Color CastColor => Colors[fxKind];
        public float CastOpacity => Mathf.Clamp01((castEnd - Time.time) * 1.5f);
    }
}
