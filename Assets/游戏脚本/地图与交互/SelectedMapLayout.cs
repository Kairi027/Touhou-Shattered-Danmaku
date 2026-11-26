// 实现当前可编辑地图的加载与区域切换，接入预制体、通行蒙版、实体摆放和交互。
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Suixingtan
{
    public partial class ExploreWorld
    {
        [Serializable]
        public class MapTreeData
        {
            public float x, y, width, height;
            public string art;
        }

        [Serializable]
        public class MapPropData
        {
            public string art, label;
            public float x, y, pivot, solidWidth, solidHeight, offsetX, offsetY, exitX, exitY;
            public int layer;
            public bool exitPoint;
        }

        BoxCollider2D[] editableColliders = Array.Empty<BoxCollider2D>();
        MapScenery[] editableScenery = Array.Empty<MapScenery>();
        Transform editableExit, lakeExit;
        Point selectedBoss;
        readonly HashSet<Point> openedServices = new HashSet<Point>();
        Vector2 leftDoorOrigin, rightDoorOrigin;
        // 对应地图布局资源中的路线、物件与地形等数据。
        [Serializable]
        public class MapLayoutData
        {
            public int width, height;
            public float pixelsPerUnit = 16;
            public Vector2[] path, waves;
            public MapTreeData[] trees;
            public MapPropData[] props;
        }

        public bool SelectedMap => true;
        // 这个开关使 ExploreWorld.Build 进入 LoadSelected 分支。
        MapLayoutData selectedData;
        Texture2D selectedWalk, selectedFatal;
        Color32[] selectedCells, fatalCells;
        SpriteRenderer selectedRenderer;
        GameObject selectedRipples;
        Sprite selectedSprite;
        string selectedName;
        Vector2[] selectedPath;
        float[] selectedDistances;
        float selectedLength, selectedThunder;
        readonly List<Rect> serviceAprons = new List<Rect>(), serviceBuildings = new List<Rect>();
        LakeFloe[] lakeFloes = Array.Empty<LakeFloe>();
        LakeScenery lakeScenery;
        internal bool UsesLakeModels => lakeScenery;
        internal Vector3 LakePoint(Vector2 at, float above = 0) => new Vector3(at.x, at.y, -(lakeScenery.SurfaceHeight(at) + above));
        public Vector2[] SelectedPath => selectedPath;
        public string SelectedName => selectedName;
        float MapPPU => selectedData == null ? 16 : Mathf.Max(1, selectedData.pixelsPerUnit);
        // 地图 JSON 从左上角记录像素坐标。Unity 以地图中心为原点，Y 轴向上，因此要翻转 Y 并除以每单位像素数。
        public Vector2 MapPoint(float x, float y) => new Vector2((x - selectedData.width * .5f) / MapPPU, (selectedData.height * .5f - y) / MapPPU);
        Vector2 MapPoint(Vector2 p) => MapPoint(p.x, p.y);
        Rect MapRect(float x, float y, float w, float h) => new Rect(MapPoint(x, y + h), new Vector2(w, h) / MapPPU);
        public Rect SelectedBounds => selectedData == null ? new Rect(-50, -50, 100, 100) : new Rect(-selectedData.width / (2 * MapPPU), -selectedData.height / (2 * MapPPU), selectedData.width / MapPPU, selectedData.height / MapPPU);
        public Vector2 SelectedEntry => selectedPath == null ? Vector2.zero : selectedPath[0];
        public static Rect ArenaPixels(string map)
        {
            if (map == "lake")
                return new Rect(1105, 120, 180, 118);
            if (map == "gate")
                return new Rect(220, 410, 580, 240);
            if (map == "roof")
                return new Rect(155, 186, 590, 368);
            return new Rect(270, 265, 360, 170);
        }

        public Rect SelectedArena
        {
            get
            {
                Rect area = ArenaPixels(selectedName);
                return MapRect(area.x, area.y, area.width, area.height);
            }
        }

        public Vector2 SelectedCheckpoint => GameRoot.I.Save.stage == 0 ? MapPoint(1155, 253) : GameRoot.I.Save.stage == 1 ? MapPoint(511, 660) : IsRoof ? MapPoint(450, 608) : MapPoint(322, 473);
        public string SelectedRegion
        {
            get
            {
                int s = GameRoot.I.Save.stage, r = GameRoot.I.Save.region;
                if (s == 0)
                {
                    float a = SelectedAlong(GameRoot.I.Player.transform.position);
                    return a < selectedDistances[5] ? "晴岚松林" : a < selectedDistances[10] ? "层岩崖谷" : a < selectedDistances[12] ? "花草高原" : "江桥与冰湖";
                }

                if (s == 1)
                    return SelectedAlong(GameRoot.I.Player.transform.position) < selectedLength * .50f ? "落日赤丘" : "蔷薇庭院与城堡正门";
                return r == 0 ? "夜藏书馆 · 一层曲廊" : r == 2 ? "熄烛楼梯间 · 咲夜平台" : r == 3 ? "夜藏书馆 · 二层曲廊" : r == 4 ? "通往露台的烛光楼梯" : "血月露台";
            }
        }

        public string SelectedObjective
        {
            get
            {
                var save = GameRoot.I.Save;
                if (save.stage == 0)
                    return save.storyStep >= 5 ? "冰湖已安定，前往冰面东北侧出口" : "沿林道过桥，前往冰面挑战琪露诺";
                if (save.stage == 1)
                    return save.storyStep >= 5 ? "正门已打开，走过门槛进入红魔馆" : "穿过吊桥，前往门前广场挑战美铃";
                if (IsRoof)
                    return "前往露台挑战蕾米莉亚";
                if (save.region == 2)
                    return save.storyStep >= 5 ? "沿平台北侧楼梯登上二层" : "前往平台挑战咲夜";
                if (save.region == 4)
                    return "沿烛光楼梯登上露天顶层";
                return "沿长廊前往下一段楼梯";
            }
        }

        float SelectedAlong(Vector2 p)
        {
            if (selectedPath == null)
                return 0;
            float best = float.MaxValue, result = 0;
            for (int i = 1; i < selectedPath.Length; i++)
            {
                Vector2 a = selectedPath[i - 1], v = selectedPath[i] - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, v) / Mathf.Max(.0001f, v.sqrMagnitude));
                float dd = (p - a - v * t).sqrMagnitude;
                if (dd < best)
                {
                    best = dd;
                    result = selectedDistances[i - 1] + v.magnitude * t;
                }
            }

            return result;
        }

        Vector2 SelectedAt(float at)
        {
            at = Mathf.Clamp(at, 0, selectedLength);
            for (int i = 1; i < selectedPath.Length; i++)
                if (at <= selectedDistances[i])
                    return Vector2.Lerp(selectedPath[i - 1], selectedPath[i], Mathf.InverseLerp(selectedDistances[i - 1], selectedDistances[i], at));
            return selectedPath[selectedPath.Length - 1];
        }

        public Vector2 SelectedLocal(Vector2 p)
        {
            float at = SelectedAlong(p);
            Vector2 center = SelectedAt(at), dir = (SelectedAt(at + .1f) - SelectedAt(at - .1f)).normalized;
            return new Vector2(-54 + at / Mathf.Max(1, selectedLength) * 64, Vector2.Dot(p - center, new Vector2(-dir.y, dir.x)));
        }

        public Vector2 SelectedPosition(Vector2 p) => p; // Selected maps store all interaction coordinates in world space.
        // 将场景坐标换回纹理像素。红色通道大于 127 表示该点位于这张遮罩标记的区域。
        bool SelectedPixel(Vector2 p, Color32[] cells)
        {
            if (selectedData == null || cells == null)
                return false;
            int x = Mathf.FloorToInt(p.x * MapPPU + selectedData.width * .5f), y = Mathf.FloorToInt(p.y * MapPPU + selectedData.height * .5f);
            return x >= 0 && y >= 0 && x < selectedData.width && y < selectedData.height && cells[y * selectedData.width + x].r > 127;
        }

        bool SelectedLand(Vector2 p)
        {
            if (!SelectedBounds.Contains(p))
                return false;
            if (selectedName == "lake")
                return !SelectedFatal(p);
            if (selectedName == "gate")
                return OutdoorGateLand(p);
            foreach (var apron in serviceAprons)
                if (apron.Contains(p))
                    return true;
            if (OnSceneryCollider(p, true))
                return true;
            return SelectedPixel(p, selectedCells);
        }

        bool SelectedSolid(Vector2 p)
        {
            if (LakeGroundBlocked(p))
                return true;
            if (OnSceneryCollider(p, false))
                return true;
            foreach (var house in serviceBuildings)
                if (house.Contains(p))
                    return true;
            return false;
        }

        static bool InsideScenery(BoxCollider2D collider, Vector2 point)
        {
            Vector2 local = (Vector2)collider.transform.InverseTransformPoint(point) - collider.offset;
            return Mathf.Abs(local.x) < collider.size.x * .5f && Mathf.Abs(local.y) < collider.size.y * .5f;
        }

        public bool SelectedFatal(Vector2 p) => SelectedPixel(p, fatalCells) && !OnLakeFloe(p);
        // 将存档坐标修正为当前地图可站立的位置。
        public Vector2 SelectedSafeSpawn(Vector2 p) => Fits(p) ? p : SelectedEntry;
        // 由关卡和区域选择地图，读取布局、贴图、通行数据和实体。
        // 关卡编号决定地图大类，红魔馆内部再用 region 区分楼层和楼梯。同名地图资源提供底图、路线和通行遮罩。
        void LoadSelected()
        {
            var s = GameRoot.I.Save;
            selectedName = s.stage == 0 ? "lake" : s.stage == 1 ? "gate" : s.region == 2 ? "stairs" : s.region == 3 ? "floor2" : s.region == 4 ? "roofstairs" : s.region == 1 ? "roof" : "floor1";
            // 关卡 0 加载雾之湖，关卡 1 加载红魔馆正门，关卡 2 再按 region 选择区域。
            selectedData = JsonUtility.FromJson<MapLayoutData>(Resources.Load<TextAsset>("关卡地图/" + selectedName).text);
            selectedWalk = Resources.Load<Texture2D>("关卡地图/" + selectedName + "-walk");
            // 先缓存通行蒙版的像素。移动检测只需要按坐标读数组，不必每次访问贴图。
            selectedCells = selectedWalk.GetPixels32();
            // 缓存通行蒙版像素供地图判定读取。
            selectedFatal = s.stage == 0 ? Resources.Load<Texture2D>("关卡地图/lake-fatal") : null;
            fatalCells = selectedFatal ? selectedFatal.GetPixels32() : null;
            selectedPath = Array.ConvertAll(selectedData.path, MapPoint);
            selectedDistances = new float[selectedPath.Length];
            for (int i = 1; i < selectedPath.Length; i++)
                selectedDistances[i] = selectedDistances[i - 1] + Vector2.Distance(selectedPath[i - 1], selectedPath[i]);
            selectedLength = selectedDistances[selectedDistances.Length - 1];
            serviceAprons.Clear();
            serviceBuildings.Clear();
            lakeFloes = Array.Empty<LakeFloe>();
            var tex = Resources.Load<Texture2D>("关卡地图/" + selectedName);
            selectedSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), Vector2.one * .5f, MapPPU);
            var go = new GameObject("选定地图 · " + selectedName);
            go.transform.SetParent(root);
            selectedRenderer = go.AddComponent<SpriteRenderer>();
            selectedRenderer.sprite = selectedSprite;
            selectedRenderer.sortingOrder = -10;
            var prefab = Resources.Load<GameObject>("关卡地图/可编辑地图/" + EditableMapName(selectedName));
            // 这里实例化的是用户可以编辑的预制体。其位置、外观和交互标记会作为本次游戏的初始地图。
            Transform placements = null;
            if (prefab)
            {
                var scenery = Instantiate(prefab, root);
                scenery.name = "可编辑地图景物";
                placements = scenery.transform.Find("可编辑关卡物件");
                go.SetActive(false);
                var terrain = scenery.transform.Find("可编辑关卡物件/地形/地形底图") ?? scenery.transform.Find("地形底图");
                selectedRenderer = terrain.GetComponent<SpriteRenderer>();
                if (selectedName == "lake")
                    lakeFloes = scenery.GetComponentsInChildren<LakeFloe>(true);
                editableColliders = scenery.GetComponentsInChildren<BoxCollider2D>(true);
                editableScenery = scenery.GetComponentsInChildren<MapScenery>(true);
                foreach (var item in editableScenery)
                    if (item.exitPoint)
                        editableExit = item.exitPoint;
            }

            MapTexture = new Texture2D(tex.width / 4, tex.height / 4, TextureFormat.RGB24, false)
            {filterMode = FilterMode.Point};
            SelectedUpdateMap();
            if (placements)
                LoadMapPlacements(placements);
            // 有预制体摆放节点时按照节点登记关卡物件，否则走下面的数据分支。
            else
            {
                if (selectedData.trees != null)
                    foreach (var tree in selectedData.trees)
                    {
                        var t = Resources.Load<Texture2D>("关卡地图/" + tree.art);
                        var obj = new GameObject("松树 · 正确脚点遮挡");
                        obj.transform.SetParent(root);
                        obj.transform.position = MapPoint(tree.x, tree.y);
                        var sr = obj.AddComponent<SpriteRenderer>();
                        sr.sprite = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .15f), MapPPU);
                        sr.sortingOrder = 1000 - Mathf.RoundToInt(obj.transform.position.y * 10);
                    }

                // NPCs are real actors, never baked into the map image.
                if (s.stage < 2 || s.region == 0)
                {
                    Add(SelectedAt(selectedLength * (s.stage == 0 ? .075f : .045f)), 4, 0, "入口向导 · 交谈", null);
                    Add(SelectedAt(selectedLength * (s.stage == 0 ? .36f : s.stage == 1 ? .49f : .48f)), 4, 1, "沿途向导 · 交谈", null);
                }

                AddServiceHouse(.8f, -1, false);
                AddServiceHouse(.8f, 1, true);
                if (s.stage == 1)
                {
                    doorLeft = Art("正门左门扇", "castle-door-left", MapPoint(496, 307), new Vector2(1.8f, 4.05f), 10);
                    doorRight = Art("正门右门扇", "castle-door-right", MapPoint(525, 307), new Vector2(1.8f, 4.05f), 10);
                }

                if (s.stage == 0)
                {
                    Art("冰湖出口标记", "route-rest", MapPoint(1260, 153), new Vector2(1, 1), 20);
                }

                // Supply corners are reachable short detours beside the main path.
                if (s.stage < 2 || s.region == 0 || s.region == 3)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        int ix = s.stage * 3 + i;
                        if (s.collected[ix])
                            continue;
                        Vector2 q = SelectedAt(selectedLength * (.20f + i * .22f));
                        for (int side = 1; side >= -1; side -= 2)
                        {
                            Vector2 at = q + Vector2.right * side * 1.8f;
                            if (SelectedLand(at))
                            {
                                Add(at, 2, i, "探索补给 · 碎星", "pickup");
                                break;
                            }
                        }
                    }
                }

                lakeExit = null;
                if (doorLeft)
                    leftDoorOrigin = doorLeft.transform.position;
                if (doorRight)
                    rightDoorOrigin = doorRight.transform.position;
            }

            if (!placements && HasSelectedBoss(s) && s.storyStep < 5)
                selectedBoss = RegisterFallbackBoss(s);
            if (IsRoof && !prefab)
                selectedRipples = Art("血月水面涟漪", "selected-roof-ripple-0", Vector2.zero, SelectedBounds.size, -8);
            if (selectedName == "stairs")
                PrepareStairLighting();
            PrepareLakeGrounding();
            PlaceRoadPatrols();
            RefreshSelectedStory();
            Debug.Log("SXT_SELECTED_MAP " + selectedName + " route=" + selectedLength);
        }

        public static string EditableMapName(string map) => map switch
        {
            "lake" => "雾之湖",
            "gate" => "红魔馆正门",
            "floor1" => "红魔馆一楼",
            "stairs" => "一楼至二楼楼梯",
            "floor2" => "红魔馆二楼",
            "roofstairs" => "通往屋顶的楼梯",
            "roof" => "屋顶",
            _ => map
        };
        void BuildLakeModels()
        {
            var models = new GameObject("雾之湖立体景物");
            models.transform.SetParent(root, false);
            lakeScenery = models.AddComponent<LakeScenery>();
            lakeScenery.Build(MapPoint, SelectedBounds, selectedPath);
            selectedRenderer.enabled = false;
            foreach (var sprite in root.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (sprite == selectedRenderer || !sprite.enabled || sprite.GetComponent<CharacterArt>())
                    continue;
                string name = sprite.name == "外观" ? sprite.transform.parent.name : sprite.name;
                lakeScenery.Convert(sprite, name);
            }

            foreach (var character in root.GetComponentsInChildren<CharacterArt>(true))
                character.UseLakeModel(true);
            GameRoot.I.Player.GetComponent<CharacterArt>().UseLakeModel(true);
        }

        // 读取地图预制体上的摆放标记，注册交互点与遭遇实体。
        // MapPlacement 是预制体上的用途标记。这里把同一批摆放物件登记成向导、服务点、补给或敌人。
        // MapPlacement 是编辑器里的标记。加载时再按角色登记存档点、商店、补给或敌人。
        void LoadMapPlacements(Transform placements)
        {
            foreach (var item in placements.GetComponentsInChildren<MapPlacement>(true))
            {
                var go = item.gameObject;
                if (!go.activeInHierarchy)
                    continue;
                Vector2 position = item.transform.position;
                switch (item.role)
                {
                    case MapPlacement.Role.SaveHouse:
                        RegisterMapPoint(item, 0);
                        HideServiceLabels(go);
                        break;
                    case MapPlacement.Role.Shop:
                        RegisterMapPoint(item, 5);
                        HideServiceLabels(go);
                        break;
                    case MapPlacement.Role.Guide:
                        go.AddComponent<CharacterArt>().Configure("lily_white");
                        RegisterMapPoint(item, 4);
                        break;
                    case MapPlacement.Role.Supply:
                        if (GameRoot.I.Save.collected[GameRoot.I.Save.stage * 3 + item.index])
                            go.SetActive(false);
                        else
                            RegisterMapPoint(item, 2);
                        break;
                    case MapPlacement.Role.LeftDoor:
                        doorLeft = go;
                        leftDoorOrigin = position;
                        break;
                    case MapPlacement.Role.RightDoor:
                        doorRight = go;
                        rightDoorOrigin = position;
                        break;
                    case MapPlacement.Role.LakeExit:
                        lakeExit = item.transform;
                        break;
                    case MapPlacement.Role.Boss:
                        var save = GameRoot.I.Save;
                        if (save.storyStep >= 5)
                            go.SetActive(false);
                        else
                            selectedBoss = RegisterMapEnemy(go, IsRoof ? 3 : 2, CharacterArt.Boss(save.stage, IsRoof ? 3 : 2));
                        break;
                    case MapPlacement.Role.Patrol:
                        int style = Mathf.Clamp(item.index, 0, 1);
                        RegisterMapEnemy(go, style, style == 0 ? "daiyousei" : "lily_black");
                        break;
                }
            }
        }

        static bool HasSelectedBoss(SaveData save) => save.stage < 2 || save.region == 2 || save.region == 1;
        // 将编辑器摆放的敌人标记交给战斗系统。
        Point RegisterMapEnemy(GameObject go, int id, string character)
        {
            go.AddComponent<CharacterArt>().Configure(character);
            var point = new Point{pos = go.transform.position, kind = 1, id = id, title = go.name, go = go};
            GameRoot.I.Battle.AddEnemy(point, GameRoot.I.Save.stage);
            return point;
        }

        Point RegisterFallbackBoss(SaveData save)
        {
            int id = IsRoof ? 3 : 2;
            var point = Add(SelectedArena.center + Vector2.up * 1.5f, 1, id, IsRoof ? "蕾米莉亚" : save.stage == 0 ? "琪露诺" : save.stage == 1 ? "红美铃" : "十六夜咲夜", null);
            GameRoot.I.Battle.AddEnemy(point, save.stage);
            return point;
        }

        void RegisterMapPoint(MapPlacement item, int kind)
        {
            Vector2 position = item.transform.position;
            if ((kind == 0 || kind == 5) && !SafeServiceGround(position))
            {
                const float step = .35f;
                for (int ring = 1; ring <= 5; ring++)
                {
                    bool found = false;
                    for (int direction = 0; direction < 8; direction++)
                    {
                        float angle = direction * Mathf.PI / 4;
                        Vector2 candidate = position + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * ring * step;
                        if (!SafeServiceGround(candidate))
                            continue;
                        position = candidate;
                        found = true;
                        break;
                    }

                    if (found)
                        break;
                }
            }

            Points.Add(new Point{pos = position, kind = kind, id = item.index, title = item.name, go = item.gameObject});
        }

        bool SafeServiceGround(Vector2 position) => Fits(position) && !SelectedFatal(position);
        void AddServiceHouse(float along, float side, bool shop)
        {
            Vector2 at = SelectedAt(along), dir = (SelectedAt(along + .2f) - SelectedAt(along - .2f)).normalized, door = at + new Vector2(-dir.y, dir.x) * side * 3.8f;
            var apron = new Rect(new Vector2(Mathf.Min(at.x, door.x) - 1.9f, Mathf.Min(at.y, door.y) - 1.1f), new Vector2(Mathf.Abs(at.x - door.x) + 3.8f, Mathf.Abs(at.y - door.y) + 2.3f));
            serviceAprons.Add(apron);
            Art("小屋入口石坪", "route-stone", apron.center, apron.size, -9);
            serviceBuildings.Add(new Rect(door + new Vector2(-1.3f, .6f), new Vector2(2.6f, 2.2f)));
            Add(door, shop ? 5 : 0, 0, shop ? "香火商店 · 小屋" : "存档小屋 · 休息 / 升级", shop ? "service-shop-house" : "service-save-house");
        }

        void SelectedUpdateMap()
        {
            if (!MapTexture || !selectedRenderer)
                return;
            var t = Resources.Load<Texture2D>("关卡地图/" + selectedName);
            var src = t.GetPixels32();
            int w = MapTexture.width, h = MapTexture.height;
            var c = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    c[y * w + x] = src[(y * 4) * t.width + x * 4];
            MapTexture.SetPixels32(c);
            MapTexture.Apply();
        }

        // 根据存档中的剧情步骤更新门、首领和交互状态。角色回到这张地图时也会走同一套判断。
        void RefreshSelectedStory()
        {
            builtStep = GameRoot.I.Save.storyStep;
        }

        // 分派当前地图中各类点位的互动行为。
        public bool SelectedInteract(Point p)
        {
            var g = GameRoot.I;
            if (p.kind != 4)
                return false;
            if ((p.id == 0 && g.Save.storyStep != 0) || (p.id == 1 && g.Save.storyStep != 2))
                return true;
            string[] lines = g.Save.stage == 0 ? (p.id == 0 ? new[]{"红雾越过高原了。沿东北的松林前进，那里有躁动的妖精。", "森林东侧是层岩山谷，小心黑色裂隙；走出山谷后向西北抵达花草平原。", "灵梦：我会沿江桥去冰湖问个明白。"} : new[]{"前方的山谷和平原还有妖精在巡逻。", "过桥后的小冰块会融化，别停留。大冰面才是安全的。"}) : g.Save.stage == 1 ? (p.id == 0 ? new[]{"沿夕阳下的丘陵北行，穿过庄园大门便是庭院。", "护城河的吊桥后，有一片宽阔的门前广场。美铃就守在那里。"} : new[]{"继续穿过花园，再过吊桥。别闯进花圃和水里。", "美铃的彩虹弹幕很漂亮，也很危险。"}) : (p.id == 0 ? new[]{"沿红毯穿过藏书馆。尽头那段石阶通往独立楼梯间。", "女仆长守着中间的平台，大小姐在露天顶层。"} : new[]{"前面还有巡逻妖精，楼梯间在长廊尽头。", "如果蜡烛突然熄灭，就留意左右窗户的闪电。"});
            g.SaySequence(p.title, lines, () =>
            {
                g.Save.storyStep = p.id == 0 ? 2 : 3;
                RefreshStory();
                g.Persist();
            });
            return true;
        }

        bool AtEditableExit(Vector2 p, float radius) => editableExit ? Vector2.Distance(p, editableExit.position) < radius : SelectedAlong(p) > selectedLength - radius;
        // 更新当前地图运行期间的交互与关卡状态。
        void TickSelectedMap()
        {
            var g = GameRoot.I;
            var s = g.Save;
            Vector2 p = g.Player.transform.position;
            if (selectedRipples)
            {
                var sr = selectedRipples.GetComponent<SpriteRenderer>();
                sr.sprite = WorldArt.Get("selected-roof-ripple-" + (Mathf.FloorToInt(Time.time * 3) % 4));
                sr.color = new Color(1, 1, 1, .65f + Mathf.Sin(Time.time * 1.7f) * .2f);
            }

            if (s.stage == 1 && s.storyStep >= 5)
            {
                doorProgress = Mathf.MoveTowards(doorProgress, 1, Time.deltaTime * .65f);
                if (doorLeft)
                    doorLeft.transform.position = leftDoorOrigin + Vector2.left * doorProgress * 1.8f;
                if (doorRight)
                    doorRight.transform.position = rightDoorOrigin + Vector2.right * doorProgress * 1.8f;
            }

            if (selectedName == "lake" && !ArenaLocked && TickSelectedIce(p))
                return;
            if (TryOpenNearbyService(p))
                return;
            nearest = null;
            float distance = 1.9f;
            foreach (var point in Points)
            {
                if (!point.go || !point.go.activeInHierarchy || point.kind == 0 || point.kind == 1 || point.kind == 5)
                    continue;
                if (point.kind == 4 && ((point.id == 0 && s.storyStep != 0) || (point.id == 1 && s.storyStep != 2)))
                    continue;
                float d = Vector2.Distance(point.pos, p);
                if (d < distance)
                {
                    nearest = point;
                    distance = d;
                }
            }

            Prompt = nearest == null ? "" : "E  " + nearest.title;
            if (nearest != null && Input.GetKeyDown(KeyCode.E))
                Interact(nearest);
            if (selectedBoss != null && s.storyStep < 5 && !bossSpawned && SelectedArena.Contains(p))
                StartBoss();
            if (s.stage == 2 && s.region == 0 && AtEditableExit(p, 1.4f))
                StartCoroutine(SelectedChangeRegion(2, 4));
            if (s.stage == 2 && s.region == 3 && AtEditableExit(p, 1.2f))
                StartCoroutine(SelectedChangeRegion(4, 5));
            if (s.stage == 2 && s.region == 4 && AtEditableExit(p, 1.2f))
                StartCoroutine(SelectedChangeRegion(1, 4));
            if (s.storyStep < 5)
                return;
            if (s.stage == 0 && Vector2.Distance(p, lakeExit ? (Vector2)lakeExit.position : MapPoint(1260, 153)) < 2)
                g.NextStage();
            if (s.stage == 1 && doorProgress >= 1 && SelectedAlong(p) > selectedLength - 4.2f)
                g.NextStage();
            if (s.stage == 2 && s.region == 2 && AtEditableExit(p, 1.2f))
                StartCoroutine(SelectedChangeRegion(3, 3));
        }

        static void HideServiceLabels(GameObject service)
        {
            foreach (var text in service.GetComponentsInChildren<TextMesh>(true))
                text.GetComponent<MeshRenderer>().enabled = false;
        }

        const float ServiceTriggerDistance = 1f;
        // 从附近可用的服务点中选择并打开对应界面。
        bool TryOpenNearbyService(Vector2 player)
        {
            openedServices.RemoveWhere(point => !point.go || ServiceDistance(point, player) >= ServiceTriggerDistance);
            if (ArenaLocked)
                return false;
            Point service = null;
            float distance = ServiceTriggerDistance;
            foreach (var point in Points)
            {
                if ((point.kind != 0 && point.kind != 5) || !point.go || !point.go.activeInHierarchy || openedServices.Contains(point))
                    continue;
                float nearby = ServiceDistance(point, player);
                if (nearby >= distance)
                    continue;
                service = point;
                distance = nearby;
            }

            if (service == null)
                return false;
            openedServices.Add(service);
            Prompt = "";
            OpenService(service.kind);
            return true;
        }

        static float ServiceDistance(Point service, Vector2 player)
        {
            // Use the visible width at the base of the house. The collision box starts
            // farther up the facade and is narrower than what the player sees.
            var exterior = service.go.transform.Find("外观");
            var sprite = exterior ? exterior.GetComponent<SpriteRenderer>() : null;
            if (!sprite || !exterior.gameObject.activeInHierarchy || (!sprite.enabled && !exterior.GetComponentInChildren<LakeMesh>()))
                return Vector2.Distance(player, service.pos);
            var front = new Vector2(Mathf.Clamp(player.x, sprite.bounds.min.x, sprite.bounds.max.x), service.pos.y);
            return Vector2.Distance(player, front);
        }

        bool OnLakeFloe(Vector2 at)
        {
            foreach (var floe in lakeFloes)
                if (floe && floe.Supports(at))
                    return true;
            return false;
        }

        bool TickSelectedIce(Vector2 player)
        {
            bool lostSupport = false;
            foreach (var floe in lakeFloes)
                if (floe && floe.isActiveAndEnabled)
                    lostSupport |= floe.Tick(player, Time.time);

            if (!lostSupport || CanStand(player))
                return false;
            GameRoot.I.Player.Fall();
            return true;
        }

        // 过渡到新区域，重建地图并安置玩家。
        // 协程让这里可以跨帧等待淡出。淡出完成后才重建地图、移动玩家并更新存档位置。
        IEnumerator SelectedChangeRegion(int region, int step)
        {
            if (Transitioning)
                yield break;
            Transitioning = true;
            var g = GameRoot.I;
            g.Battle.ClearProjectiles();
            // 协程每次 yield return null 后会在下一帧续跑，因而可以边显示过渡动画边等待。
            for (float t = 0; t < .4f; t += Time.deltaTime)
            {
                Fade = t / .4f;
                yield return null;
            }

            // 在画面完全遮住时切换区域，并把新入口记录为复活检查点。
            Fade = 1;
            g.Save.region = region;
            // 淡出完全遮挡画面后才切换区域，接下来更新剧情进度并重建地图。
            g.Save.storyStep = step;
            g.Save.bossIntroSeen = false;
            Build(2);
            g.Player.transform.position = Entry;
            g.Save.x = g.Save.checkpointX = Entry.x;
            g.Save.y = g.Save.checkpointY = Entry.y;
            g.Save.checkpointStep = step;
            // 新区域入口已设为玩家和检查点坐标，再记住剧情步骤，随后存档并淡入。
            g.ReleaseArena();
            g.Persist();
            for (float t = 0; t < .4f; t += Time.deltaTime)
            {
                Fade = 1 - t / .4f;
                yield return null;
            }

            Fade = 0;
            Transitioning = false;
        }

        void SelectedSeal()
        {
            ReleaseMapEffects(gates);
            selectedThunder = Time.time + UnityEngine.Random.Range(3f, 5f);
        }

        // 释放当前可编辑地图相关的运行对象和缓存。
        void ClearSelected()
        {
            ClearSceneryCollisionIndex();
            if (lakeScenery)
                GameRoot.I.Player.GetComponent<CharacterArt>().UseLakeModel(false);
            lakeScenery = null;
            lakeFloes = Array.Empty<LakeFloe>();
            openedServices.Clear();
            ClearStairLighting();
            selectedBoss = null;
            editableExit = lakeExit = null;
            editableColliders = Array.Empty<BoxCollider2D>();
            editableScenery = Array.Empty<MapScenery>();
            if (selectedSprite)
                Destroy(selectedSprite);
            serviceAprons.Clear();
            serviceBuildings.Clear();
            selectedRenderer = null;
            selectedRipples = null;
            selectedSprite = null;
            selectedCells = fatalCells = null;
            selectedData = null;
        }
    }
}
