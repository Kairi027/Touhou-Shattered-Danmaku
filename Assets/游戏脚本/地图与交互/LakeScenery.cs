using System;
using System.Collections.Generic;
using UnityEngine;

namespace Suixingtan
{
    public sealed class LakeScenery : MonoBehaviour
    {
        [Serializable]
        sealed class Outline
        {
            public Vector2[] points;
            public Vector2 center;
            public float width;
        }

        [Serializable]
        sealed class Terrain
        {
            public Outline[] waters, ridges, chasms, floes;
            public Outline shelf;
            public Vector2[] lamps, logs;
        }

        [Serializable]
        sealed class ImportedMesh
        {
            public float[] vertices;
            public int[] indices;
            internal void Add(LakeMesh.Shape shape, Vector3 size, Vector3 offset, float yaw, Color color) => shape.Imported(vertices, indices, size, offset, yaw, color);
        }

        [Serializable]
        sealed class ImportedModels
        {
            public ImportedMesh grass, cliff, trunk;
        }

        sealed class Ice
        {
            internal Vector2[] outline;
            internal GameObject go;
            internal float height;
        }

        readonly Dictionary<Vector2, Ice> floes = new Dictionary<Vector2, Ice>();
        LakeTerrain ground;
        ImportedModels imports;
        Ice shelf;
        Rect bridge;
        internal IEnumerable<Vector2> FloePositions => floes.Keys;
        static Color Tint(int r, int g, int b) => new Color32((byte)r, (byte)g, (byte)b, 255);
        internal void Build(Func<float, float, Vector2> map, Rect bounds, Vector2[] route)
        {
            imports = JsonUtility.FromJson<ImportedModels>(Resources.Load<TextAsset>("关卡地图/lake-model-geometry").text);
            var data = JsonUtility.FromJson<Terrain>(Resources.Load<TextAsset>("关卡地图/lake-volume").text);
            LakeTerrain.Outline WorldOutline(Outline outline) => new LakeTerrain.Outline(WorldPoints(outline, map), Vector2.Distance(map(outline.width / 2, 0), map(0, 0)));
            var dryRoute = new Vector2[13];
            Array.Copy(route, dryRoute, dryRoute.Length);
            ground = new LakeTerrain(bounds, dryRoute, Array.ConvertAll(data.waters, WorldOutline), Array.ConvertAll(data.ridges, WorldOutline), Array.ConvertAll(data.chasms, WorldOutline));
            ground.Build(transform);
            foreach (var ridge in data.ridges)
            {
                var points = WorldPoints(ridge, map);
                Vector2 center = Average(points);
                for (int i = 0; i < points.Length; i += 6)
                {
                    Vector2 at = Vector2.Lerp(points[i], center, .36f);
                    if (LakeTerrain.PathDistance(at, dryRoute, false) < 9 || ground.Height(at) < 4)
                        continue;
                    var shape = new LakeMesh.Shape();
                    Vector2 normal = (points[i] - center).normalized;
                    float rotation = Mathf.Atan2(normal.x, normal.y) * Mathf.Rad2Deg;
                    imports.cliff.Add(shape, new Vector3(7.5f, 5.4f, 3.8f), Vector3.zero, rotation, Tint(132, 129, 112));
                    var cliff = shape.AddTo(transform, "岩壁 · Poly Haven", -7);
                    cliff.transform.localPosition = new Vector3(at.x, at.y, -(ground.Height(at) - 3.15f));
                }
            }

            foreach (var water in data.waters)
            {
                var shape = new LakeMesh.Shape(true);
                var points = WorldPoints(water, map);
                float level = LakeTerrain.WaterLevel;
                var color = water.width == 20 ? Tint(73, 145, 158) : Tint(58, 128, 163);
                if (water.width == 0)
                    shape.Ring(points, Average(points), level - .04f, level, 1, 1, color, color);
                else
                {
                    float radius = Vector2.Distance(map(water.width / 2, 0), map(0, 0));
                    for (int i = 0; i < points.Length; i++)
                    {
                        Vector2 a = points[i];
                        shape.Frustum(a.x, a.y, level - .04f, level, radius, radius, 1, color, 20);
                        if (i == 0)
                            continue;
                        Vector2 b = points[i - 1];
                        Vector2 normal = Vector2.Perpendicular((b - a).normalized) * radius;
                        shape.Quad(LakeMesh.Shape.Point(a - normal, level), LakeMesh.Shape.Point(b - normal, level), LakeMesh.Shape.Point(b + normal, level), LakeMesh.Shape.Point(a + normal, level), color);
                    }
                }

                shape.AddTo(transform, water.width == 0 ? "冰湖水面" : water.width == 20 ? "溪水水面" : "江心水面", -8, true);
            }

            foreach (var lamp in data.lamps)
                AddLantern(map(lamp.x, lamp.y));
            foreach (var log in data.logs)
                AddLog(map(log.x, log.y));
            shelf = AddIce(WorldPoints(data.shelf, map), false);
            foreach (var floe in data.floes)
                floes.Add(map(floe.center.x, floe.center.y), AddIce(WorldPoints(floe, map), true));
        }

