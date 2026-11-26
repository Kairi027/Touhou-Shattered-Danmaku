// 为 BattleDirector 提供首领特殊技能，管理预警、分阶段发射、召唤物和清理。
using System.Collections.Generic;
using UnityEngine;

namespace Suixingtan
{
    public enum BossSkill
    {
        None,
        Burst,
        Fan,
        Homing,
        Dash,
        Cannon,
        TimeStop,
        Laser,
        Summon,
        TrackingLaser,
        Spear
    }

    public partial class BattleDirector
    {
        static Sprite batSprite;
        static Sprite BatSprite()
        {
            if (batSprite)
                return batSprite;
            var t = new Texture2D(20, 12, TextureFormat.RGBA32, false)
            {filterMode = FilterMode.Point};
            for (int y = 0; y < 12; y++)
                for (int x = 0; x < 20; x++)
                {
                    int d = Mathf.Abs(x - 10);
                    bool body = d <= 2 && y >= 3 && y <= 9;
                    bool wing = d > 2 && d <= 9 && y >= 3 + d / 4 && y <= 10 - d / 3;
                    Color c = body || wing ? new Color(.4f, .13f, .3f, 1) : Color.clear;
                    if ((x == 9 || x == 11) && y == 8)
                        c = Color.red;
                    t.SetPixel(x, y, c);
                }

            t.Apply();
            batSprite = Sprite.Create(t, new Rect(0, 0, 20, 12), new Vector2(.5f, .5f), 20);
            return batSprite;
        }

        float timeStopEnd;
        public bool TimeStopped => clock < timeStopEnd;
        Color SkillColor(EnemyActor e) => e.style == 2 ? Color.cyan : e.style == 3 ? new Color(1, .7f, .3f) : e.style == 4 ? new Color(.75f, .85f, 1) : new Color(1, .2f, .4f);
        BossSkill[] SkillCycle(EnemyActor e)
        {
            var list = new System.Collections.Generic.List<BossSkill>{BossSkill.Burst, BossSkill.Fan};
            if (e.phase >= 3)
            {
                list.Add(e.style == 2 || e.style == 5 ? BossSkill.Homing : e.style == 3 ? BossSkill.Dash : BossSkill.TimeStop);
                if (e.style == 5)
                    list.Add(BossSkill.Summon);
            }

            if (e.phase >= 4)
                list.Add(e.style == 3 ? BossSkill.Cannon : e.style == 5 ? BossSkill.TrackingLaser : BossSkill.Laser);
            if (e.phase >= 5)
                list.Add(BossSkill.Spear);
            return list.ToArray();
        }

        public static string SkillName(BossSkill s)
        {
            string[] names = {"追击", "瞄准三连射", "定向扇射", "追踪弹", "气功突进", "蓄力气功炮", "时停 · 静止飞刀", "锁定射线", "蝙蝠召唤", "血色追瞄激光", "冈格尼尔"};
            return names[(int)s];
        }

        readonly Stack<(LineRenderer line, LineRenderer halo)> warningPool = new Stack<(LineRenderer, LineRenderer)>();
        readonly Stack<GameObject> batPool = new Stack<GameObject>();
        Material warningMaterial;
        // 中断当前技能并释放其运行对象。
        void InterruptSkills()
        {
            timeStopEnd = 0;
            foreach (var enemy in Enemies)
            {
                ReleaseWarning(enemy);
                enemy.skill = BossSkill.None;
                enemy.recoverUntil = clock + .8f;
            }
        }

        void ClearBossSkills()
        {
            InterruptSkills();
            for (int i = Enemies.Count - 1; i >= 0; i--)
            {
                var enemy = Enemies[i];
                if (enemy.summoned)
                    ReleaseBat(enemy);
            }
        }

