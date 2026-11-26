using System;
using System.Collections.Generic;
using UnityEngine;

namespace Suixingtan
{
    public partial class ExploreWorld
    {
        [Serializable]
        sealed class GroundOutline
        {
            public Vector2[] points;
            public float width;
        }

        [Serializable]
        sealed class LakeGroundData
        {
            public GroundOutline[] waters, ridges, chasms;
            public GroundOutline shelf;
            public Vector2[] logs;
        }

        readonly struct LakeGroundArea
        {
            readonly LakeTerrain.Outline outline;
            readonly Rect bounds;
            internal float Radius => outline.Radius;
            internal LakeGroundArea(Vector2[] points, float radius = 0)
            {
                outline = new LakeTerrain.Outline(points, radius);
                Vector2 min = points[0], max = points[0];
                foreach (var point in points)
                {
                    min = Vector2.Min(min, point);
                    max = Vector2.Max(max, point);
                }

                bounds = Rect.MinMaxRect(min.x - radius, min.y - radius, max.x + radius, max.y + radius);
            }

            internal float SignedDistance(Vector2 point) => bounds.Contains(point) ? outline.SignedDistance(point) : float.PositiveInfinity;
        }

        Vector2[] lakeShelf;
        readonly List<LakeGroundArea> lakeWaters = new List<LakeGroundArea>();
        readonly List<LakeGroundArea> lakeCliffs = new List<LakeGroundArea>();
        readonly List<Rect> lakeLogs = new List<Rect>();
        // 雾之湖的水域、断崖和横木轮廓来自布局数据。松树与岩石的碰撞盒随可编辑预制体加载。
        void PrepareLakeGrounding()
        {
            lakeShelf = null;
            lakeWaters.Clear();
            lakeCliffs.Clear();
            lakeLogs.Clear();
            if (selectedName != "lake")
                return;
            var data = JsonUtility.FromJson<LakeGroundData>(Resources.Load<TextAsset>("关卡地图/lake-volume").text);
            lakeShelf = Array.ConvertAll(data.shelf.points, MapPoint);
            foreach (var water in data.waters)
                lakeWaters.Add(new LakeGroundArea(Array.ConvertAll(water.points, MapPoint), water.width / (2 * MapPPU)));
            foreach (var ridge in data.ridges)
                lakeCliffs.Add(new LakeGroundArea(Array.ConvertAll(ridge.points, MapPoint)));
            foreach (var log in data.logs)
            {
                Vector2 at = MapPoint(log);
                lakeLogs.Add(new Rect(at.x - 2.8f, at.y - .35f, 5.6f, 1.5f));
            }

            foreach (var character in root.GetComponentsInChildren<CharacterArt>(true))
                if (!character.GetComponent<LakeFootShadow>())
                    character.gameObject.AddComponent<LakeFootShadow>();
            var player = GameRoot.I.Player;
            if (!player.GetComponent<LakeFootShadow>())
                player.gameObject.AddComponent<LakeFootShadow>();
        }

        bool LakeGroundBlocked(Vector2 at)
        {
            if (selectedName != "lake")
                return false;
            foreach (var log in lakeLogs)
                if (log.Contains(at))
                    return true;
            // Mountain tops keep the authored trail entrances. Bare cliff faces are solid.
            foreach (var cliff in lakeCliffs)
                if (cliff.SignedDistance(at) < 0 && LakeTerrain.PathDistance(at, selectedPath, false) > 5.4f)
                    return true;
            foreach (var water in lakeWaters)
            {
                if (water.SignedDistance(at) >= 0)
                    continue;
                if (water.Radius > 0 && water.Radius < 3)
                    return true;
                if (OnSceneryCollider(at, true))
                    return false;
                // Open water requires a bridge, an active floe, or the permanent ice shelf.
                if (water.Radius == 0)
                    return !LakeTerrain.Contains(at, lakeShelf);
                return at.x < MapPoint(1090, 0).x || !SelectedPixel(at, selectedCells);
            }

            return false;
        }

        // 用移动方向和山坡朝向的点积区分上坡与下坡。只有沿山坡向上走时才减速。
        float LakeMovementScale(Vector2 from, Vector2 to)
        {
            if (selectedName != "lake" || selectedPath == null || selectedPath.Length < 7)
                return 1;
            Vector2 a = selectedPath[5], b = selectedPath[6], axis = b - a;
            float t = Vector2.Dot(from - a, axis) / axis.sqrMagnitude;
            float across = Mathf.Abs(Vector2.Dot(from - a, Vector2.Perpendicular(axis.normalized)));
            if (t < .04f || t > .84f || across > 8)
                return 1;
            float uphill = Mathf.Max(0, Vector2.Dot((to - from).normalized, axis.normalized));
            return Mathf.Lerp(1, .62f, uphill);
        }
    }

    // A small ground contact anchors the sprite while foot sorting handles occlusion.
    public sealed class LakeFootShadow : MonoBehaviour
    {
        static Sprite shadowSprite;
        SpriteRenderer source, shadow;
        void Awake()
        {
            source = GetComponent<SpriteRenderer>();
            if (!shadowSprite)
            {
                var texture = new Texture2D(32, 16, TextureFormat.RGBA32, false);
                var pixels = new Color[32 * 16];
                for (int y = 0; y < 16; y++)
                    for (int x = 0; x < 32; x++)
                    {
                        float radius = new Vector2((x - 15.5f) / 15.5f, (y - 7.5f) / 7.5f).magnitude;
                        pixels[y * 32 + x] = new Color(.08f, .13f, .09f, Mathf.Clamp01(1 - radius) * .38f);
                    }

                texture.SetPixels(pixels);
                texture.Apply();
                shadowSprite = Sprite.Create(texture, new Rect(0, 0, 32, 16), Vector2.one * .5f, 32);
            }

            var contact = new GameObject("脚下接触阴影");
            contact.transform.SetParent(transform, false);
            contact.transform.localPosition = new Vector3(0, -.06f, 0);
            contact.transform.localScale = new Vector3(.95f, .55f, 1);
            shadow = contact.AddComponent<SpriteRenderer>();
            shadow.sprite = shadowSprite;
        }

        void LateUpdate()
        {
            shadow.enabled = source && source.enabled && GameRoot.I && GameRoot.I.World.SelectedName == "lake";
            if (source)
                shadow.sortingOrder = source.sortingOrder - 1;
        }
    }
}
