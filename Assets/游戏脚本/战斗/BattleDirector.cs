// 管理敌人、敌我弹体、命中结算、首领阶段和战斗清理。
using System.Collections.Generic;
using UnityEngine;

namespace Suixingtan
{
    // 保存弹体运行状态，供逐帧移动、碰撞和回收使用。
    public class Bullet
    {
        public GameObject go;
        public Vector2 velocity;
        public bool friendly;
        public float damage, expires, radius;
        public bool frozen;
        public EnemyActor owner;
        public float homingUntil, releaseAt;
    }

    public enum EnemyState
    {
        Entrance,
        Telegraph,
        Attack,
        Reposition,
        Transition,
        Dead
    }

    public enum Awareness
    {
        Patrol,
        Chase,
        Return
    }

    // 保存单个敌人的位置对象、战斗状态和行为计时。
    public class EnemyActor
    {
        public CharacterArt art;
        public GameObject go;
        public float hp, maxHp, next, angle, phaseStart;
        public int style, phase = 1, encounter, volley;
        public EnemyState state;
        public Vector2 target, home, facing = Vector2.down, lastSeen;
        public string name;
        public bool summoned;
        public EnemyActor owner;
        public BossSkill skill;
        public float skillAt, recoverUntil;
        public int skillIndex, skillShots;
        public Vector2 skillAim;
        public LineRenderer telegraph;
        internal LineRenderer telegraphHalo;
        public Awareness awareness;
        public float memory, patrolNext;
        public Rect territory;
        internal int hitFrame = -1;
        internal Rect bodyHitbox;
        public bool Boss => style >= 2;
        public int PhaseCount => style == 5 ? 5 : 4;
        public float transitionUntil;
    }

    public partial class BattleDirector : MonoBehaviour
    {
        public readonly List<EnemyActor> Enemies = new List<EnemyActor>();
        readonly List<Bullet> bullets = new List<Bullet>();
        readonly Stack<Bullet> pool = new Stack<Bullet>(); //弹体对象池
        string projectileArt = "orb";
        float clock, freezeEnd, sealEnd;
        float sealRemaining;
        int stage;
        public string Warning { get; private set; } = "";
        public int ActiveBullets => bullets.Count;
        public EnemyActor ActiveBoss => !GameRoot.I.World.BossReady ? null : Enemies.Find(e => e.Boss && e.state != EnemyState.Dead && e.awareness == Awareness.Chase);
        // 检查服务点附近是否存在会妨碍交互的敌人。
        public bool ThreatensServiceAt(Vector2 position) => Enemies.Exists(e => e.state != EnemyState.Dead && e.awareness == Awareness.Chase && Vector2.Distance(e.go.transform.position, position) <= 4f && GameRoot.I.World.HasLineOfSight(e.go.transform.position, position));
        public bool InCombat => Enemies.Exists(e => e.state != EnemyState.Dead && e.awareness == Awareness.Chase);
        public float BossHP => ActiveBoss == null ? 0 : ActiveBoss.hp;
        public float BossMax => ActiveBoss == null ? 1 : ActiveBoss.maxHp;
        
        public void Begin(int level, int index)   //初始化和敌人创建
        {
            Populate(level);
            AlertEncounter(index);
        }

        public void Populate(int level)
        {
            Clear();
            stage = level;
        }

        // 创建敌方角色并登记其类型、生命和行动范围等数据。
        public void AddEnemy(ExploreWorld.Point point, int level)
        {
            stage = level;
            int style = point.id < 2 ? point.id : level == 0 ? 2 : level == 1 ? 3 : point.id == 2 ? 4 : 5;
            float hp = style < 2 ? 12 + level * 3 : style == 2 ? 480 : style == 3 ? 850 : style == 4 ? 900 : 1400;
            var home = point.pos;
            var territory = style >= 2 ? GameRoot.I.World.Arena : new Rect(home - Vector2.one * 7, Vector2.one * 14);
            Enemies.Add(new EnemyActor{go = point.go, art = point.go.GetComponent<CharacterArt>(), home = home, target = home, lastSeen = home, hp = hp, maxHp = hp, style = style, encounter = point.id, name = point.title, state = EnemyState.Reposition, territory = territory});
        }

        public void ClearProjectiles()
        {
            ClearBossSkills();
            // 从后向前处理弹体，回收当前弹体时，前面等待处理的索引仍然有效。
            for (int i = bullets.Count - 1; i >= 0; i--)
                Recycle(i);
        }