        LineRenderer Line(EnemyActor enemy)
        {
            if (enemy.telegraph)
                return enemy.telegraph;
            if (!warningPool.TryPop(out var warning))
            {
                if (!warningMaterial)
                    warningMaterial = new Material(Shader.Find("Sprites/Default"));
                var go = new GameObject("技能预警");
                go.transform.SetParent(transform, false);
                var line = go.AddComponent<LineRenderer>();
                line.sharedMaterial = warningMaterial;
                line.sortingOrder = 1600;
                var haloGo = new GameObject("技能光晕");
                haloGo.transform.SetParent(go.transform, false);
                var halo = haloGo.AddComponent<LineRenderer>();
                halo.sharedMaterial = warningMaterial;
                halo.sortingOrder = 1599;
                warning = (line, halo);
            }

            enemy.telegraph = warning.line;
            enemy.telegraphHalo = warning.halo;
            warning.halo.positionCount = 0;
            warning.line.gameObject.SetActive(true);
            return warning.line;
        }

        void ReleaseWarning(EnemyActor enemy)
        {
            if (!enemy.telegraph)
                return;
            enemy.telegraph.positionCount = 0;
            enemy.telegraphHalo.positionCount = 0;
            enemy.telegraph.gameObject.SetActive(false);
            warningPool.Push((enemy.telegraph, enemy.telegraphHalo));
            enemy.telegraph = enemy.telegraphHalo = null;
        }

        GameObject RentBat(Vector2 position, Color color)
        {
            if (!batPool.TryPop(out var bat))
                bat = PixelArt.Sprite("血月蝙蝠", position, Vector2.one, Color.white, transform, true, 1000);
            var renderer = bat.GetComponent<SpriteRenderer>();
            renderer.sprite = BatSprite();
            renderer.color = color;
            renderer.sortingOrder = 1000 - Mathf.RoundToInt(position.y * 10);
            bat.transform.SetPositionAndRotation(position, Quaternion.identity);
            bat.transform.localScale = Vector3.one * 1.008f;
            bat.SetActive(true);
            return bat;
        }

        void ReleaseBat(EnemyActor enemy)
        {
            ReleaseWarning(enemy);
            enemy.state = EnemyState.Dead;
            if (enemy.go)
            {
                enemy.go.SetActive(false);
                batPool.Push(enemy.go);
                enemy.go = null;
            }

            Enemies.Remove(enemy);
        }

        void OnDestroy()
        {
            if (warningMaterial)
                Destroy(warningMaterial);
        }

        Vector2 BeamEnd(Vector2 p, Vector2 dir)
        {
            var w = GameRoot.I.World;
            Vector2 end = p;
            for (float d = .2f; d < 24; d += .2f)
            {
                var q = p + dir * d;
                if (w.ProjectileBlocked(end, q))
                    break;
                end = q;
            }

            return end;
        }

        void ShowLine(EnemyActor e, Vector2 dir, bool damaging)
        {
            var line = Line(e);
            Vector2 p = e.go.transform.position, end = BeamEnd(p, dir);
            line.positionCount = 2;
            line.SetPosition(0, p);
            line.SetPosition(1, end);
            line.widthMultiplier = damaging ? .375f : .075f;
            Color c = SkillColor(e);
            c.a = damaging ? 1 : .55f;
            line.startColor = line.endColor = c;
            var halo = e.telegraphHalo;
            halo.positionCount = 2;
            halo.SetPosition(0, p);
            halo.SetPosition(1, end);
            halo.widthMultiplier = damaging ? .75f : .15f;
            Color glow = c;
            glow.a = .18f;
            halo.startColor = halo.endColor = glow;
            if (damaging && SegmentDistance(p, end, GameRoot.I.Player.transform.position) < .24f)
                GameRoot.I.Player.Hit();
        }

        int CountShots(EnemyActor enemy)
        {
            int count = 0;
            foreach (var bullet in bullets)
                if (bullet.owner == enemy)
                    count++;
            return count;
        }

        void Shot(EnemyActor e, Vector2 p, Vector2 dir, float speed, float radius = .19f, bool homing = false, float delay = 0)
        {
            if (CountShots(e) >= 36)
                return;
            projectileArt = e.style == 2 ? "ice" : e.style == 4 ? "needle" : e.style == 5 ? "star" : "orb";
            int n = bullets.Count;
            Emit(p, dir * speed, false, 1, SkillColor(e), radius);
            if (bullets.Count > n)
            {
                var b = bullets[bullets.Count - 1];
                b.owner = e;
                b.homingUntil = homing ? clock + 1.5f : 0;
                b.releaseAt = clock + delay;
                b.expires = clock + delay + 6;
            }
        }

