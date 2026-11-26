// 为 BattleDirector 提供首领普通弹幕，按首领和阶段组织发射轨迹与节奏。
using UnityEngine;

namespace Suixingtan
{
    public partial class BattleDirector
    {
        const float Tau = Mathf.PI * 2;
        static Vector2 Polar(float a, float length) => new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * length;
        float BossCadence(EnemyActor e) => e.volley % 6 == 0 ? 1.6f : e.style == 4 ? .66f : e.phase >= 4 ? .64f : .72f;
        // Smooth radial speed modulation draws petals; paired layers counter-rotate on measured beats.
        void Lace(Vector2 p, int count, float rotation, float speed, int petals, float depth, Color c, float radius = .18f)
        {
            for (int i = 0; i < count; i++)
            {
                float a = rotation + Tau * i / count;
                float v = speed + depth * Mathf.Cos(petals * (a - rotation));
                Color tint = Color.Lerp(c, Color.white, .25f * (1 + Mathf.Sin(a * petals)) * .5f);
                Emit(p, Polar(a, v), false, 1, tint, radius);
            }
        }

        void Petals(Vector2 p, int petals, int beads, float rotation, float speed, Color c, bool rainbow = false)
        {
            for (int j = 0; j < petals; j++)
            {
                Color color = rainbow ? Color.HSVToRGB((j / (float)petals + .04f) % 1, .48f, 1) : Color.Lerp(c, Color.white, (j % 2) * .22f);
                float axis = -Mathf.PI / 2 + rotation + Tau * j / petals;
                for (int k = 0; k < beads; k++)
                {
                    float t = (k - (beads - 1) * .5f) / Mathf.Max(1, (beads - 1) * .5f);
                    Emit(p, Polar(axis + t * .22f, speed + .65f * (1 - t * t)), false, 1, color, .18f - .025f * Mathf.Abs(t));
                }
            }
        }

        // 选择当前首领阶段对应的常规弹幕组合。
        void FireBoss(EnemyActor e, Vector2 p)
        {
            if (e.phase != 1)
                // FireBoss 的这套普通弹幕只在第一阶段运行。
                return;
            int beat = e.volley++;
            float turn = beat * Mathf.PI / 30;
            if (e.style == 2)
            {
                projectileArt = "ice";
                Lace(p, 36, turn, 2, 6, .65f, new Color(.25f, .75f, 1));
            }
            else if (e.style == 3)
            {
                projectileArt = "orb";
                Petals(p, 5, 7, turn, 1.9f, new Color(1, .7f, .3f), true);
            }
            else if (e.style == 4)
            {
                projectileArt = "needle";
                for (int side = -1; side <= 1; side += 2)
                    Petals(p + Vector2.right * side * .6f, 4, 5, side * turn, 2.1f, new Color(.8f, .94f, 1));
            }
            else
            {
                projectileArt = "star";
                Lace(p, 40, turn, 2.05f, 5, .75f, new Color(1, .22f, .46f), .19f);
            }
        }
    }
}