        public void AlertEncounter(int id)
        {
            foreach (var e in Enemies)
                if (e.encounter == id && e.state != EnemyState.Dead && (!e.Boss || GameRoot.I.World.BossReady))
                    Alert(e);
        }

        void Alert(EnemyActor e)
        {
            e.awareness = Awareness.Chase;
            e.lastSeen = GameRoot.I.Player.transform.position;
            e.memory = clock + 3;
            e.next = Mathf.Max(e.next, clock + .45f);
        }

        // 结合玩家位置和地图遮挡判断敌人能否发现玩家。
        public bool CanSee(EnemyActor e, Vector2 player)
        {
            Vector2 delta = player - (Vector2)e.go.transform.position;
            float range = e.Boss ? 9 : 7;
            return delta.sqrMagnitude <= range * range && e.territory.Contains(player) && Vector2.Dot(e.facing, delta.normalized) >= .34f && GameRoot.I.World.HasLineOfSight(e.go.transform.position, player);
        // 索敌同时判断距离、活动区、朝向点积和地图视线。
        }

        // 在战斗允许推进时更新敌人与弹体，处理移动、命中和回收。
        // 先更新敌人，再推进弹体并判断命中。战斗时钟可停住，Unity 的帧更新仍会继续执行。
        void Update()
        {
        //取全局入口
            var g = GameRoot.I;
            
            if (g.Mode != Flow.Explore || g.Paused || g.DialogueOpen || g.ItemOpen || g.UpgradeOpen || g.MapOpen || g.World.Transitioning || (g.World.ArenaLocked && !g.World.BossReady))
                return;
            // 战斗有独立时钟。封印生效时倒数封印时间，可依赖战斗时钟的敌人行动和出招暂缓。
            bool sealedNow = sealRemaining > 0;
            if (sealedNow)
                sealRemaining -= Time.deltaTime;
            else
                clock += Time.deltaTime;
            Warning = "";
            
            
            foreach (var e in Enemies.ToArray()) // 遍历所有敌人、逐个更新
            {
                if (e.state == EnemyState.Dead)
                    continue;
                Vector2 before = e.go.transform.position;
                if (!sealedNow && clock >= sealEnd)
                    Tick(e);
                e.hitFrame = -1;
                Vector2 delta = (Vector2)e.go.transform.position - before;
                if (e.art)
                    e.art.Pose(e.awareness == Awareness.Chase ? e.facing : delta, delta.sqrMagnitude > .00001f);
                e.go.GetComponent<SpriteRenderer>().sortingOrder = 1000 - Mathf.RoundToInt(e.go.transform.position.y * 10);
            }

            for (int i = bullets.Count - 1; i >= 0; i--) // 更新所有弹体
            {
                if (i >= bullets.Count)
                    continue;
                var b = bullets[i];
                if (!b.friendly && sealedNow)
                    continue;
                if (clock < b.releaseAt || TimeStopped || (!b.friendly && clock < freezeEnd))
                    continue;
                if (!b.friendly && clock < b.homingUntil)
                {
                    Vector2 target = ((Vector2)g.Player.transform.position - (Vector2)b.go.transform.position).normalized;
                    float angle = Mathf.MoveTowardsAngle(Mathf.Atan2(b.velocity.y, b.velocity.x) * Mathf.Rad2Deg, Mathf.Atan2(target.y, target.x) * Mathf.Rad2Deg, 65 * Time.deltaTime);
                    b.velocity = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad)) * b.velocity.magnitude;
                    b.go.transform.rotation = Quaternion.Euler(0, 0, angle);
                }

                Vector2 before = b.go.transform.position, p = before + b.velocity * Time.deltaTime;
                // 以速度乘帧间隔计算弹体新位置，用前后坐标组成命中检测线段。
                b.go.transform.position = g.World.UsesLakeModels ? g.World.LakePoint(p, .63f) : (Vector3)p;
                float clear = g.World.ProjectileClearFraction(before, p);
                // 得到线段未被地图挡住的比例，友方弹只考虑遮挡前命中的敌人。
                
                
                //超过存活时间就回收
                bool remove = clock > b.expires;
                
