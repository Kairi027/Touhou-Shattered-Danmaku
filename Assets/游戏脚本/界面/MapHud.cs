// 绘制地图、图例和位置标记，并随探索状态刷新。
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static Suixingtan.HudUi;

namespace Suixingtan
{
    internal sealed class MapHud
    {
        readonly GameRoot game;
        readonly RectTransform panel;
        readonly RawImage image;
        readonly Image player;
        readonly Outline playerOutline;
        readonly Text title, objective;
        readonly RectTransform lakeRoute, routeLegend;
        readonly List<Image> markers = new List<Image>();
        static readonly Color Star = new Color32(255, 209, 103, 255);
        static readonly Color Enemy = new Color32(255, 100, 116, 255);
        static readonly Color Interact = new Color32(111, 226, 242, 255);
        static readonly Color Route = new Color32(255, 237, 181, 230);
        internal MapHud(Transform parent, Font font, GameRoot game)
        {
            this.game = game;
            panel = Card(parent, "区域地图", 220, 100, 1480, 880, true);
            title = Label(panel, font, "", 32, 15, 1416, 62, 40, Gold);
            Block(panel, "地图底板", 32, 105, 1088, 733, Well);
            image = Node(panel, "地形图").gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            lakeRoute = Node(image.transform, "雾之湖主路线");
            player = Block(image.transform, "灵梦位置", 0, 0, 14, 14, Color.white);
            playerOutline = player.gameObject.AddComponent<Outline>();
            playerOutline.effectColor = Well;
            playerOutline.effectDistance = new Vector2(2, -2);
            var sidebar = Block(panel, "图例与目标", 1144, 105, 304, 733, Well).transform;
            Legend(sidebar, font, "灵梦", 34, Color.white);
            Legend(sidebar, font, "碎星", 82, Star);
            Legend(sidebar, font, "敌人", 130, Enemy);
            Legend(sidebar, font, "互动", 178, Interact);
            routeLegend = Node(sidebar, "路线图例");
            Place(routeLegend, 0, 0, 304, 733);
            Block(routeLegend, "主路线", 24, 236, 16, 4, Route);
            Label(routeLegend, font, "主路线", 50, 218, 230, 40);
            Block(sidebar, "图例分隔线", 22, 270, 260, 1, Rule);
            Label(sidebar, font, "当前目标", 22, 284, 260, 40, 24, Gold);
            objective = Label(sidebar, font, "", 22, 333, 260, 268, 24, Ink, TextAnchor.UpperLeft);
            Button(sidebar, font, "关闭地图 [M]", 22, 648, 260, () => game.MapOpen = false, out _, true);
        }

        static void Legend(Transform parent, Font font, string caption, int y, Color color)
        {
            Block(parent, caption, 24, y + 14, 12, 12, color);
            Label(parent, font, caption, 50, y, 230, 40);
        }

        internal void Refresh(bool visible)
        {
            Show(panel, visible);
            if (!visible)
                return;
            var world = game.World;
            var texture = world.MapTexture;
            title.text = (game.Save.stage == 0 ? "雾之湖" : game.Save.stage == 1 ? "红魔馆外围" : "红魔馆内部") + " · 区域地图";
            objective.text = world.Objective;
            if (image.texture != texture)
            {
                image.texture = texture;
                float scale = Mathf.Min(1088f / texture.width, 733f / texture.height);
                float width = texture.width * scale;
                float height = texture.height * scale;
                Place(image.rectTransform, 32 + (1088 - width) / 2, 105 + (733 - height) / 2, width, height);
                bool lake = world.SelectedName == "lake";
                playerOutline.enabled = lake;
                Show(lakeRoute, lake);
                Show(routeLegend, lake);
                if (lake)
                    DrawLakeRoute(world.SelectedPath);
            }

            int used = 0;
            foreach (var point in world.Points)
            {
                if (!point.go || !point.go.activeInHierarchy)
                    continue;
                if (used == markers.Count)
                {
                    markers.Add(Block(image.transform, "地图标记", 0, 0, 8, 8, Color.white));
                    player.transform.SetAsLastSibling();
                }

                var marker = markers[used++];
                Show(marker, true);
                marker.color = point.kind == 2 ? Star : point.kind == 1 ? Enemy : Interact;
                Mark(marker, point.kind == 1 ? (Vector2)point.go.transform.position : point.pos, 8);
            }

            for (int index = used; index < markers.Count; index++)
                Show(markers[index], false);
            Mark(player, game.Player.transform.position, 14);
        }

        void DrawLakeRoute(Vector2[] path)
        {
            for (int index = 1; index < path.Length; index++)
            {
                Vector2 start = MapPosition(path[index - 1]);
                Vector2 end = MapPosition(path[index]);
                Vector2 delta = end - start;
                Vector2 center = (start + end) * .5f;
                RectTransform segment;
                if (index > lakeRoute.childCount)
                {
                    var line = Block(lakeRoute, "路线段", 0, 0, 0, 0, Route);
                    segment = line.rectTransform;
                    segment.pivot = Vector2.one * .5f;
                }
                else
                    segment = (RectTransform)lakeRoute.GetChild(index - 1);

                Show(segment, true);
                Place(segment, center.x, center.y, delta.magnitude + 2, 3);
                segment.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(-delta.y, delta.x) * Mathf.Rad2Deg);
            }

            for (int index = path.Length - 1; index < lakeRoute.childCount; index++)
                Show(lakeRoute.GetChild(index), false);
        }

        Vector2 MapPosition(Vector2 position)
        {
            var bounds = game.World.Bounds;
            var rect = image.rectTransform.rect;
            // 先把世界坐标换算成地图范围内的比例，再乘界面上的地图尺寸，得到标记的显示位置。
            float x = Mathf.InverseLerp(bounds.xMin, bounds.xMax, position.x) * rect.width;
            float y = (1 - Mathf.InverseLerp(bounds.yMin, bounds.yMax, position.y)) * rect.height;
            return new Vector2(x, y);
        }

        void Mark(Image marker, Vector2 position, float size)
        {
            Vector2 at = MapPosition(position);
            Place(marker.rectTransform, at.x - size / 2, at.y - size / 2, size, size);
        }
    }
}
