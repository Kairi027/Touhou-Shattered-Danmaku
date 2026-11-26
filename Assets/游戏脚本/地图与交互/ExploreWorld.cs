// 探索系统的主入口，负责地图生命周期、移动碰撞、互动、剧情推进和遭遇衔接。
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Suixingtan
{
    public partial class ExploreWorld : MonoBehaviour
    {
        public class Point
        {
            public Vector2 pos;
            public int kind, id;
            public string title;
            public GameObject go;
        }

        public readonly List<Point> Points = new List<Point>();
        readonly List<Rect> route = new List<Rect>(), solids = new List<Rect>();
        readonly Stack<GameObject> mapEffectPool = new Stack<GameObject>();
        readonly List<GameObject> gates = new List<GameObject>(), arenaEffects = new List<GameObject>();
        Transform root;
        Sprite terrainSprite;
        Point nearest;
        int builtStep = -1;
        bool waveSpawned, bossSpawned;
        GameObject bridge, doorLeft, doorRight, water;
        readonly List<GameObject> meltedBridge = new List<GameObject>();
        float doorProgress, armAt = -1;
        int armedEncounter;
        public string Prompt = "";
        public Vector2 Entry => SelectedMap ? SelectedEntry : WildLake ? new Vector2(-78, -52) : IsRoof ? new Vector2(-20, 0) : RoutePosition(LakeSpawn);
        public Vector2 BossCheckpoint => SelectedMap ? SelectedCheckpoint : WildLake ? new Vector2(10, 30) : IsRoof ? new Vector2(-18, 0) : new Vector2(14, 0);
        public string Objective
        {
            get
            {
                var s = GameRoot.I.Save;
                if (SelectedMap)
                    return SelectedObjective;
                if (WildLake)
                    return WildObjective;
                if (IsRoof)
                    return s.storyStep < 5 ? "沿露台前进，面对红雾的主人" : "红雾正在散去";
                string[] a = s.stage == 0 ? new[]{"与森林入口的小妖精交谈", "沿森林小径前进，击退妖精", "前往营地，与湖岸向导交谈", "前往湖岸，击退冰之妖精", "走过冰桥，面对琪露诺", "沿冰湖东侧道路前往红魔馆"} : s.stage == 1 ? new[]{"与林道的小妖精交谈", "沿主路击退第一批庭园守卫", "与庭园里的小妖精交谈", "穿过蔷薇园，击退第二批守卫", "前往城堡正门，挑战红美铃", "大门已开启，走入红魔馆"} : new[]{"与入口处的小妖精交谈", "沿长廊前进，击退第一波妖精", "与回廊里的小妖精交谈", "继续前进，击退第二波妖精", "在楼梯前挑战十六夜咲夜", "走上台阶，前往血月露台"};
                return a[Mathf.Clamp(s.storyStep, 0, 5)];
            }
        }

        bool BaseLand(Vector2 p)
        {
            if (SelectedMap)
                return SelectedLand(p);
            if (WildLake)
                return WildLand(p);
            p = RouteLocal(p);
            foreach (var r in route)
                if (r.Contains(p))
                    return true;
            return false;
        }

        bool Solid(Vector2 p)
        {
            if (SelectedMap)
                return SelectedSolid(p);
            if (WildLake)
                return WildSolid(p);
            p = RouteLocal(p);
            foreach (var r in solids)
                if (r.Contains(p))
                    return true;
            if (!IsRoof)
            {
                int step = GameRoot.I.Save.storyStep;
                if (GameRoot.I.Save.stage == 1)
                {
                    if (p.y > 6 && p.x >= 18 && (p.x < 33 || p.x >= 39))
                        return true;
                    if (step < 5 && new Rect(33, 5.8f, 6, 1).Contains(p))
                        return true;
                }

                float[] xs = {-40, -25, -8, 10, 44};
                int[] needs = {1, 2, 3, 4, 5};
                for (int i = 0; i < xs.Length; i++)
                    if (step < needs[i] && new Rect(xs[i] - .4f, -16, .8f, 32).Contains(p))
                        return true;
            }

            return false;
        }

        // 按地图通行规则推进移动，供玩家与敌人共用。
        public Vector2 ResolveMove(Vector2 from, Vector2 to)
        {
            to = Vector2.Lerp(from, to, LakeMovementScale(from, to));
            int n = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(from, to) / .12f));
            // 把位移切成不超过 0.12 世界单位的小段，逐段检查通行。
            var d = (to - from) / n;
            for (int i = 0; i < n; i++)
            {
                // 分别尝试横向和纵向移动。一条轴被墙挡住时，角色仍然可以沿另一条轴贴墙滑动。
                var p = from + new Vector2(d.x, 0);
                if (Fits(p))
                    from = p;
                p = from + new Vector2(0, d.y);
                if (Fits(p))
                    from = p;
            }

            return from;
        }

        // 检查中心和周围四个点，让角色有一定的碰撞宽度。
        bool Fits(Vector2 p) => CanStand(p) && CanStand(p + Vector2.right * .28f) && CanStand(p - Vector2.right * .28f) && CanStand(p + Vector2.up * .28f) && CanStand(p - Vector2.up * .28f);
        GameObject Art(string name, string art, Vector2 p, Vector2 size, int order = 2, bool feet = false, bool world = false, bool pooled = false)
        {
            if (!world)
                p = RoutePosition(p);
            var sprite = WorldArt.Get(art, feet);
            if (!sprite)
                throw new Exception("Missing map art: " + art);
            GameObject go;
            if (pooled && mapEffectPool.TryPop(out var cached))
            {
                go = cached;
                go.name = name;
                go.transform.SetParent(root, false);
                go.transform.SetPositionAndRotation(p, Quaternion.identity);
            }
            else
                go = PixelArt.Sprite(name, p, Vector2.one, Color.white, root, false, order);
            var renderer = go.GetComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            go.transform.localScale = new Vector3(size.x / sprite.bounds.size.x, size.y / sprite.bounds.size.y, 1);
            go.SetActive(true);
            return go;
        }

        void ReleaseMapEffects(List<GameObject> effects)
        {
            foreach (var effect in effects)
            {
                if (!effect)
                    continue;
                effect.SetActive(false);
                effect.transform.SetParent(transform, false);
                mapEffectPool.Push(effect);
            }

            effects.Clear();
        }

        void Decor(string name, string art, Vector2 p, Vector2 size, bool solid = false)
        {
            Art(name, art, p, size, 1000 - Mathf.RoundToInt(p.y * 10), true);
            if (solid)
                solids.Add(new Rect(p - new Vector2(size.x * .3f, .3f), new Vector2(size.x * .6f, .6f)));
        }

        Point Add(Vector2 p, int kind, int id, string title, string art)
        {
            var logical = p;
            p = RoutePosition(p);
            var go = kind == 1 || kind == 4 ? PixelArt.Sprite(title, p, Vector2.one, Color.white, root) : Art(title, art, logical, SelectedMap && (kind == 0 || kind == 5) ? new Vector2(3.4f, 3.8f) : kind == 0 ? new Vector2(2, 1.6f) : new Vector2(.65f, .65f), SelectedMap ? 1000 - Mathf.RoundToInt(p.y * 10) : 1050, SelectedMap && (kind == 0 || kind == 5));
            if (kind == 1 || kind == 4)
            {
                go.AddComponent<CharacterArt>().Configure(kind == 4 ? "lily_white" : id < 2 ? (id == 0 ? "daiyousei" : "lily_black") : CharacterArt.Boss(GameRoot.I.Save.stage, id));
                go.GetComponent<SpriteRenderer>().sortingOrder = 1000 - Mathf.RoundToInt(p.y * 10);
            }

            if (kind == 5)
            {
                if (!SelectedMap)
                {
                    go.transform.localScale *= 2.5f;
                    go.GetComponent<SpriteRenderer>().color = new Color(1, .85f, .35f);
                }

                var sign = new GameObject("商店招牌");
                sign.transform.SetParent(root);
                sign.transform.position = p + Vector2.up * 3.8f;
                ConfigureShopSign(sign.AddComponent<TextMesh>());
            }

            var point = new Point{pos = p, kind = kind, id = id, title = title, go = go};
            Points.Add(point);
            return point;
        }

        static void ConfigureShopSign(TextMesh tm) => ConfigureServiceSign(tm, "香火商店");
        static void ConfigureServiceSign(TextMesh tm, string label)
        {
            if (!tm)
                return;
            tm.text = label;
            tm.font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 32);
            tm.fontSize = 32;
            tm.characterSize = .07f;
            tm.anchor = TextAnchor.LowerCenter;
            tm.color = new Color(1, .9f, .5f);
            var sr = tm.GetComponent<MeshRenderer>();
            sr.material = tm.font.material;
            sr.sortingOrder = 1800;
        }

        // 清理旧场景并初始化指定关卡；当前配置优先走可编辑地图加载路径。
        public void Build(int stage)
        {
            var loadWatch = System.Diagnostics.Stopwatch.StartNew();
            Clear();
            root = new GameObject("线性剧情地图").transform;
            ArenaLocked = BossReady = false;
            waveSpawned = bossSpawned = false;
            ResetReinforcements();
            builtStep = -1;
            doorProgress = GameRoot.I.Save.storyStep >= 5 ? 1 : 0;
            if (SelectedMap)
            {
                LoadSelected();
                // SelectedMap 恒为 true，清理旧地图后走 SelectedMapLayout.cs 的加载方法。
                return;
            }

            if (WildLake)
            {
                BuildWildLake();
                RenderTerrain(stage);
                RefreshStory();
                return;
            }

            if (IsRoof)
            {
                route.Add(new Rect(-23, -3, 10, 6));
                route.Add(Arena);
                for (int x = -23; x < -14; x++)
                    for (int y = -3; y < 3; y++)
                        Art("露台入口石道", "terrace-entry", new Vector2(x + .5f, y + .5f), Vector2.one, 1);
                Art("破损露台", "terrace-ground", Arena.center, Arena.size);
                water = Art("浅水与血月倒影", "terrace-water", Arena.center, Arena.size, 3);
                Art("血月", "blood-moon", new Vector2(0, 11.8f), new Vector2(3, 3), 0);
                for (int x = -12; x <= 12; x += 3)
                {
                    Decor("露台石栏", "column", new Vector2(x, 10), new Vector2(.6f, 1.8f));
                    Decor("露台石栏", "column", new Vector2(x, -10), new Vector2(.6f, 1.8f));
                }
            }
            else
            {
                route.AddRange(new[]{new Rect(-54, -4, 72, 8), new Rect(-22, -7, 14, 14), new Rect(-20, 4, 5, 9), new Rect(-25, 9, 15, 5), Arena, new Rect(44, -3, 8, 6)});
                if (stage == 0)
                {
                    bridge = new GameObject("剧情凝结冰桥");
                    bridge.transform.SetParent(root);
                    for (int x = 10; x < 18; x++)
                        for (int y = -4; y < 4; y++)
                        {
                            var tile = Art("冰桥切片", "ice-floor", new Vector2(x + .5f, y + .5f), Vector2.one, 2);
                            tile.transform.SetParent(bridge.transform);
                        }
                }

                if (stage < 2)
                {
                    for (int x = -53; x < 15; x += 4)
                    {
                        Decor("路侧树木", x % 3 == 0 ? "pine" : "oak", new Vector2(x, -6), new Vector2(3, 4));
                        Decor("路侧树木", "oak", new Vector2(x, 7), new Vector2(3, 4));
                    }

                    Decor("营地小屋", "tent", new Vector2(-18, 6), new Vector2(3, 3));
                }

                if (stage == 1)
                {
                    Art("完整红魔馆城堡", "castle-facade", new Vector2(36, 13), new Vector2(32, 14), 930);
                    var door = WorldArt.Get("castle-door");
                    doorLeft = Art("左门扇", "castle-door-left", new Vector2(35, 8.25f), new Vector2(2, 4.5f), 940);
                    doorRight = Art("右门扇", "castle-door-right", new Vector2(37, 8.25f), new Vector2(2, 4.5f), 940);
                    // The entrance passage lies beneath the facade and uses the same doorway baseline.
                    route.RemoveAt(route.Count - 1);
                    route.Add(new Rect(33, 5.5f, 6, 8.5f));
                    for (int x = -22; x < 14; x += 4)
                    {
                        Decor("蔷薇花圃", "flowers", new Vector2(x, -5), new Vector2(1.3f, 1));
                    }
                }

                if (stage == 2)
                {
                    Decor("侧室书架", "bookshelf", new Vector2(-22, 13), new Vector2(3, 3));
                    Art("通往顶层的阶梯", "stairs", new Vector2(47, 1), new Vector2(8, 4), 10);
                }

                Add(new Vector2(-48, 0), 4, 0, stage == 0 ? "森林小妖精" : stage == 1 ? "林道小妖精" : "入口小妖精", null);
                Add(new Vector2(-16, 0), 4, 1, stage == 0 ? "湖岸向导" : stage == 1 ? "庭园小妖精" : "回廊小妖精", null);
                Add(new Vector2(-51, -2), 0, 0, "休息 · 保存 / 升级", "route-rest");
                Add(new Vector2(14, -2), 0, 1, "战前休息 · 保存 / 升级", "route-rest");
                int index = stage * 3;
                for (int i = 0; i < 3; i++)
                {
                    var p = i == 2 ? new Vector2(-23, 11) : new Vector2(i == 0 ? -27 : 4, 2);
                    if (!GameRoot.I.Save.collected[index + i])
                        Add(p, 2, i, i == 2 ? "支路奖励碎星" : "沿途碎星", "pickup");
                }
            }

            Add(IsRoof ? new Vector2(-20, -1.8f) : new Vector2(-50, 1.5f), 5, 0, "香火商店 · 购买补给", "route-rest");
            if (!IsRoof)
                Add(new Vector2(13, 1.5f), 5, 1, "香火商店 · 战前补给", "route-rest");
            RenderTerrain(stage);
            RefreshStory();
            Debug.Log("SXT_MAP_LOAD stage=" + stage + " region=" + GameRoot.I.Save.region + " ms=" + loadWatch.ElapsedMilliseconds);
        }

        void RenderTerrain(int stage)
        {
            var b = Bounds;
            int w = Mathf.RoundToInt(b.width * 16), h = Mathf.RoundToInt(b.height * 16);
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {filterMode = FilterMode.Point};
            string[] names = {"route-grass", "route-dirt", "route-water", "route-stone", "route-floor", "route-carpet", "ice-floor"};
            var tiles = new Color32[names.Length][];
            for (int i = 0; i < names.Length; i++)
            {
                var t = Resources.Load<Texture2D>("世界美术/" + names[i]);
                tiles[i] = t.GetPixels32();
            } // Classify terrain once per quarter-unit cell, then retain the original 16px art.

            // The previous per-pixel route projection blocked the main thread millions of times.
            int cw = (w + 3) / 4, ch = (h + 3) / 4;
            var surface = new byte[cw * ch];
            var land = new bool[cw * ch];
            for (int cy = 0; cy < ch; cy++)
                for (int cx = 0; cx < cw; cx++)
                {
                    var p = new Vector2(b.xMin + (cx * 4 + 2) / 16f, b.yMin + (cy * 4 + 2) / 16f);
                    var local = RouteLocal(p);
                    bool onLand = false;
                    foreach (var r in route)
                        if (r.Contains(local))
                        {
                            onLand = true;
                            break;
                        }

                    int tile = stage == 0 ? 2 : stage == 1 ? 0 : 4;
                    if (onLand)
                        tile = stage == 0 ? (local.x >= 10 ? 6 : 1) : stage == 1 ? 3 : (Mathf.Abs(local.y) < 1.5f ? 5 : 4);
                    else if (stage == 0 && p.x < 10)
                        tile = 0;
                    if (stage == 0 && local.x >= 10 && local.x < 18)
                        tile = 2;
                    if (WildLake)
                    {
                        onLand = WildLand(p);
                        tile = WildTile(p);
                    }

                    surface[cy * cw + cx] = (byte)tile;
                    land[cy * cw + cx] = onLand;
                }

            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int cell = (y / 4) * cw + x / 4;
                    var c = tiles[surface[cell]][(y % 16 * 2) * 32 + x % 16 * 2];
                    if (!land[cell] && !WildLake)
                    {
                        c.r = (byte)(c.r * .45f);
                        c.g = (byte)(c.g * .45f);
                        c.b = (byte)(c.b * .55f);
                    }

                    if (WildLake)
                        c = WildShade(new Vector2(b.xMin + (x + .5f) / 16, b.yMin + (y + .5f) / 16), c);
                    if (IsRoof)
                        c = new Color32(20, 18, 34, 255);
                    pixels[y * w + x] = c;
                }

            texture.SetPixels32(pixels);
            texture.Apply();
            terrainSprite = Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(.5f, .5f), 16);
            var go = new GameObject("统一地形与区域地图");
            go.transform.SetParent(root);
            go.transform.position = b.center;
            go.AddComponent<SpriteRenderer>().sprite = terrainSprite;
            go.GetComponent<SpriteRenderer>().sortingOrder = IsRoof ? -5 : 0;
            MapTexture = new Texture2D(Mathf.RoundToInt(b.width * 4), Mathf.RoundToInt(b.height * 4), TextureFormat.RGBA32, false)
            {filterMode = FilterMode.Point};
            UpdateMap();
            // Architectural boundaries follow the very same walkable mask, rather than offset props.
            if (stage == 2 && !IsRoof)
            {
                var spine = RouteSpine;
                for (int i = 1; i < spine.Length; i++)
                {
                    var d = (spine[i] - spine[i - 1]).normalized;
                    var normal = new Vector2(-d.y, d.x);
                    float distance = Vector2.Distance(spine[i - 1], spine[i]);
                    for (float t = 1; t < distance; t += 2)
                    {
                        var center = spine[i - 1] + d * t;
                        foreach (float side in new[]{-1f, 1f})
                        {
                            var at = center + normal * 5 * side;
                            if (BaseLand(at))
                                continue;
                            var wall = Art("连续回廊墙体", "mansion-wall", at, new Vector2(2, 1.8f), 950, false, true);
                            wall.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                        }
                    }
                }
            }
        }

        // 根据存档中的剧情步数更新关卡当前可用的内容。
        public void RefreshStory()
        {
            var g = GameRoot.I;
            int step = g.Save.storyStep;
            if (root == null)
                return;
            ReleaseMapEffects(gates);
            if (SelectedMap)
            {
                RefreshSelectedStory();
                return;
            }

            if (WildLake)
            {
                RefreshWildGates();
                UpdateMap();
                builtStep = step;
                return;
            }

            if (!IsRoof)
            {
                float[] xs = {-40, -25, -8, 10, 44};
                int[] needs = {1, 2, 3, 4, 5};
                for (int i = 0; i < xs.Length; i++)
                {
                    if (step >= needs[i] || g.Save.stage == 1 && i == 4)
                        continue;
                    string art = g.Save.stage == 0 ? "ice-edge" : "fence";
                    var gate = Art("主线路障", art, new Vector2(xs[i], 0), new Vector2(.8f, 8), 1100, pooled: true);
                    if (xs[i] < 10)
                    {
                        var direction = RoutePosition(new Vector2(xs[i] + .1f, 0)) - RoutePosition(new Vector2(xs[i], 0));
                        gate.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
                    }

                    gates.Add(gate);
                }

                if (bridge)
                    bridge.SetActive(step >= 4 && !ArenaLocked);
                if (g.Save.stage == 1 && step < 5)
                    gates.Add(Art("正门前封锁", "fence", new Vector2(36, 6.1f), new Vector2(6, 1.6f), 1100, pooled: true));
            }

            UpdateMap();
            builtStep = step;
        }

        void Update()
        {
            var g = GameRoot.I;
            if (root == null)
                return;
            if (armAt > 0 && Time.realtimeSinceStartup >= armAt && !g.Paused && !g.DialogueOpen && ArenaLocked && g.Mode == Flow.Explore)
            {
                BossReady = true;
                armAt = -1;
                g.Battle.AlertEncounter(armedEncounter);
            }

            if (!SelectedMap && doorLeft && g.Save.storyStep >= 5)
            {
                doorProgress = Mathf.MoveTowards(doorProgress, 1, Time.deltaTime * .65f);
                doorLeft.transform.position = new Vector2(35 - doorProgress * 2, 8.25f);
                doorRight.transform.position = new Vector2(37 + doorProgress * 2, 8.25f);
            }

            if (water)
            {
                var sr = water.GetComponent<SpriteRenderer>();
                sr.sprite = WorldArt.Get("terrace-water-" + (Mathf.FloorToInt(Time.time * 3) % 4));
                sr.color = new Color(1, 1, 1, .93f + Mathf.Sin(Time.time * 1.7f) * .06f);
            }

            if (g.Mode != Flow.Explore || g.Paused || g.DialogueOpen || g.ItemOpen || g.UpgradeOpen || g.MapOpen || Transitioning)
                return;
            if (builtStep != g.Save.storyStep)
                RefreshStory();
            if (SelectedMap)
            {
                TickSelectedMap();
                // 通过流程和界面状态检查后，当前地图在这里执行探索交互与剧情更新。
                return;
            }

            if (WildLake)
            {
                TickWildLake();
                return;
            }

            var p = RouteLocal(g.Player.transform.position);
            TickReinforcements(p);
            nearest = null;
            float distance = 1.8f;
            foreach (var point in Points)
            {
                if (!point.go.activeSelf || point.kind == 1)
                    continue;
                if (point.kind == 4 && ((point.id == 0 && g.Save.storyStep != 0) || (point.id == 1 && g.Save.storyStep != 2)))
                    continue;
                float d = Vector2.Distance(point.pos, g.Player.transform.position);
                if (d < distance)
                {
                    nearest = point;
                    distance = d;
                }
            }

            Prompt = nearest == null ? "" : "E  " + nearest.title;
            if (nearest != null && Input.GetKeyDown(KeyCode.E))
                Interact(nearest);
            if ((g.Save.storyStep == 1 && p.x > -36 || g.Save.storyStep == 3 && p.x > -3) && !waveSpawned)
            {
                SpawnWave(g.Save.storyStep == 1 ? 0 : 1);
            }

            if (g.Save.storyStep == 4 && !bossSpawned && p.x >= (IsRoof ? -11 : 21))
            {
                StartBoss();
            }

            if (IsRoof && g.Save.storyStep >= 5)
            {
                g.SaySequence("蕾米莉亚", new[]{"红雾已经散去。这次是你赢了，博丽的巫女。", "灵梦：该回去看真正的月亮了。"}, () => g.FinishEnding());
                return;
            }

            if (!IsRoof && g.Save.storyStep >= 5)
            {
                if (g.Save.stage == 1)
                {
                    if (doorProgress >= 1 && p.x > 33 && p.x < 39 && p.y > 9)
                        g.NextStage();
                }
                else if (p.x > 48)
                {
                    if (g.Save.stage == 2)
                        StartCoroutine(ChangeRegion());
                    else
                        g.NextStage();
                }
            }
        }

        // 将附近服务点的交互请求交给商店系统。
        void OpenService(int kind)
        {
            var game = GameRoot.I;
            if (kind == 5)
            {
                game.Items.OpenShop();
                return;
            }

            game.Player.ResetVitals();
            game.Persist();
            game.UpgradeOpen = true;
        }

        // 根据地图及交互点类型处理对话、机关或遭遇。
        public void Interact(Point p)
        {
            var g = GameRoot.I;
            if (SelectedMap && SelectedInteract(p))
                return;
            if (WildLake && p.kind == 4)
            {
                g.SaySequence(p.title, new[]{"沿东北方向进入森林，清理四处妖精后从东边进入山谷。", "山谷有三队守卫，小心悬崖。之后向西北走出山谷，平原尽头就是江桥。", "过桥后别停留！脚下的小冰块会融化，只有大冰湖是安全的。"}, () =>
                {
                    g.Save.storyStep = 1;
                    RefreshStory();
                    g.Persist();
                });
                return;
            }

            if (p.kind == 5)
            {
                if (ArenaLocked || (SelectedMap ? g.Battle.ThreatensServiceAt(p.pos) : g.Battle.InCombat))
                {
                    g.Say("灵梦", "先解决附近的敌人，再来买东西。");
                    return;
                }

                OpenService(p.kind);
                return;
            }

            if (p.kind == 0)
            {
                if (ArenaLocked || (SelectedMap ? g.Battle.ThreatensServiceAt(p.pos) : g.Battle.InCombat))
                {
                    g.Say("灵梦", "先解决附近的敌人。");
                    return;
                }

                OpenService(p.kind);
                return;
            }

            if (p.kind == 2)
            {
                int i = g.Save.stage * 3 + p.id;
                if (g.Save.collected[i])
                    return;
                g.Save.collected[i] = true;
                g.Save.stars++;
                p.go.SetActive(false);
                g.Persist();
                return;
            }

            if (p.kind == 4)
            {
                if (p.id == 0 && g.Save.storyStep != 0 || p.id == 1 && g.Save.storyStep != 2)
                    return;
                string[] lines;
                if (g.Save.stage == 0)
                    lines = p.id == 0 ? new[]{"红雾从湖的另一头飘来了，森林里的妖精也变得躁动。", "沿这条路穿过森林吧，营地有人知道湖岸的情况。", "灵梦：知道了，我先把挡路的家伙赶开。"} : new[]{"琪露诺把湖面冻住了，红魔馆就在湖对岸。", "前面的冰之妖精守着湖岸。打败她，冰桥就会显现。", "灵梦：看来得先让她们冷静一点。"};
                else if (g.Save.stage == 1)
                    lines = p.id == 0 ? new[]{"这里就是红魔馆外围。美铃守着正门。", "庭园守卫正在巡逻，沿石路前进才能找到她。", "灵梦：那就从正门进去问个明白。"} : new[]{"穿过前面的蔷薇园，就能看见城堡的大门。", "美铃不会轻易放人过去，小心她的彩色弹幕。", "灵梦：我可没打算空手回去。"};
                else
                    lines = p.id == 0 ? new[]{"这条长廊通往上层，巡逻的妖精刚刚经过。", "女仆长在楼梯口，大小姐则在最顶层的露台。", "灵梦：就沿着这条走廊找过去。"} : new[]{"前面还有一队妖精，咲夜正在楼梯前等你。", "楼梯只有她能解开封锁。露台上的月亮，今晚红得异常。", "灵梦：红雾的主人总算不远了。"};
                g.AdvanceTutorial(1);
                g.SaySequence(p.title, lines, () => AdvanceStory());
            }
        }

        // 推进剧情步数，进入首领准备阶段时写入复活检查点。
        public void AdvanceStory()
        {
            var g = GameRoot.I;
            g.Save.storyStep = Mathf.Min(5, g.Save.storyStep + 1);
            if (g.Save.storyStep == 4)
            {
                g.Save.checkpointX = BossCheckpoint.x;
                g.Save.checkpointY = BossCheckpoint.y;
                g.Save.checkpointStep = 4;
            }

            waveSpawned = false;
            RefreshStory();
            g.Persist();
        }

        public void SpawnWave(int id)
        {
            if (!SpawnMobGroup(id, 0))
            {
                float max = id == 0 ? -25.6f : 9.4f;
                if ((max - RouteLocal(GameRoot.I.Player.transform.position).x) / 64 * RouteLength < 18)
                {
                    waveSpawned = true;
                    AdvanceStory();
                }

                return;
            }

            waveSpawned = true;
            BeginReinforcements(id);
        }

        public void StartBoss()
        {
            var g = GameRoot.I;
            if (bossSpawned)
                return;
            if (SelectedMap)
            {
                if (selectedBoss == null || g.Save.storyStep >= 5 || !SelectedArena.Contains(g.Player.transform.position))
                    return;
                g.Save.storyStep = 4;
            }
            else if (g.Save.storyStep != 4)
                return;
            g.Save.checkpointX = BossCheckpoint.x;
            g.Save.checkpointY = BossCheckpoint.y;
            g.Save.checkpointStep = 4;
            g.Save.x = BossCheckpoint.x;
            g.Save.y = BossCheckpoint.y;
            SaveStore.Write(g.Save);
            bossSpawned = true;
            ArenaLocked = true;
            // 锁定首领场地，并在下一行关闭 BossReady，等待登场对白。
            BossReady = false;
            g.Battle.ClearProjectiles();
            if (bridge)
                bridge.SetActive(false);
            if (g.Save.stage == 0)
                foreach (var p in Points)
                    if (p.kind == 0 && p.id == 1)
                        p.go.SetActive(false);
            int id = IsRoof ? 3 : 2;
            var point = selectedBoss;
            if (!SelectedMap)
            {
                point = Add(g.Save.stage == 1 ? new Vector2(36, 3) : Arena.center + Vector2.right * 3, 1, id, IsRoof ? "蕾米莉亚" : g.Save.stage == 0 ? "琪露诺" : g.Save.stage == 1 ? "红美铃" : "十六夜咲夜", null);
                g.Battle.AddEnemy(point, g.Save.stage);
            }

            SealArena();
            g.FocusArena(Arena);
            bool seen = g.Save.bossIntroSeen;
            g.Save.bossIntroSeen = true;
            SaveStore.Write(g.Save);
            string[] lines = IsRoof ? new[]{"血月的倒影……你终于来到这里了，博丽的巫女。", "灵梦：把红雾收回去。今晚的月亮已经够红了。"} : g.Save.stage == 0 ? new[]{"琪露诺：这里可是我的冰面！来比比谁更厉害！", "灵梦：那就先打败你，再去找红雾的主人。"} : g.Save.stage == 1 ? new[]{"红美铃：站住！这里是红魔馆，不能让你随便进去。", "灵梦：那就请你把大门打开吧。"} : new[]{"十六夜咲夜：通往大小姐的楼梯，到此为止。", "灵梦：你的时间把戏，也拦不住我。"};
            g.SaySequence(point.title, seen ? new[]{"再次挑战。准备好后继续。"} : lines, () =>
            {
                armedEncounter = id;
                armAt = -1;
                BossReady = true;
                g.Battle.AlertEncounter(id);
            // 登场对白结束后，回调先设置 BossReady，再开启对应遭遇。
            });
        }

        // 完成首领对话及过渡后的开战准备。
        IEnumerator ArmBoss(int id)
        {
            float deadline = Time.realtimeSinceStartup + .6f;
            // ArmBoss 用真实时间计算等待期限，下面的循环也会等待暂停解除。
            while (Time.realtimeSinceStartup < deadline || GameRoot.I.Paused)
            {
                if (GameRoot.I.Mode != Flow.Explore || !ArenaLocked)
                    yield break;
                yield return null;
            }

            BossReady = true;
            GameRoot.I.Battle.AlertEncounter(id);
        }

        void SealArena()
        {
            if (SelectedMap)
            {
                SelectedSeal();
                return;
            }

            var a = Arena;
            if (WildLake)
            {
                RefreshWildGates();
                UpdateMap();
                return;
            }

            int stage = GameRoot.I.Save.stage;
            if (stage == 0)
            {
                for (int x = 10; x < 18; x++)
                    for (int y = -4; y < 4; y++)
                        meltedBridge.Add(Art("融化的冰桥", "route-water", new Vector2(x + .5f, y + .5f), Vector2.one, 4, pooled: true));
                for (int x = 44; x < 52; x++)
                    for (int y = -3; y < 3; y++)
                        meltedBridge.Add(Art("冰岛东侧水域", "route-water", new Vector2(x + .5f, y + .5f), Vector2.one, 4, pooled: true));
            }

            string art = stage == 0 ? "ice-edge" : IsRoof ? "mist-edge" : stage == 2 ? "mist-edge" : "fence-panel";
            if (stage == 1)
            {
                for (float x = a.xMin; x < a.xMax; x += 1.5f)
                {
                    arenaEffects.Add(Art("庭院北侧铁栅", art, new Vector2(x + .75f, a.yMax), new Vector2(1.5f, 1.2f), 1200, pooled: true));
                    arenaEffects.Add(Art("庭院南侧铁栅", art, new Vector2(x + .75f, a.yMin), new Vector2(1.5f, 1.2f), 1200, pooled: true));
                }

                for (float y = a.yMin; y < a.yMax; y += 1.5f)
                {
                    foreach (float x in new[]{a.xMin, a.xMax})
                    {
                        var panel = Art("庭院侧门", art, new Vector2(x, y + .75f), new Vector2(1.5f, 1.2f), 1200, pooled: true);
                        panel.transform.rotation = Quaternion.Euler(0, 0, 90);
                        arenaEffects.Add(panel);
                    }
                }
            }
            else
            {
                arenaEffects.Add(Art("封场北界", art, new Vector2(a.center.x, a.yMax), new Vector2(a.width, .7f), 1200, pooled: true));
                arenaEffects.Add(Art("封场南界", art, new Vector2(a.center.x, a.yMin), new Vector2(a.width, .7f), 1200, pooled: true));
                arenaEffects.Add(Art("封场西界", art, new Vector2(a.xMin, a.center.y), new Vector2(.7f, a.height), 1200, pooled: true));
                arenaEffects.Add(Art("封场东界", art, new Vector2(a.xMax, a.center.y), new Vector2(.7f, a.height), 1200, pooled: true));
            }

            UpdateMap();
        }

        void UpdateMap()
        {
            if (!MapTexture)
                return;
            var b = Bounds;
            int w = MapTexture.width, h = MapTexture.height;
            var colors = new Color32[w * h];
            var terrain = terrainSprite.texture;
            var source = terrain.GetPixels32();
            Texture2D roof = IsRoof ? Resources.Load<Texture2D>("世界美术/terrace-ground") : null;
            Texture2D wet = IsRoof ? Resources.Load<Texture2D>("世界美术/terrace-water") : null;
            var rp = roof ? roof.GetPixels32() : null;
            var wp = wet ? wet.GetPixels32() : null;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var p = new Vector2(b.xMin + (x + .5f) / 4, b.yMin + (y + .5f) / 4);
                    Color c = source[(y * 4) * terrain.width + x * 4];
                    if (IsRoof && Arena.Contains(p))
                    {
                        int xx = Mathf.Clamp((int)((p.x - Arena.xMin) / Arena.width * roof.width), 0, roof.width - 1), yy = Mathf.Clamp((int)((p.y - Arena.yMin) / Arena.height * roof.height), 0, roof.height - 1);
                        c = rp[yy * roof.width + xx];
                        var top = (Color)wp[yy * roof.width + xx];
                        c = Color.Lerp(c, top, top.a);
                    }

                    if (Solid(p))
                        c = new Color(.25f, .18f, .3f);
                    if (ArenaLocked && !Arena.Contains(p))
                        c *= .45f;
                    colors[y * w + x] = c;
                }

            MapTexture.SetPixels32(colors);
            MapTexture.Apply();
        }

        // 把战斗结果转换为地图、关卡和剧情的后续变化。
        public void EncounterCleared(int id)
        {
            var g = GameRoot.I;
            if (SelectedMap && id < 2)
                return;
            if (WildLake && id < 2)
            {
                WildWaveCleared();
                return;
            }

            if (id < 2)
            {
                if (!ReinforcementsDone(id))
                    return;
                if (g.Save.storyStep != (id == 0 ? 1 : 3))
                    return;
                AdvanceStory();
                if (id == 1 && g.Save.stage == 0)
                    g.Say("灵梦", "妖精的寒气散开了……冰桥正在凝结。沿桥去找琪露诺。");
                return;
            }

            if (!ArenaLocked)
                return;
            g.Battle.ClearProjectiles();
            ArenaLocked = BossReady = false;
            // 首领遭遇完成后解除场地锁定，随后恢复地图对象并推进剧情。
            ReleaseMapEffects(meltedBridge);
            ReleaseMapEffects(arenaEffects);
            g.ReleaseArena();
            AdvanceStory();
            if (bridge)
                bridge.SetActive(true);
            foreach (var p in Points)
                if (p.kind == 0)
                    p.go.SetActive(true);
            if (IsRoof)
            {
                g.SaySequence("蕾米莉亚", new[]{"今晚就到此为止吧，红雾我会收回去。", "灵梦：下次赏月，就别把整个幻想乡都卷进来。"}, () => g.FinishEnding());
            }
            else
            {
                g.SaySequence(id == 2 && g.Save.stage == 0 ? "琪露诺" : g.Save.stage == 1 ? "红美铃" : "十六夜咲夜", g.Save.stage == 0 ? new[]{"琪露诺：下次我一定赢！通往红魔馆的路就在前面。", "灵梦：那我先去找真正的异变元凶。"} : g.Save.stage == 1 ? new[]{"红美铃：是我输了……正门已经打开。", "灵梦：放心，我会直接去找你们的大小姐。"} : new[]{"十六夜咲夜：楼梯的封锁解除了。大小姐就在顶层。", "灵梦：红雾的答案，就在那轮血月下面。"}, () => g.Persist());
            }
        }

        IEnumerator ChangeRegion()
        {
            Transitioning = true;
            var g = GameRoot.I;
            g.Battle.ClearProjectiles();
            for (float t = 0; t < .45f; t += Time.deltaTime)
            {
                Fade = t / .45f;
                yield return null;
            }

            Fade = 1;
            g.Save.region = 1;
            g.Save.storyStep = 4;
            g.Save.bossIntroSeen = false;
            g.Save.checkpointStep = 4;
            g.Save.checkpointX = -20;
            g.Save.checkpointY = 0;
            g.Save.x = -20;
            g.Save.y = 0;
            Build(2);
            g.Player.transform.position = Entry;
            g.ReleaseArena();
            g.Persist();
            for (float t = 0; t < .45f; t += Time.deltaTime)
            {
                Fade = 1 - t / .45f;
                yield return null;
            }

            Fade = 0;
            Transitioning = false;
            g.Say("灵梦", "破损的露台上积满了浅水……每一洼水里，都映着同一轮血月。");
        }

        public void CancelTransitions()
        {
            StopAllCoroutines();
            Transitioning = false;
            Fade = 0;
        }

        // 销毁已生成的地图内容并重置相关运行状态。
        public void Clear()
        {
            ClearSelected();
            ResetWildLake();
            armAt = -1;
            ReleaseMapEffects(meltedBridge);
            ReleaseMapEffects(gates);
            ReleaseMapEffects(arenaEffects);
            GameRoot.I.Battle.Clear();
            Points.Clear();
            route.Clear();
            solids.Clear();
            if (root)
            {
                foreach (var tree in root.GetComponentsInChildren<SpriteRenderer>())
                    if (tree.gameObject.name == "松树 · 正确脚点遮挡" && tree.sprite)
                        Destroy(tree.sprite);
                root.gameObject.SetActive(false);
                Destroy(root.gameObject);
            }

            if (terrainSprite)
            {
                var texture = terrainSprite.texture;
                Destroy(terrainSprite);
                if (texture)
                    Destroy(texture);
            }

            if (MapTexture)
                Destroy(MapTexture);
            MapTexture = null;
            root = null;
            bridge = doorLeft = doorRight = water = null;
            Prompt = "";
            ArenaLocked = BossReady = false;
        }
    }
}