        internal float SurfaceHeight(Vector2 at)
        {
            if (bridge.Contains(at))
                return BridgeDeck(at.x);
            if (LakeTerrain.Contains(at, shelf.outline))
                return shelf.height;
            foreach (var ice in floes.Values)
                if (ice.go.activeSelf && LakeTerrain.Contains(at, ice.outline))
                    return ice.height;
            return Mathf.Max(ground.Height(at), LakeTerrain.WaterLevel);
        }

        float BridgeDeck(float east)
        {
            float t = Mathf.InverseLerp(bridge.xMin, bridge.xMax, east);
            float entry = Mathf.Max(ground.Height(new Vector2(bridge.xMin, bridge.center.y)), .16f);
            float exit = LakeTerrain.WaterLevel + .40f;
            return Mathf.Lerp(entry, exit, t) + Mathf.Sin(t * Mathf.PI) * 3.5f;
        }

        void AddLantern(Vector2 at)
        {
            var shape = new LakeMesh.Shape();
            shape.Box(0, 0, 0, 1.57f, .31f, .27f, Tint(101, 76, 44));
            shape.Box(0, 0, 1.37f, 1.87f, .67f, .34f, Tint(242, 198, 99));
            shape.Box(0, 0, 1.85f, 1.98f, .76f, .41f, Tint(132, 101, 51));
            var lamp = shape.AddTo(transform, "木杆路灯", 1000 - Mathf.RoundToInt(at.y * 10));
            lamp.transform.localPosition = new Vector3(at.x, at.y, -ground.Height(at));
        }

        void AddLog(Vector2 at)
        {
            var shape = new LakeMesh.Shape();
            for (int i = -5; i <= 5; i++)
                shape.Frustum(i * .45f, i * .082f, -.05f, .71f, .54f, .63f, .86f, Tint(117 + (i + 5) % 3 * 9, 85, 52), 7, .5f, .12f);
            shape.Frustum(2.56f, .52f, .12f, .56f, .32f, .46f, .92f, Tint(169, 130, 79), 8);
            var log = shape.AddTo(transform, "倒木", 1000 - Mathf.RoundToInt(at.y * 10));
            log.transform.localPosition = new Vector3(at.x, at.y, -ground.Height(at));
        }

        static Vector2[] WorldPoints(Outline outline, Func<float, float, Vector2> map) => Array.ConvertAll(outline.points, point => map(point.x, point.y));
        static Vector2 Average(Vector2[] points)
        {
            Vector2 center = Vector2.zero;
            foreach (var point in points)
                center += point;
            return center / points.Length;
        }

        Ice AddIce(Vector2[] points, bool small)
        {
            float height = LakeTerrain.WaterLevel + (small ? .40f : .52f);
            if (small)
            {
                Vector2 center = Average(points);
                var imported = LakeTexturedModel.Import(transform, "ice-floes", new Vector3(3.85f, .84f, 3.15f), true, out var renderers);
                if (imported)
                {
                    imported.name = "独立浮冰";
                    imported.transform.localPosition = new Vector3(center.x, center.y, -height);
                    foreach (var view in renderers)
                        view.sortingOrder = -5;
                    return new Ice{outline = points, go = imported, height = height};
                }
            }

            var shape = new LakeMesh.Shape();
            shape.Ring(points, Average(points), height - (small ? .76f : 1.22f), height, 1.02f, 1, small ? Tint(214, 243, 244) : Tint(162, 216, 229), Tint(70, 150, 182), small ? .035f : .06f);
            var renderer = shape.AddTo(transform, small ? "独立浮冰" : "冰湖平台", -5);
            var block = new MaterialPropertyBlock();
            block.SetFloat("_Ice", 1);
            renderer.SetPropertyBlock(block);
            return new Ice{outline = points, go = renderer.gameObject, height = height};
        }

        internal void Melt(Vector2 position)
        {
            if (floes.TryGetValue(position, out var floe))
                floe.go.SetActive(false);
        }