                //友方弹命中敌人
                if (!remove && b.friendly)
                {
                    EnemyActor hit = null;
                    float nearest = clear;
                    foreach (var e in Enemies)
                        if (e.state != EnemyState.Dead && (!e.Boss || g.World.BossReady))
                        {
                            float fraction = EnemyHitFraction(before, p, e, b.radius);
                            if (fraction <= nearest)
                            {
                                nearest = fraction;
                                hit = e;
                            }
                        }

                    if (hit != null)
                    {
                        Damage(hit, b.damage);
                        // 把最近命中的敌人和弹体伤害交给 Damage，随后标记弹体待回收。
                        remove = true;
                    }
                }
                
                // 地图遮挡回收
                remove |= clear < 1;
                
                //敌方弹命中玩家
                if (!remove && !b.friendly && SegmentDistance(before, p, g.Player.transform.position) < b.radius + .09f)
                {
                    g.Player.Hit();
                    // 敌方弹体通过线段距离检测后，由玩家脚本处理伤害及防护。
                    if (g.Mode == Flow.Result)
                        return;
                    remove = true;
                }
              //  回收
                if (remove && i < bullets.Count && bullets[i] == b)
                    Recycle(i);
            }
        }

        static float SegmentDistance(Vector2 a, Vector2 b, Vector2 p)
        {
            Vector2 d = b - a;
            return Vector2.Distance(p, a + d * Mathf.Clamp01(Vector2.Dot(p - a, d) / Mathf.Max(.000001f, d.sqrMagnitude)));
        }

        internal static float EnemyHitFraction(Vector2 a, Vector2 b, EnemyActor enemy, float radius)
        {
            if (enemy.hitFrame != Time.frameCount)
            {
                enemy.hitFrame = Time.frameCount;
                var view = enemy.go.GetComponent<SpriteRenderer>();
                Vector2 size = view.sprite.bounds.size;
                Vector2 scale = enemy.go.transform.lossyScale;
                size = Vector2.Scale(size, new Vector2(Mathf.Abs(scale.x), Mathf.Abs(scale.y)));
                Vector2 center = enemy.go.transform.TransformPoint(view.sprite.bounds.center);
                Vector2 extent = new Vector2(size.x * .30f, size.y * .39f);
                enemy.bodyHitbox = Rect.MinMaxRect(center.x - extent.x, center.y - extent.y, center.x + extent.x, center.y + extent.y);
            }

            Vector2 half = enemy.bodyHitbox.size * .5f + Vector2.one * radius;
            Vector2 bodyCenter = enemy.bodyHitbox.center;
            Vector2 delta = b - a, low = bodyCenter - half, high = bodyCenter + half;
            float enter = 0, exit = 1;
            for (int axis = 0; axis < 2; axis++)
            {
                if (Mathf.Abs(delta[axis]) < .000001f)
                {
                    if (a[axis] < low[axis] || a[axis] > high[axis])
                        return float.PositiveInfinity;
                    continue;
                }

                float first = (low[axis] - a[axis]) / delta[axis];
                float last = (high[axis] - a[axis]) / delta[axis];
                enter = Mathf.Max(enter, Mathf.Min(first, last));
                exit = Mathf.Min(exit, Mathf.Max(first, last));
                if (enter > exit)
                    return float.PositiveInfinity;
            }

            return enter;
        }

        // 推进一个敌人的警戒、追击、移动和攻击状态。
        void Tick(EnemyActor e)
        {
            var g = GameRoot.I;
            Vector2 p = e.go.transform.position, player = g.Player.transform.position;
            if (e.Boss && !g.World.BossReady)
                return;
            if (e.Boss && e.state == EnemyState.Transition)
            {
                Warning = SpellName(e) + " · 阶段切换 / 锁血";
                if (clock < e.transitionUntil)
                    return;
                e.state = EnemyState.Reposition;
                e.next = clock + .6f;
            }

            if (!e.Boss && e.state == EnemyState.Entrance)
            {
                var here = g.World.RouteLocal(p);
                var goal = g.World.RouteLocal(player);
                Vector2 waypoint = g.World.RoutePosition(new Vector2(Mathf.MoveTowards(here.x, goal.x, 64 / g.World.RouteLength * 2), Mathf.MoveTowards(here.y, goal.y, .8f)));
                Move(e, waypoint, 2.8f);
                e.facing = (waypoint - p).normalized;
                Vector3 visible = g.World.UsesLakeModels ? g.World.LakePoint(p, .75f) : e.go.transform.position;
                Vector3 screen = Camera.main.WorldToViewportPoint(visible);
                if (screen.x > .04f && screen.x < .96f && screen.y > .04f && screen.y < .96f)
                {
                    e.state = EnemyState.Reposition;
                    Alert(e);
                    e.memory = float.PositiveInfinity;
                    e.next = clock + .8f;
                }

                return;
            }

            if (e.Boss && e.phase >= 2)
            {
                TickBossSkill(e);
                return;
            }

            if (e.Boss && g.World.ArenaLocked)
            {
                e.awareness = Awareness.Chase;
                e.memory = clock + 10;
                e.lastSeen = player;
            }

            // 看见玩家时刷新最后目击位置和追击记忆，失去视野后仍可短暂搜寻。
            if (CanSee(e, player))
            {
                if (e.awareness != Awareness.Chase)
                    Alert(e);
                e.lastSeen = player;
                e.memory = clock + 3;
            }

            if (e.awareness == Awareness.Chase)
            {
                if (!e.Boss && (!e.territory.Contains(player) || clock > e.memory))
                {
                    e.awareness = Awareness.Return;
                    e.target = e.home;
                }
                else
                {
                    Vector2 aim = player - p;
                    if (aim.sqrMagnitude > .001f)
                        e.facing = aim.normalized;
                    bool visible = g.World.HasLineOfSight(p, player);
                    if (!e.Boss && Vector2.Distance(p, visible ? player : e.lastSeen) > (visible ? 3 : .3f))
                        Move(e, visible ? player : e.lastSeen, e.Boss ? 1.5f : 2.6f);
                    if (e.Boss)
                    {
                        if (e.phase >= 2 && Vector2.Distance(p, player) > 3.4f)
                            Move(e, player, e.style == 4 ? 2.1f : 1.5f + (e.phase - 2) * .16f);
                        Warning = SpellName(e);
                    }

                    if (visible && clock >= e.next)
                    {
                        e.state = EnemyState.Attack;
                        Fire(e);
                        e.next = clock + (e.Boss ? BossCadence(e) : 1.65f);
                    }

                    if (e.Boss)
                        Warning = SpellName(e) + (e.next - clock < .35f ? " · 预警" : "");
                    return;
                }
            }

            // 离开追击范围后回到巡逻起点，再选择新的巡逻目标。
            if (e.awareness == Awareness.Return)
            {
                Move(e, e.home, 2.3f);
                if (Vector2.Distance(e.go.transform.position, e.home) < .4f)
                {
                    e.awareness = Awareness.Patrol;
                    e.patrolNext = 0;
                }

                return;
            }

            if (clock >= e.patrolNext || Vector2.Distance(p, e.target) < .3f)
            {
                e.patrolNext = clock + 3;
                for (int i = 0; i < 12; i++)
                {
                    Vector2 q = e.home + Random.insideUnitCircle * Mathf.Min(5.6f, e.territory.width * .4f);
                    if (g.World.CanStand(q) && g.World.HasLineOfSight(p, q))
                    {
                        e.target = q;
                        break;
                    }
                }
            }

            if (!Move(e, e.target, 1.1f))
                e.patrolNext = 0;
        }

        static readonly float[] MoveAngles = {0, 35, -35, 70, -70, 110, -110, 145, -145, 180};
        bool Move(EnemyActor e, Vector2 target, float speed)
        {
            var w = GameRoot.I.World;
            Vector2 p = e.go.transform.position, dir = (target - p).normalized;
            float step = Mathf.Min(speed * Time.deltaTime, Vector2.Distance(p, target));
            Vector2 best = p;
            float score = float.MaxValue;
            foreach (float angle in MoveAngles)
            {
                Vector2 d = Quaternion.Euler(0, 0, angle) * dir;
                Vector2 q = p + d * step;
                if (!e.territory.Contains(q))
                    continue;
                q = w.ResolveMove(p, q);
                if (Vector2.Distance(q, p) < .00001f || w.FatalGround(q))
                    continue;
                float cost = Vector2.Distance(q, target);
                if (cost < score)
                {
                    score = cost;
                    best = q;
                    if (angle == 0 && Vector2.Distance(q, p + dir * step) < .0001f)
                        break;
                }
            }

            if (best == p)
                return false;
            if (e.awareness != Awareness.Chase)
                e.facing = (best - p).normalized;
            e.go.transform.position = best;
            return true;
        }

        // 根据敌人类型与当前阶段选择攻击方式。
        void Fire(EnemyActor e)
        {
            projectileArt = e.style == 4 ? "needle" : e.style == 1 || e.style == 2 ? "ice" : e.style == 5 ? "star" : "orb";
            Vector2 p = e.go.transform.position;
            Vector2 aim = ((Vector2)GameRoot.I.Player.transform.position - p).normalized;
            float a = Mathf.Atan2(aim.y, aim.x);
            float speed = 2.4f + stage * .3f + e.phase * .35f;
            if (e.summoned)
            {
                Shot(e, p, aim, 5);
                return;
            }

            if (e.style == 0)
                Fan(p, a, 3, .15f, speed, Color.magenta);
            if (e.style == 1)
                Fan(p, a, 7, .17f, speed, Color.cyan);
            if (e.Boss)
                FireBoss(e, p);
        // 首领弹幕在 BossPatterns.cs 的 FireBoss 分支生成。
        }

        public static string SpellName(EnemyActor e)
        {
            string[] names = e.style == 2 ? new[]{"冰符 · 冰瀑", "冻符 · 完美冻结", "雪符 · 钻石暴风", "冰华 · 六瓣极光"} : e.style == 3 ? new[]{"华符 · 芳华绚烂", "彩符 · 彩雨", "华符 · 彩光莲华掌", "虹华 · 龙游七曜"} : e.style == 4 ? new[]{"幻符 · 杀人玩偶", "幻世 · The World", "女仆秘技 · 杀人木偶", "时符 · 银色万华镜"} : new[]{"红符 · 红色不夜城", "神枪 · 冈格尼尔", "红色幻想乡", "夜符 · 蔷薇星冠", "命运 · 绯红永夜"};
            return e.name + "  " + e.phase + "/" + e.PhaseCount + "  " + names[Mathf.Clamp(e.phase - 1, 0, names.Length - 1)];
        }

        // 达到血量阈值时开始首领阶段转换。
        void AdvanceBossPhase(EnemyActor e)
        {
            ClearBossSkills();
            e.phase++;
            e.volley = 0;
            e.skillIndex = 0;
            freezeEnd = 0;
            e.phaseStart = clock;
            e.transitionUntil = clock + 2;
            e.state = EnemyState.Transition;
            e.next = e.transitionUntil + .6f;
            ClearHostile();
            GameplayVfx.Burst(e.go.transform.position, e.style == 2 ? Color.cyan : e.style == 3 ? Color.green : e.style == 4 ? Color.white : Color.red, 64, 1.4f, 5);
            GameRoot.I.Items.Notify(SpellName(e) + " · 阶段切换，锁血2秒");
        }

        void Fan(Vector2 p, float a, int count, float spread, float speed, Color c)
        {
            for (int i = 0; i < count; i++)
            {
                float q = a + (i - (count - 1) * .5f) * spread;
                Emit(p, new Vector2(Mathf.Cos(q), Mathf.Sin(q)) * speed, false, 1, c, .14f);
            }
        }

        void Ring(Vector2 p, int count, float a, float speed, Color c)
        {
            for (int i = 0; i < count; i++)
            {
                float q = a + i * 6.28318f / count;
                Emit(p, new Vector2(Mathf.Cos(q), Mathf.Sin(q)) * speed, false, 1, c, .14f);
            }
        }

        // 申请弹体并初始化运动、阵营和显示信息。
        // 发射方和敌方共用同一个弹体池。friendly 决定弹体的目标是敌人还是玩家。
        // 所有射击最终都经过这里。弹体从池里取出或新建，每次都写入本次飞行参数。
        public void Emit(Vector2 p, Vector2 v, bool friendly, float damage, Color color, float radius)
        {
            if (bullets.Count >= 600)
                return;
            Bullet b;
            if (pool.Count > 0)
                b = pool.Pop();
            else
                b = new Bullet{go = PixelArt.Sprite("弹幕", p, Vector2.one, Color.white, transform, true, 40)};
            b.go.SetActive(true);
            var world = GameRoot.I.World;
            b.go.transform.position = world.UsesLakeModels ? world.LakePoint(p, .63f) : (Vector3)p;
            var sr = b.go.GetComponent<SpriteRenderer>();
            sr.sprite = WorldArt.Get(friendly ? "ofuda" : projectileArt) ?? PixelArt.Orb;
            float extent = Mathf.Max(sr.sprite.bounds.size.x, sr.sprite.bounds.size.y);
            b.go.transform.localScale = Vector3.one * (radius * 2 * 1.125f / extent);
            b.go.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg);
            sr.color = Color.Lerp(Color.white, color, friendly ? .18f : .72f);
            b.owner = null;
            b.frozen = false;
            b.homingUntil = b.releaseAt = 0;
            b.velocity = v;
            b.friendly = friendly;
            b.damage = damage;
            b.radius = (friendly ? radius : radius * .8f) * .75f;
            b.expires = clock + 8;
            bullets.Add(b);
        }

        // 处理伤害、首领阶段阈值和敌人击败后的流程。
        public void Damage(EnemyActor e, float amount)
        {
            if (e.state == EnemyState.Dead || (e.Boss && (!GameRoot.I.World.BossReady || e.state == EnemyState.Transition)))
                return;
            if (amount <= 0)
                return;
            GameplayVfx.Burst(e.go.transform.position, e.Boss ? Color.yellow : Color.magenta, 5, .18f, 2);
            if (e.Boss && e.phase < e.PhaseCount)
            {
                float floor = e.maxHp * (e.PhaseCount - e.phase) / e.PhaseCount;
                if (e.hp - amount <= floor)
                {
                    e.hp = floor;
                    AdvanceBossPhase(e);
                    // 伤害跨过阶段阈值时，先把生命设到阈值，切阶段并结束此次伤害处理。
                    return;
                }
            }

            e.hp = Mathf.Max(0, e.hp - amount);
            if (e.hp > 0)
            {
                if (e.awareness != Awareness.Chase)
                    Alert(e);
                return;
            }

            GameplayVfx.Burst(e.go.transform.position, e.Boss ? Color.red : Color.magenta, e.Boss ? 48 : 20, e.Boss ? 1.1f : .6f, e.Boss ? 5 : 3);
            if (e.summoned)
            {
                ReleaseBat(e);
                return;
            }

            e.state = EnemyState.Dead;
            e.go.SetActive(false);
            if (e.Boss)
                ClearBossSkills();
            var g = GameRoot.I;
            g.Save.money += e.Boss ? 180 + stage * 60 : 8 + stage * 3;
            g.Items.Notify("香火钱 +" + (e.Boss ? 180 + stage * 60 : 8 + stage * 3));
            g.Persist();
            GameAudio.Instance.Tone(200, .15f);
            if (g.World.SelectedMap && !e.Boss)
                return;
            if (!Enemies.Exists(x => !x.summoned && x.encounter == e.encounter && x.state != EnemyState.Dead))
            {
                g.Save.cleared[stage * 4 + e.encounter] = true;
                g.World.EncounterCleared(e.encounter);
                // 同一遭遇内非召唤敌人均已击败，交给地图推进剧情。
                g.Persist();
                Signals.EndBattle(true);
            }
        }

        public void Seal()
        {
            sealRemaining = 5;
        }

        public void Spell()
        {
            GameplayVfx.Burst(GameRoot.I.Player.transform.position, Color.white, 48, .8f, 7);
            ClearHostile();
            var g = GameRoot.I;
            foreach (var e in Enemies.ToArray())
                if (e.state != EnemyState.Dead && Vector2.Distance(e.go.transform.position, g.Player.transform.position) <= 10 && g.World.HasLineOfSight(g.Player.transform.position, e.go.transform.position))
                    Damage(e, 35);
            g.Shake();
        }

        // 回收弹体对象供下次发射复用。
        // 回收时关闭弹体对象并放回池中，供下一次发射复用。
        void Recycle(int i)
        {
            var b = bullets[i];
            b.go.SetActive(false);
            // 先隐藏弹体，后续放回对象池并从活跃列表移除，以供复用。
            b.owner = null;
            pool.Push(b);
            bullets.RemoveAt(i);
        }

        public void ClearHostile()
        {
            InterruptSkills();
            for (int i = bullets.Count - 1; i >= 0; i--)
                if (!bullets[i].friendly)
                    Recycle(i);
        }

        // 回收战斗对象并清除运行记录。
        public void Clear()
        {
            ClearBossSkills();
            for (int i = bullets.Count - 1; i >= 0; i--)
                Recycle(i);
            Enemies.Clear();
            Warning = "";
            freezeEnd = sealEnd = sealRemaining = 0;
        }
    }
}
