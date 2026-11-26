// 生成并更新短时战斗粒子，用于命中等即时反馈。
using System.Collections.Generic;
using UnityEngine;

namespace Suixingtan
{
    public sealed class GameplayVfx : MonoBehaviour
    {
        const int Capacity = 320;
        struct Spark
        {
            internal SpriteRenderer Renderer;
            internal Vector2 Velocity;
            internal float Age, Life, Size;
            internal Color Color;
        }

        static GameplayVfx instance;
        readonly List<Spark> active = new List<Spark>(Capacity);
        readonly Stack<SpriteRenderer> pool = new Stack<SpriteRenderer>();
        public static int ActiveCount => instance ? instance.active.Count : 0;
        public static void Burst(Vector2 position, Color color, int count = 8, float duration = .25f, float speed = 3)
        {
            if (!instance)
            {
                var root = new GameObject("玩法粒子池");
                root.transform.SetParent(GameRoot.I.transform, false);
                instance = root.AddComponent<GameplayVfx>();
            }

            for (int index = 0; index < count && instance.active.Count < Capacity; index++)
            {
                if (!instance.pool.TryPop(out var renderer))
                    renderer = PixelArt.Sprite("事件粒子", position, Vector2.one, color, instance.transform, true, 1800).GetComponent<SpriteRenderer>();
                float angle = index * Mathf.PI * 2 / count + Random.Range(-.2f, .2f);
                var spark = new Spark{Renderer = renderer, Velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Random.Range(speed * .4f, speed), Life = duration, Size = Random.Range(.06f, .16f), Color = color};
                var world = GameRoot.I.World;
                renderer.transform.position = world.UsesLakeModels ? world.LakePoint(position, .7f) : (Vector3)position;
                SetAppearance(spark, 1);
                renderer.gameObject.SetActive(true);
                instance.active.Add(spark);
            }
        }

        void Update()
        {
            var game = GameRoot.I;
            if (!game)
                return;
            bool clear = game.Mode == Flow.Menu;
            if (!clear && (game.Paused || game.DialogueOpen || game.MapOpen || game.ItemOpen))
                return;
            float delta = Time.deltaTime;
            float drag = Mathf.Exp(-3 * delta);
            for (int index = active.Count - 1; index >= 0; index--)
            {
                var spark = active[index];
                spark.Age += delta;
                if (clear || spark.Age >= spark.Life)
                {
                    spark.Renderer.gameObject.SetActive(false);
                    pool.Push(spark.Renderer);
                    active.RemoveAt(index);
                    continue;
                }

                Vector2 p = (Vector2)spark.Renderer.transform.position + spark.Velocity * delta;
                spark.Renderer.transform.position = game.World.UsesLakeModels ? game.World.LakePoint(p, .7f) : (Vector3)p;
                spark.Velocity *= drag;
                SetAppearance(spark, 1 - spark.Age / spark.Life);
                active[index] = spark;
            }
        }

        static void SetAppearance(Spark spark, float alpha)
        {
            spark.Renderer.transform.localScale = Vector3.one * (spark.Size * (.4f + alpha));
            var color = spark.Color;
            color.a = alpha;
            spark.Renderer.color = color;
        }

        void OnDestroy()
        {
            if (instance == this)
                instance = null;
        }
    }
}