        void BuildBridge(LakeMesh.Shape shape, Vector2 at, float width, float length)
        {
            bridge = new Rect(at.x - width * .5f, at.y - length * .44f, width, length * .88f);
            int planks = Mathf.CeilToInt(width / .46f);
            float step = width / planks, rail = length * .45f;
            var wood = Tint(112, 73, 43);
            for (int i = 0; i < planks; i++)
            {
                float left = i * step - width * .5f, right = left + step;
                float h0 = BridgeDeck(at.x + left), h1 = BridgeDeck(at.x + right);
                float reach = rail + .10f;
                var grain = Tint(154 + i % 4 * 10, 105 + i % 3 * 8, 60);
                var a = new Vector3(left, h0, -reach);
                var b = new Vector3(left, h0, reach);
                var c = new Vector3(right, h1, reach);
                var d = new Vector3(right, h1, -reach);
                var thickness = Vector3.up * .19f;
                shape.Quad(a, b, c, d, grain);
                shape.Quad(d, a, a - thickness, d - thickness, wood);
                shape.Quad(b, c, c - thickness, b - thickness, wood);
                shape.Quad(a - thickness, d - thickness, c - thickness, b - thickness, wood);
                foreach (float bank in new[]{-rail, rail})
                {
                    var edge = new Vector3(left, h0 + .95f, bank);
                    var end = new Vector3(right, h1 + .95f, bank);
                    shape.Quad(edge - Vector3.forward * .07f, edge + Vector3.forward * .07f, end + Vector3.forward * .07f, end - Vector3.forward * .07f, wood);
                    shape.Quad(edge, end, end - Vector3.up * .13f, edge - Vector3.up * .13f, wood);
                }
            }

            foreach (float side in new[]{-rail, rail})
                for (int i = 0; i <= 10; i++)
                {
                    float east = width * (i / 10f - .5f);
                    float deck = BridgeDeck(at.x + east);
                    float bottom = i % 3 == 0 ? ground.Height(at + new Vector2(east, side)) - .12f : deck - .28f;
                    shape.Box(east, side, bottom, deck + 1.05f, .21f, .22f, wood);
                }
        }

        internal void Convert(SpriteRenderer sprite, string name)
        {
            if (!sprite.sprite)
                return;
            var size = sprite.bounds.size;
            float width = size.x, height = size.y;
            var shape = new LakeMesh.Shape();
            float atYaw = Mathf.Repeat(sprite.transform.position.x * 63 + sprite.transform.position.y * 117, 360);
            if (name.Contains("松树"))
            {
                float h = height * .85f;
                imports.trunk.Add(shape, new Vector3(width * .42f, h * .88f, width * .38f), Vector3.zero, atYaw, Tint(105, 77, 53));
                for (int i = 0; i < 4; i++)
                {
                    float radius = width * (.50f - i * .095f);
                    float level = h * (.23f + i * .23f);
                    shape.Frustum(0, 0, level, level + h * .13f, radius, radius * .70f, .57f, Tint(42 + i * 7, 92 + i * 8, 73 + i * 3), 8, i * .55f, h * .19f);
                }
            }
            else if (name.Contains("草丛"))
            {
                imports.grass.Add(shape, new Vector3(width * .85f, height * .52f, width * .72f), Vector3.zero, atYaw, Tint(107, 155, 74));
            }
            else if (name.Contains("岩石"))
            {
                shape.Frustum(0, 0, 0, height * .58f, width * .49f, height * .32f, .72f, Tint(154, 153, 136), 7, .32f, height * .25f);
            }
            else if (name.Contains("木桥"))
                BuildBridge(shape, sprite.transform.position, width, height);
            else if (name.Contains("石坪"))
            {
                shape.Box(0, 0, -.14f, 0, width, height, Tint(141, 136, 113));
            }
            else if (name.Contains("小屋"))
            {
                var body = name.Contains("商店") ? Tint(153, 108, 71) : Tint(175, 139, 90);
                shape.Box(0, .52f, 0, height * .56f, width * .89f, height * .59f, body);
                shape.Box(0, .52f - height * .30f, 0, height * .40f, width * .27f, .085f, Tint(69, 48, 37));
                shape.Box(-width * .28f, .52f - height * .30f, height * .24f, height * .43f, width * .17f, .09f, Tint(249, 202, 118));
                shape.Box(width * .28f, .52f - height * .30f, height * .24f, height * .43f, width * .17f, .09f, Tint(249, 202, 118));
                shape.Frustum(0, .52f, height * .52f, height * .76f, width * .70f, height * .53f, .76f, name.Contains("商店") ? Tint(111, 66, 55) : Tint(60, 101, 104), 4, Mathf.PI / 4, height * .3f);
            }
            else if (name.Contains("补给") || name.Contains("出口"))
            {
                shape.Frustum(0, 0, 0, height * .29f, width * .38f, width * .32f, .82f, Tint(95, 104, 114), 6);
                shape.Frustum(0, 0, height * .25f, height * .57f, width * .33f, width * .28f, .78f, Tint(125, 221, 227), 5, .4f, height * .49f);
            }
            else
                return;
            bool low = name.Contains("草丛") || name.Contains("木桥") || name.Contains("石坪");
            // The original object still owns visibility, collision, and interaction.
            Transform owner = sprite.transform;
            var model = shape.AddTo(owner, name + " · 网格", low ? -3 : sprite.sortingOrder);
            var scale = owner.lossyScale;
            model.transform.localScale = new Vector3(1 / scale.x, 1 / scale.y, 1 / scale.z);
            var position = owner.position;
            position.z = name.Contains("木桥") ? 0 : -SurfaceHeight(position);
            model.transform.position = position;
            sprite.enabled = false;
        }
    }
}