        void Spread(EnemyActor e, int count, float spread, float speed)
        {
            Vector2 p = e.go.transform.position, dir = ((Vector2)GameRoot.I.Player.transform.position - p).normalized;
            for (int i = 0; i < count; i++)
                Shot(e, p, Quaternion.Euler(0, 0, (i - (count - 1) * .5f) * spread) * dir, speed);
        }

        void FinishSkill(EnemyActor e, float recovery = .8f)
        {
            ReleaseWarning(e);
            e.skill = BossSkill.None;
            e.recoverUntil = clock + recovery;
        }

        // 登记技能起始信息并创建对应的预警表现。
        void StartSkill(EnemyActor e)
        {
            var cycle = SkillCycle(e);
            e.skill = cycle[e.skillIndex++ % cycle.Length];
            // 对技能数取余，按预设顺序循环选招。
            e.skillAt = clock;
            // 记录技能开始时刻，TickBossSkill 用经过时间推进预警和攻击。
            e.skillShots = 0;
            // 技能起手时记住瞄准方向，使用 skillAim 的预警和攻击就能对准同一条线。
            e.skillAim = ((Vector2)GameRoot.I.Player.transform.position - (Vector2)e.go.transform.position).normalized;
        }

        void lineArrow(EnemyActor e)
        {
            var line = Line(e);
            Vector2 p = e.go.transform.position, end = BeamEnd(p, e.skillAim), side = new Vector2(-e.skillAim.y, e.skillAim.x);
            line.positionCount = 5;
            line.SetPosition(0, p);
            line.SetPosition(1, end);
            line.SetPosition(2, end - e.skillAim * .7f + side * .4f);
            line.SetPosition(3, end);
            line.SetPosition(4, end - e.skillAim * .7f - side * .4f);
        }

        void ShowSummon(EnemyActor e)
        {
            var line = Line(e);
            line.positionCount = 34;
            line.widthMultiplier = .05f;
            line.startColor = line.endColor = SkillColor(e);
            Vector2 p = e.go.transform.position;
            for (int i = 0; i < 34; i++)
            {
                int side = i < 17 ? -1 : 1;
                float a = (i % 17) * Mathf.PI * 2 / 16;
                Vector2 q = p + new Vector2(side * 3, 2) + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * .6f;
                line.SetPosition(i, q);
            }
        }

