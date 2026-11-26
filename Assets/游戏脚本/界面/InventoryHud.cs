// 将背包和商店的运行状态显示为物品槽、价格和操作按钮。
using UnityEngine;
using UnityEngine.UI;
using static Suixingtan.HudUi;

namespace Suixingtan
{
    internal sealed class InventoryHud
    {
        readonly GameRoot game;
        readonly RectTransform panel, banner;
        readonly Text title, wallet, instruction, notice, cast;
        readonly Image bannerTop, bannerBottom;
        readonly Button bag;
        readonly Text[] amounts = new Text[ShopInventory.Names.Length];
        readonly Text[] captions = new Text[ShopInventory.Names.Length];
        readonly Button[] actions = new Button[ShopInventory.Names.Length];
        internal InventoryHud(Transform modal, Transform frame, Font font, GameRoot game)
        {
            this.game = game;
            panel = Card(modal, "背包与商店", 235, 83, 1450, 899, true);
            title = Label(panel, font, "", 32, 12, 800, 69, 40, Gold);
            wallet = Label(panel, font, "", 976, 17, 440, 54, 26, Gold, TextAnchor.MiddleRight);
            instruction = Label(panel, font, "", 32, 77, 1386, 46, 22, Muted);
            for (int index = 0; index < amounts.Length; index++)
            {
                int item = index;
                int y = 140 + index * 91;
                var row = Block(panel, ShopInventory.Names[index], 32, y, 1386, 81, Well);
                Block(row.transform, "道具颜色", 0, 0, 4, 81, ShopInventory.Colors[index]);
                Label(row.transform, font, ShopInventory.Names[index], 19, 7, 367, 36, 25, Ink);
                amounts[index] = Label(row.transform, font, "", 20, 43, 345, 31, 20, Muted);
                Label(row.transform, font, ShopInventory.Descriptions[index], 389, 7, 747, 66, 22);
                actions[index] = Button(row.transform, font, "", 1152, 14, 214, () =>
                {
                    if (game.ShopOpen)
                        game.Items.Buy(item);
                    else
                        game.Items.Use(item);
                }, out captions[index], true);
            }

            bag = Button(panel, font, "查看背包", 884, 812, 240, () => game.Items.OpenBag(), out _);
            Button(panel, font, "关闭 [Tab / Esc]", 1142, 812, 276, () => game.Items.Close(), out _);
            notice = Label(modal, font, "", 1058, 1001, 830, 49, 25, Gold, TextAnchor.MiddleRight);
            notice.gameObject.AddComponent<Shadow>().effectColor = Color.black;
            banner = Node(frame, "符卡宣言");
            Place(banner, 420, 256, 1080, 119);
            bannerTop = Block(banner, "上边线", 0, 0, 1080, 3, Gold);
            bannerBottom = Block(banner, "下边线", 0, 116, 1080, 3, Gold);
            cast = Label(banner, font, "", 0, 8, 1080, 103, 50, Gold, TextAnchor.MiddleCenter);
            cast.gameObject.AddComponent<Shadow>().effectColor = Color.black;
        }

        internal void Refresh(bool inGame, bool visible)
        {
            var items = game.Items;
            notice.text = inGame ? items.ActiveNotice : "";
            cast.text = inGame ? items.ActiveCast : "";
            Show(notice, notice.text.Length > 0);
            Show(banner, cast.text.Length > 0);
            var color = items.CastColor;
            color.a = items.CastOpacity;
            cast.color = bannerTop.color = bannerBottom.color = color;
            Show(panel, visible);
            if (!visible)
                return;
            bool shop = game.ShopOpen;
            title.text = shop ? "香火商店" : "灵梦的背包";
            wallet.text = $"香火钱　{game.Save.money} 文";
            instruction.text = shop ? "购买的道具会放入背包。按 Tab 可打开或关闭背包。" : "选择要使用的道具或符卡。背包打开时战斗暂停。";
            Show(bag, shop);
            for (int i = 0; i < actions.Length; i++)
            {
                int quantity = game.Save.inventory[i];
                amounts[i].text = $"持有　{quantity}";
                captions[i].text = shop ? $"{ShopInventory.Prices[i]} 文 · 购买" : "使用";
                actions[i].interactable = shop ? game.Save.money >= ShopInventory.Prices[i] : quantity > 0 && !game.Player.Dead;
            }
        }
    }
}
