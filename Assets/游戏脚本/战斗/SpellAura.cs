// 根据符卡类型生成并更新施放特效与范围表现。
using System.Collections.Generic;
using UnityEngine;

namespace Suixingtan
{
    public sealed class SpellAura : MonoBehaviour
    {
        sealed class Aura
        {
            internal GameObject Root;
            internal readonly LineRenderer[] Rings = new LineRenderer[3];
            internal int Kind;
            internal float End;
        }

        // 场景首次需要法阵时才创建管理对象，后续优先复用已经播完的法阵。
        static SpellAura instance;
        readonly List<Aura> active = new List<Aura>();
        readonly Stack<Aura> pool = new Stack<Aura>();
        Material material;
        public static void Cast(int id, float duration)
        {
            if (!instance)
            {
                var root = new GameObject("符卡法阵池");
                root.transform.SetParent(GameRoot.I.transform, false);
                instance = root.AddComponent<SpellAura>();
            }

            instance.Play(id, duration);
        }

        void Play(int id, float duration)
        {
            if (!pool.TryPop(out var aura))
                aura = Create();
            aura.Kind = id;
            aura.End = Time.time + duration;
            foreach (var ring in aura.Rings)
                ring.positionCount = id == 5 ? 8 : id == 6 ? 6 : 64;
            Draw(aura, GameRoot.I.Player.transform.position, Time.time);
            aura.Root.SetActive(true);
            active.Add(aura);
        }

        Aura Create()
        {
            if (!material)
                material = new Material(Shader.Find("Sprites/Default"));
            var aura = new Aura{Root = new GameObject("符卡法阵")};
            aura.Root.transform.SetParent(transform, false);
            aura.Root.SetActive(false);
            for (int index = 0; index < aura.Rings.Length; index++)
            {
                var child = new GameObject("旋转结界 " + index);
                child.transform.SetParent(aura.Root.transform, false);
                var line = child.AddComponent<LineRenderer>();
                line.sharedMaterial = material;
                line.useWorldSpace = false;
                line.loop = true;
                line.widthMultiplier = .035f + index * .015f;
                line.sortingOrder = 1801;
                aura.Rings[index] = line;
            }

            return aura;
        }

        void Update()
        {
            var game = GameRoot.I;
            float now = Time.time;
            for (int index = active.Count - 1; index >= 0; index--)
            {
                var aura = active[index];
                if (!game || game.Mode != Flow.Explore || game.Player.Dead || now >= aura.End)
                {
                    aura.Root.SetActive(false);
                    pool.Push(aura);
                    active.RemoveAt(index);
                    continue;
                }

                Draw(aura, game.Player.transform.position, now);
            }
        }

        static void Draw(Aura aura, Vector3 position, float now)
        {
            aura.Root.transform.position = position;
            var color = ShopInventory.Colors[aura.Kind];
            color.a = Mathf.Clamp(aura.End - now, 0, .85f);
            for (int index = 0; index < aura.Rings.Length; index++)
            {
                var line = aura.Rings[index];
                float radius = aura.Kind == 3 ? 1 + index * .55f + (now % 1.5f) * 3 : 1 + index * .4f;
                int points = line.positionCount;
                for (int point = 0; point < points; point++)
                {
                    int vertex = aura.Kind == 5 ? point * 3 % 8 : aura.Kind == 6 ? point * 2 % 6 : point;
                    float angle = vertex * Mathf.PI * 2 / points;
                    line.SetPosition(point, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
                }

                line.transform.localRotation = Quaternion.Euler(0, 0, now * (index % 2 == 0 ? 65 : -45));
                line.startColor = line.endColor = color;
            }
        }

        void OnDestroy()
        {
            if (instance == this)
                instance = null;
            if (material)
                Destroy(material);
        }
    }
}