        // 按技能计时推进预警、攻击和结束阶段。
        void TickBossSkill(EnemyActor e)
        {
            var g = GameRoot.I;
            Vector2 p = e.go.transform.position, aim = ((Vector2)g.Player.transform.position - p).normalized;
            e.facing = aim;
            e.awareness = Awareness.Chase;
            if (e.skill == BossSkill.None)
            {
                if (Vector2.Distance(p, g.Player.transform.position) > 3.4f)
                    Move(e, g.Player.transform.position, e.style == 4 ? 2.1f : 1.65f);
                if (clock >= e.recoverUntil && g.World.HasLineOfSight(p, g.Player.transform.position))
                    StartSkill(e);
                else
                    return;
            }

            // 用技能已持续的时间推进预警、出招和收招，一招可以跨很多帧。
            float age = clock - e.skillAt;
            Warning = SpellName(e) + " · " + SkillName(e.skill);
            if (e.skill == BossSkill.Burst)
            {
                if (Vector2.Distance(p, g.Player.transform.position) > 3.4f)
                    Move(e, g.Player.transform.position, 1.6f);
                if (age >= e.skillShots * .18f && e.skillShots < 3)
                {
                    Shot(e, p, aim, 5.5f);
                    e.skillShots++;
                }

                if (e.skillShots == 3)
                    FinishSkill(e);
            }
            else if (e.skill == BossSkill.Fan)
            {
                Spread(e, e.style == 4 ? 7 : 5, e.style == 4 ? 7 : 12, 5);
                FinishSkill(e);
            }
            else if (e.skill == BossSkill.Homing)
            {
                for (int i = -1; i <= 1; i += 2)
                    Shot(e, p, Quaternion.Euler(0, 0, i * 12) * aim, 3.2f, .22f, true);
                FinishSkill(e);
            }
            else if (e.skill == BossSkill.TimeStop)
            {
                if (e.skillShots == 0)
                {
                    timeStopEnd = clock + 1.4f;
                    e.skillShots = 1;
                    ReleaseWarning(e);
                }

                if (age >= (e.skillShots - 1) * .18f && e.skillShots <= 7)
                {
                    float a = (e.skillShots - 1) * Mathf.PI * 2 / 7;
                    Vector2 q = (Vector2)g.Player.transform.position + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 3;
                    if (g.World.CanStand(q))
                        Shot(e, q, ((Vector2)g.Player.transform.position - q).normalized, 5, .19f, false, Mathf.Max(0, timeStopEnd - clock));
                    e.skillShots++;
                }

                if (age >= 1.4f)
                    FinishSkill(e);
            }
            else if (e.skill == BossSkill.Laser || e.skill == BossSkill.Spear || e.skill == BossSkill.TrackingLaser)
            {
                bool tracking = e.skill == BossSkill.TrackingLaser;
                float preview = tracking ? 1.2f : 1, duration = tracking ? 2 : .2f;
                if (age < (tracking ? preview : preview - .3f))
                    e.skillAim = aim;
                if (tracking && age >= preview)
                {
                    float angle = Mathf.MoveTowardsAngle(Mathf.Atan2(e.skillAim.y, e.skillAim.x) * Mathf.Rad2Deg, Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg, 25 * Time.deltaTime);
                    e.skillAim = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
                }

                ShowLine(e, e.skillAim, age >= preview && age < preview + duration);
                if (age >= preview + duration)
                {
                    if (e.skill == BossSkill.Spear && ++e.skillShots < 3)
                    {
                        e.skillAt = clock;
                        e.skillAim = aim;
                    }
                    else
                        FinishSkill(e, tracking ? 1.2f : .8f);
                }
            }
            else if (e.skill == BossSkill.Dash || e.skill == BossSkill.Cannon)
            {
                ShowLine(e, e.skillAim, false);
                if (e.skill == BossSkill.Dash)
                {
                    lineArrow(e);
                }

                if (age < 1)
                    return;
                if (e.skill == BossSkill.Cannon)
                {
                    for (int i = -1; i <= 1; i++)
                        Shot(e, p, Quaternion.Euler(0, 0, i * 9) * e.skillAim, 4, .32f);
                    FinishSkill(e);
                }
                else
                {
                    if (age < 1.55f)
                    {
                        Vector2 q = g.World.ResolveMove(p, p + e.skillAim * 10 * Time.deltaTime);
                        e.go.transform.position = q;
                        if (Vector2.Distance(q, g.Player.transform.position) < .7f)
                            g.Player.Hit();
                    }
                    else
                    {
                        Spread(e, 5, 12, 5);
                        FinishSkill(e);
                    }
                }
            }
            else if (e.skill == BossSkill.Summon)
            {
                if (age < 1)
                {
                    ShowSummon(e);
                    return;
                }

                int count = 0;
                foreach (var enemy in Enemies)
                    if (enemy.summoned)
                        count++;
                for (int i = -1; i <= 1 && count < 2; i += 2)
                {
                    Vector2 q = p + new Vector2(i * 3, 2);
                    if (!g.World.CanStand(q) || Vector2.Distance(q, g.Player.transform.position) < 4)
                        continue;
                    var go = RentBat(q, SkillColor(e));
                    Enemies.Add(new EnemyActor{go = go, home = q, hp = 8, maxHp = 8, style = 0, encounter = -1, name = "血月蝙蝠", summoned = true, owner = e, territory = g.World.Arena, awareness = Awareness.Chase, memory = float.PositiveInfinity, next = clock + 1, state = EnemyState.Attack});
                    count++;
                }

                FinishSkill(e);
            }
        }
    }
}
