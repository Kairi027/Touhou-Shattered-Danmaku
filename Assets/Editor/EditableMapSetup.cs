// 在 Unity 编辑器中生成和更新可编辑地图预制体、标记与预览资源。
using System;
using UnityEditor;
using UnityEngine;

namespace Suixingtan.Editor
{
    public static class EditableMapSetup
    {
        const string Root = "Assets/Resources/关卡地图";
        static readonly string[] Maps = {"lake", "gate", "floor1", "stairs", "floor2", "roofstairs", "roof"};
        // 读取地图资源，生成或更新各区域的编辑用预制体。
        [MenuItem("东方碎星谭/初始化可编辑地图预制体")]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(Root + "/可编辑地图"))
                AssetDatabase.CreateFolder(Root, "可编辑地图");
            foreach (string map in Maps)
            {
                string path = Root + "/可编辑地图/" + ExploreWorld.EditableMapName(map) + ".prefab";
                // Add the placement group in place so existing scenery edits are kept.
                var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!existing || !existing.GetComponentInChildren<SpriteRenderer>().sprite)
                    CreateMap(map, path);
                AddPlacements(map, path);
            }

            AssetDatabase.SaveAssets();
        }

        static void CreateMap(string map, string path)
        {
            var layout = JsonUtility.FromJson<ExploreWorld.MapLayoutData>(AssetDatabase.LoadAssetAtPath<TextAsset>(Root + "/" + map + ".json").text);
            var root = new GameObject(map);
            try
            {
                var background = new GameObject("地形底图");
                background.transform.SetParent(root.transform, false);
                background.AddComponent<SpriteRenderer>().sprite = ImportSprite(Root + "/" + map + ".png", .5f, layout.pixelsPerUnit);
                background.GetComponent<SpriteRenderer>().sortingOrder = -10;
                foreach (var entry in layout.props)
                {
                    var item = new GameObject(entry.label);
                    item.transform.SetParent(root.transform, false);
                    item.transform.localPosition = Position(layout, entry.x, entry.y);
                    var view = item.AddComponent<SpriteRenderer>();
                    view.sprite = ImportSprite(Root + "/地图物件贴图/" + entry.art + ".png", entry.pivot, layout.pixelsPerUnit);
                    view.sortingOrder = entry.layer;
                    var scenery = item.AddComponent<MapScenery>();
                    scenery.sortByFeet = entry.layer == 1000;
                    if (entry.solidWidth > 0)
                    {
                        var collider = item.AddComponent<BoxCollider2D>();
                        collider.isTrigger = entry.label.Contains("桥");
                        collider.offset = new Vector2(entry.offsetX, entry.offsetY) / layout.pixelsPerUnit;
                        collider.size = new Vector2(entry.solidWidth, entry.solidHeight) / layout.pixelsPerUnit;
                    }

                    if (entry.exitPoint)
                    {
                        var exit = new GameObject("楼层切换点");
                        exit.transform.SetParent(item.transform);
                        exit.transform.position = Position(layout, entry.exitX, entry.exitY);
                        scenery.exitPoint = exit.transform;
                    }
                }

                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        static Vector2 Position(ExploreWorld.MapLayoutData layout, float x, float y) => new Vector2(x - layout.width * .5f, layout.height * .5f - y) / layout.pixelsPerUnit;
        // 把散落在根节点的景物移到分类下。SetParent 的第二个参数为 true，整理层级时保持世界位置。
        // 只整理预制体层级。SetParent 的第二个参数为 true，表示换父对象时保留景物的世界位置。
        static bool GroupScenery(Transform root, Transform group)
        {
            bool changed = false;
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                var item = root.GetChild(i);
                if (item == group)
                    continue;
                string category = item.name switch
                {
                    "地形底图" or "浅水池 · 血月倒影" => "地形",
                    "松树" or "草丛" or "仙人掌" or "花丛" or "绿篱花坛" => "植被",
                    "岩石" => "岩石",
                    "木桥" or "护城河吊桥" or "庭院大门" or "庭院喷泉" or "城堡外墙" or "柱子" or "楼梯梯段" or "窗户" or "一层出口楼梯" or "二层出口楼梯" => "建筑与通道",
                    "蜡烛" or "血月" => "光照与氛围",
                    _ => "装饰与家具"
                };
                var folder = group.Find(category);
                if (!folder)
                    folder = Child(group, category, Vector2.zero).transform;
                if (category == "植被" || item.name == "蜡烛")
                {
                    string label = item.name + "组";
                    var typeFolder = folder.Find(label);
                    folder = typeFolder ? typeFolder : Child(folder, label, Vector2.zero).transform;
                }

                item.SetParent(folder, true);
                changed = true;
            }

            return changed;
        }

        // 在地图中创建供运行时读取的实体标记。
        static void AddPlacements(string map, string path)
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var layout = JsonUtility.FromJson<ExploreWorld.MapLayoutData>(AssetDatabase.LoadAssetAtPath<TextAsset>(Root + "/" + map + ".json").text);
                var group = root.transform.Find("可编辑关卡物件");
                if (group)
                {
                    bool encountersChanged = UpdateEncounters(root, group, map, layout);
                    if (GroupScenery(root.transform, group) || encountersChanged)
                        SavePrefab(root, path);
                    return;
                }

                group = Child(root.transform, "可编辑关卡物件", Vector2.zero).transform;
                group.SetAsFirstSibling();
                GroupScenery(root.transform, group);
                var route = Array.ConvertAll(layout.path, p => Position(layout, p.x, p.y));
                var distances = new float[route.Length];
                for (int i = 1; i < route.Length; i++)
                    distances[i] = distances[i - 1] + Vector2.Distance(route[i - 1], route[i]);
                float length = distances[distances.Length - 1];
                Vector2 Along(float distance)
                {
                    distance = Mathf.Clamp(distance, 0, length);
                    for (int i = 1; i < route.Length; i++)
                        if (distance <= distances[i])
                            return Vector2.Lerp(route[i - 1], route[i], Mathf.InverseLerp(distances[i - 1], distances[i], distance));
                    return route[route.Length - 1];
                }

                var aprons = new Rect[2];
                if (map != "floor2")
                {
                    var houses = Child(group, "服务小屋", Vector2.zero).transform;
                    Vector2 near = Along(.8f);
                    Vector2 direction = (Along(1f) - Along(.6f)).normalized;
                    for (int i = 0; i < aprons.Length; i++)
                    {
                        bool shop = i == 1;
                        Vector2 door = near + new Vector2(-direction.y, direction.x) * (shop ? 3.8f : -3.8f);
                        var house = Placement(houses, shop ? "香火商店 · 小屋" : "存档小屋 · 休息 / 升级", door, shop ? MapPlacement.Role.Shop : MapPlacement.Role.SaveHouse);
                        Box(house.gameObject, new Vector2(0, 1.7f), new Vector2(2.6f, 2.2f), false);
                        AddSprite(house.gameObject, WorldSprite(shop ? "service-shop-house" : "service-save-house", .1f), new Vector2(3.4f, 3.8f), 1000, true);
                        var apron = new Rect(new Vector2(Mathf.Min(near.x, door.x) - 1.9f, Mathf.Min(near.y, door.y) - 1.1f), new Vector2(Mathf.Abs(near.x - door.x) + 3.8f, Mathf.Abs(near.y - door.y) + 2.3f));
                        aprons[i] = apron;
                        var walkway = Child(house.transform, "入口通行区", apron.center - door);
                        Box(walkway, Vector2.zero, apron.size, true);
                        AddSprite(walkway, WorldSprite("route-stone"), apron.size, -9, imageName: "小屋入口石坪");
                        if (shop)
                        {
                            var sign = Child(house.transform, "商店招牌", Vector2.up * 3.8f);
                            house.shopSign = sign.AddComponent<TextMesh>();
                            house.shopSign.text = "香火商店";
                            house.shopSign.fontSize = 32;
                            house.shopSign.characterSize = .07f;
                            house.shopSign.anchor = TextAnchor.LowerCenter;
                            sign.GetComponent<MeshRenderer>().sortingOrder = 1800;
                        }
                    }
                }

                if (layout.trees != null && layout.trees.Length > 0)
                {
                    var trees = Child(group, "松树", Vector2.zero).transform;
                    for (int i = 0; i < layout.trees.Length; i++)
                    {
                        var tree = layout.trees[i];
                        var go = Child(trees, "松树 " + (i + 1), Position(layout, tree.x, tree.y));
                        var sprite = ImportSprite(Root + "/" + tree.art + ".png", .15f, layout.pixelsPerUnit);
                        AddSprite(go, sprite, sprite.bounds.size, 1000, true);
                    }
                }

                bool lake = map == "lake", gate = map == "gate";
                if (lake || gate || map == "floor1")
                {
                    var guides = Child(group, "向导", Vector2.zero).transform;
                    var preview = ImportSprite(Root + "/地图物件贴图/guide-preview.png", .2f, 22.222222f);
                    var first = Placement(guides, "入口向导 · 交谈", Along(length * (lake ? .075f : .045f)), MapPlacement.Role.Guide);
                    var second = Placement(guides, "沿途向导 · 交谈", Along(length * (lake ? .36f : gate ? .49f : .48f)), MapPlacement.Role.Guide, 1);
                    AddSprite(first.gameObject, preview, preview.bounds.size, 1000, true);
                    AddSprite(second.gameObject, preview, preview.bounds.size, 1000, true);
                }

                if (lake)
                {
                    var exit = Placement(group, "冰湖出口标记", Position(layout, 1260, 153), MapPlacement.Role.LakeExit);
                    AddSprite(exit.gameObject, WorldSprite("route-rest"), Vector2.one, 20);
                }

                if (gate)
                {
                    var left = Placement(group, "正门左门扇", Position(layout, 496, 307), MapPlacement.Role.LeftDoor);
                    var right = Placement(group, "正门右门扇", Position(layout, 525, 307), MapPlacement.Role.RightDoor);
                    AddSprite(left.gameObject, WorldSprite("castle-door-left"), new Vector2(1.8f, 4.05f), 10);
                    AddSprite(right.gameObject, WorldSprite("castle-door-right"), new Vector2(1.8f, 4.05f), 10);
                }

                if (lake || gate || map == "stairs" || map == "roof")
                {
                    Vector2 boss = ExploreWorld.ArenaPixels(map).center;
                    Placement(group, "守关 Boss 出现位置", map == "roof" ? new Vector2(0, 11.5f) : Position(layout, boss.x, boss.y) + Vector2.up * 1.5f, MapPlacement.Role.Boss);
                }

                Vector2[] waves = Array.Empty<Vector2>();
                if (lake)
                    waves = Array.ConvertAll(layout.waves, p => Position(layout, p.x, p.y));
                if (gate)
                    waves = Array.ConvertAll(new[]{.14f, .23f, .32f, .41f, .57f, .64f, .71f, .77f, .81f}, f => Along(length * f));
                if (map == "floor1" || map == "floor2")
                {
                    waves = new Vector2[map == "floor1" ? 7 : 6];
                    for (int i = 0; i < waves.Length; i++)
                        waves[i] = Along(length * (.13f + i * .105f));
                }

                if (waves.Length > 0)
                {
                    var encounters = Child(group, "巡逻队出现位置", Vector2.zero).transform;
                    for (int i = 0; i < waves.Length; i++)
                        Placement(encounters, "巡逻队 " + (i + 1), waves[i], MapPlacement.Role.LegacyWave, i);
                    var supplies = Child(group, "探索补给", Vector2.zero).transform;
                    var walk = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/" + map + "-walk.png");
                    var bridges = root.GetComponentsInChildren<BoxCollider2D>();
                    var pickup = WorldSprite("pickup");
                    for (int i = 0; i < 3; i++)
                    {
                        Vector2 center = Along(length * (.20f + i * .22f));
                        for (int side = 1; side >= -1; side -= 2)
                        {
                            Vector2 at = center + Vector2.right * side * 1.8f;
                            if (!Walkable(at, layout, walk, aprons, bridges))
                                continue;
                            var supply = Placement(supplies, "探索补给 · 碎星 " + (i + 1), at, MapPlacement.Role.Supply, i);
                            AddSprite(supply.gameObject, pickup, new Vector2(.65f, .65f), 1000, true);
                            break;
                        }
                    }
                }

                UpdateEncounters(root, group, map, layout);
                SavePrefab(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static void SavePrefab(GameObject root, string path)
        {
            if (!PrefabUtility.SaveAsPrefabAsset(root, path))
                throw new InvalidOperationException("保存地图预制体失败 " + path);
        }

        // 更新敌人与首领的遭遇布置。
        static bool UpdateEncounters(GameObject root, Transform group, string map, ExploreWorld.MapLayoutData layout)
        {
            bool changed = false;
            var legacy = group.Find("巡逻队出现位置");
            if (legacy)
            {
                var patrols = Child(group, "巡逻小怪", Vector2.zero).transform;
                var walk = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/" + map + "-walk.png");
                var colliders = root.GetComponentsInChildren<BoxCollider2D>();
                var preview = CharacterPreview("daiyousei");
                var alternate = CharacterPreview("lily_black");
                foreach (Transform marker in legacy)
                {
                    int index = marker.GetComponent<MapPlacement>().index;
                    int style = index < 4 ? 0 : 1;
                    var sprite = style == 0 ? preview : alternate;
                    Vector2 center = marker.position;
                    int count = map == "lake" ? 3 : 4;
                    for (int i = 0; i < count; i++)
                    {
                        Vector2 home = center;
                        for (int candidate = 0; candidate < 32; candidate++)
                        {
                            float angle = i * 1.618f + candidate * .39f + index * .71f;
                            float distance = 1.4f + candidate % 3 * .4f;
                            Vector2 at = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
                            if (!PatrolGround(at, layout, walk, colliders))
                                continue;
                            home = at;
                            break;
                        }

                        if (!PatrolGround(home, layout, walk, colliders))
                            continue;
                        var enemy = Placement(patrols, "巡逻妖精", home, MapPlacement.Role.Patrol, style);
                        AddCharacterSprite(enemy.gameObject, sprite);
                    }
                }

                UnityEngine.Object.DestroyImmediate(legacy.gameObject);
                changed = true;
            }

            var boss = group.Find("守关 Boss 出现位置");
            if (boss)
            {
                string character = map == "lake" ? "cirno" : map == "gate" ? "meiling" : map == "stairs" ? "sakuya" : "remilia";
                boss.name = map == "lake" ? "琪露诺" : map == "gate" ? "红美铃" : map == "stairs" ? "十六夜咲夜" : "蕾米莉亚";
                AddCharacterSprite(boss.gameObject, CharacterPreview(character));
                changed = true;
            }

            if (map == "floor2" && !group.Find("图书馆服务点"))
            {
                var oldHouses = group.Find("服务小屋");
                if (oldHouses)
                    UnityEngine.Object.DestroyImmediate(oldHouses.gameObject);
                var library = Child(group, "图书馆服务点", Vector2.zero).transform;
                var save = Placement(library, "上方图书馆 · 存档", Position(layout, 345, 113), MapPlacement.Role.SaveHouse);
                var shop = Placement(library, "下方图书馆 · 香火商店", Position(layout, 750, 498), MapPlacement.Role.Shop);
                ServiceLabel(save, "存档");
                ServiceLabel(shop, "香火商店");
                changed = true;
            }

            return changed;
        }

        static void ServiceLabel(MapPlacement service, string text)
        {
            var label = Child(service.transform, text, Vector2.up * 1.5f).AddComponent<TextMesh>();
            label.text = text;
            label.fontSize = 32;
            label.characterSize = .07f;
            label.anchor = TextAnchor.LowerCenter;
            label.GetComponent<MeshRenderer>().sortingOrder = 1800;
        }

        static Sprite CharacterPreview(string character) => ImportSprite(Root + "/地图物件贴图/" + character + "-preview.png", .2f, 22.222222f);
        static void AddCharacterSprite(GameObject go, Sprite sprite)
        {
            go.AddComponent<SpriteRenderer>().sprite = sprite;
            go.AddComponent<MapScenery>().sortByFeet = true;
        }

        static bool PatrolGround(Vector2 at, ExploreWorld.MapLayoutData layout, Texture2D walk, BoxCollider2D[] colliders)
        {
            if (!Walkable(at, layout, walk, Array.Empty<Rect>(), colliders))
                return false;
            foreach (var collider in colliders)
            {
                if (!collider.enabled || collider.isTrigger)
                    continue;
                Vector2 local = (Vector2)collider.transform.InverseTransformPoint(at) - collider.offset;
                if (Mathf.Abs(local.x) < collider.size.x * .5f + .28f && Mathf.Abs(local.y) < collider.size.y * .5f + .28f)
                    return false;
            }

            return true;
        }

        static bool Walkable(Vector2 p, ExploreWorld.MapLayoutData layout, Texture2D walk, Rect[] aprons, BoxCollider2D[] bridges)
        {
            foreach (var apron in aprons)
                if (apron.Contains(p))
                    return true;
            foreach (var bridge in bridges)
            {
                if (!bridge.enabled || !bridge.isTrigger || !bridge.gameObject.activeInHierarchy)
                    continue;
                Vector2 local = (Vector2)bridge.transform.InverseTransformPoint(p) - bridge.offset;
                if (Mathf.Abs(local.x) < bridge.size.x * .5f && Mathf.Abs(local.y) < bridge.size.y * .5f)
                    return true;
            }

            int x = Mathf.FloorToInt(p.x * layout.pixelsPerUnit + layout.width * .5f);
            int y = Mathf.FloorToInt(p.y * layout.pixelsPerUnit + layout.height * .5f);
            return x >= 0 && x < walk.width && y >= 0 && y < walk.height && walk.GetPixel(x, y).r > .5f;
        }

        static GameObject Child(Transform parent, string name, Vector2 at)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            return go;
        }

        static MapPlacement Placement(Transform parent, string name, Vector2 at, MapPlacement.Role role, int index = 0)
        {
            var item = Child(parent, name, at).AddComponent<MapPlacement>();
            item.role = role;
            item.index = index;
            return item;
        }

        static void Box(GameObject go, Vector2 offset, Vector2 size, bool walkable)
        {
            var box = go.AddComponent<BoxCollider2D>();
            box.offset = offset;
            box.size = size;
            box.isTrigger = walkable;
        }

        static Sprite WorldSprite(string name, float pivot = .5f) => ImportSprite(Root + "/地图物件贴图/" + name + ".png", pivot, 32);
        static void AddSprite(GameObject go, Sprite sprite, Vector2 size, int order, bool sortByFeet = false, string imageName = "外观")
        {
            // Keep the editable anchor at unit scale so its collisions and children stay in map units.
            var image = go.GetComponent<MapPlacement>()?.role == MapPlacement.Role.Guide ? go : Child(go.transform, imageName, Vector2.zero);
            image.transform.localScale = new Vector3(size.x / sprite.bounds.size.x, size.y / sprite.bounds.size.y, 1);
            var renderer = image.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = sortByFeet ? 1000 - Mathf.RoundToInt(image.transform.position.y * 10) : order;
            if (sortByFeet)
                image.AddComponent<MapScenery>().sortByFeet = true;
        }

        static Sprite ImportSprite(string path, float pivot, float ppu)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            var existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (existing && Mathf.Approximately(existing.pixelsPerUnit, ppu) && Mathf.Approximately(existing.pivot.y / existing.rect.height, pivot))
                return existing;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = ppu;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = new Vector2(.5f, pivot);
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (!sprite)
                throw new System.InvalidOperationException("Missing scenery sprite: " + path);
            return sprite;
        }
    }
}
