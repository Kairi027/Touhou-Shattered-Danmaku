// 读取玩家输入，维护角色生命、灵力、移动、射击、冲刺和护盾状态。
using UnityEngine;

namespace Suixingtan
{
    public class PlayerActor : MonoBehaviour
    {
        public int HP { get; private set; }

        public int MaxHP => 5 + GameRoot.I.Save.healthLevel;
        public float MaxSpirit => 100 + GameRoot.I.Save.spiritLevel * 20;
        public float EmpoweredUntil;
        public bool Empowered => Time.time < EmpoweredUntil;

        public float Spirit { get; private set; } = 100;
        public float DashCharge => Mathf.Clamp01((Time.time - dashReady + 1.1f) / 1.1f);
        public bool Shield { get; private set; }

        public bool Dead => HP <= 0;
        public Vector2 Aim { get; private set; } = Vector2.up;
        float invincible, dashEnd, dashReady, nextShot, spellEnd, hurtEnd, footstep;
        Vector2 dashDirection;
        SpriteRenderer renderer2d;
        Animator animator;
        CharacterArt characterArt;
        
        //`PlayerActor` 也在自己的 Awake() 里做首次初始化
        public void Awake()
        {
            renderer2d = gameObject.AddComponent<SpriteRenderer>();
            // Awake 创建角色的显示组件，生命与资源则由 ResetVitals 恢复。
            renderer2d.sprite = PixelArt.Hero;
            renderer2d.sortingOrder = 30; //（渲染层级，数字大更靠前）
            characterArt = gameObject.AddComponent<CharacterArt>();
            characterArt.Configure("reimu");
            animator = gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = Resources.Load<RuntimeAnimatorController>("灵梦动画控制器");
            ResetVitals();
        }
        
        /*
  【执行前】                        【执行后】
博丽灵梦                          博丽灵梦
├── Transform                     ├── Transform
└── PlayerActor                   ├── PlayerActor
                                  ├── SpriteRenderer  (sprite=Hero, order=30)//显示
                                  ├── CharacterArt    (reimu)
                                  └── Animator        (灵梦动画控制器)
        */

        // 根据当前成长状态恢复玩家的战斗资源。
        public void ResetVitals()
        {
            HP = MaxHP;
            Spirit = MaxSpirit;
            EmpoweredUntil = 0;
            invincible = 0; 
            Shield = false;
            Signals.Refresh(); //广播刷新信号
        }

        // 在一帧内处理移动和战斗输入，并将移动交给地图碰撞逻辑。
        void Update()
        {
            var g = GameRoot.I;
            
            //设置贴图的显示顺序
            renderer2d.sortingOrder = g.Mode == Flow.Explore ? 1000 - Mathf.RoundToInt(transform.position.y * 10) : 30;
            
            //判断能不能操作
            bool active = (g.Mode == Flow.Explore || g.Mode == Flow.Battle) && !g.Paused && !g.DialogueOpen && !g.UpgradeOpen && !g.ItemOpen && !g.Battle.TimeStopped && !g.MapOpen && !g.World.Transitioning;
            
            // 暂停、对白、背包、地图、停时或切区都会让 active 为 false，后续直接跳过玩家操作。
            if (!active || Dead)
            {
                Shield = false;
                Animate(Dead ? 7 : 0, Vector2.zero);
                return;
            }

            // 冲刺、射击等用可再次触发的时间记录冷却，这样持续时间不依赖每秒帧数。
            //它依次算出 当前时间、移动方向、瞄准方向、是否举盾，以及这一帧结束时还剩多少灵力。
            float now = Time.time;
            
            //读取移动方向
            Vector2 move = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")).normalized;
            
            //把鼠标位置换算到地图上(瞄准方向)
            var camera = Camera.main;
            Vector2 mouse = g.World.UsesLakeModels ? LakeOrbitCamera.AimAt(camera, g.World, Input.mousePosition, transform.position) : (Vector2)camera.ScreenToWorldPoint(Input.mousePosition);
            if (g.World.UsesLakeModels)
                move = LakeOrbitCamera.MapMovement(camera, move);
            Aim = (mouse - (Vector2)transform.position).normalized;
            
            //判断能不能举盾
            bool fighting = g.Mode == Flow.Explore || g.Mode == Flow.Battle;
            Shield = fighting && Input.GetMouseButton(1) && Spirit > 1 && now > dashEnd;
            
            //扣除或恢复这一帧的灵力
            Spirit = Mathf.Clamp(Spirit + Time.deltaTime * (Shield ? -35 : 18), 0, MaxSpirit);
            
            // 冲刺需要移动方向，并受独立的冷却时间限制。
            if (Input.GetKeyDown(KeyCode.Space) && now >= dashReady && move.sqrMagnitude > 0)
            {
                dashDirection = move;
                dashEnd = now + .18f;
                dashReady = now + 1.1f;
                invincible = Mathf.Max(invincible, dashEnd);
                GameAudio.Instance.Tone(520);
                g.AdvanceTutorial(3);//把编号 3 传给教程系统，表示玩家做出了冲刺操作，由教程系统判断是否推进提示
            }

            bool dash = now < dashEnd;
            var delta = (dash ? dashDirection * 14 : move * (Shield ? 2.3f : 4.8f)) * Time.deltaTime;
            Vector2 p = (Vector2)transform.position + delta;
            p = g.World.ResolveMove(transform.position, p);
            transform.position = p;
            // 先用 ResolveMove 修正目标点，再由 transform.position = p 写回可到达的位置。
            // 移动完成后按落脚点判断是否触发坠落。
            if (g.World.FatalGround(p))
            {
                Fall();
                return;
            }

            if (move.sqrMagnitude > 0 && now > footstep)
            {
                footstep = now + .3f;
                GameAudio.Instance.Tone(110, .025f);
            }

            bool shooting = fighting && Input.GetMouseButton(0) && !Shield && !dash;
            // 左键按住、未举盾且未冲刺才允许请求开火，下一处再判断射击冷却。
            if (shooting && now > nextShot)
            {
                nextShot = now + Mathf.Max(.055f, .13f / (1 + g.Save.waterLevel * .16f)) / (Empowered ? 1.5f : 1);
                int lanes = g.Save.waterLevel > 0 ? 3 : 1;
                for (int lane = 0; lane < lanes; lane++)
                {
                    float offset = lanes == 1 ? 0 : (lane - 1) * 12;
                    Vector2 dir = Quaternion.Euler(0, 0, offset) * Aim;
                    g.Battle.Emit(p, dir * 13, true, Empowered ? 4 : 2, Color.white, .16f);
                }

                GameplayVfx.Burst(p + Aim * .45f, new Color(1, .8f, .4f), 3, .13f, 2);
                GameAudio.Instance.Tone(880, .035f);
                g.AdvanceTutorial(2);
            }

            if (Shield)
                g.AdvanceTutorial(4);
            if (move.sqrMagnitude > 0)
                g.AdvanceTutorial(0);
            // 这里的数字与灵梦动画控制器的 State 参数对应。条件由左到右决定多个动作同时发生时的优先级。
            // | 检查顺序 | 条件 | 选中的动画状态 |
            // |---|---|---|
            // | 1 | `now < spellEnd`，符卡动作还没结束 | `5` 符卡 |
            // | 2 | `now < hurtEnd`，受击动作还没结束 | `6` 受击 |
            // | 3 | `dash`，正在冲刺 | `2` 冲刺 |
            // | 4 | `Shield`，正在举盾 | `3` 防御 |
            // | 5 | `shooting`，正在请求射击 | `4` 普通攻击 |
            // | 6 | `move.sqrMagnitude > 0`，有移动输入 | `1` 移动 |
            // | 7 | 前面都不成立 | `0` 待机 |
            int state = now < spellEnd ? 5 : now < hurtEnd ? 6 : dash ? 2 : Shield ? 3 : shooting ? 4 : move.sqrMagnitude > 0 ? 1 : 0;
            Animate(state, move);
            renderer2d.color = now < invincible && Mathf.Sin(now * 32) > 0 ? new Color(1, 1, 1, .4f) : Color.white;
            Signals.Refresh();
        }

        // CharacterArt 负责逐帧换贴图，Animator 的 State 参数对应动画控制器中的待机、移动、冲刺等状态。
        // CharacterArt 切换角色贴图，Animator 接收动作状态。这两个步骤共同决定角色的显示效果。
        void Animate(int state, Vector2 move)
        {
            if (characterArt)
            {
                bool moving = state != 7 && move.sqrMagnitude > .01f;
                bool aiming = state == 3 || state == 4 || state == 5;
                bool lake = GameRoot.I.World.UsesLakeModels;
                Vector2 direction = aiming && (!lake || !moving) ? Aim : move;
                characterArt.Pose(direction, moving);
            }

            if (animator && animator.runtimeAnimatorController)
            {
                animator.SetInteger("State", state);
                animator.SetFloat("MoveX", move.x);
                animator.SetFloat("MoveY", move.y);
            }

            if (state == 1)
                transform.localScale = new Vector3(1, 1 + Mathf.Sin(Time.time * 14) * .035f, 1);
            else
                transform.localScale = Vector3.one;
        }

        public void Fall()
        {
            if (Dead)
                return;
            HP = 0;
            GameplayVfx.Burst(transform.position, Color.white, 24, .7f, 3);
            Signals.Refresh();
            GameRoot.I.Defeat();
        }

        public void Heal(int amount)
        {
            HP = Mathf.Min(MaxHP, HP + amount);
            Signals.Refresh();
        }

        public void Protect(float seconds)
        {
            invincible = Time.time + seconds;
            spellEnd = Time.time + .8f;
        }

        public void RefillSpirit()
        {
            Spirit = MaxSpirit;
        }

        // 按角色状态结算受击，并将失败结果交给全局流程。
        public void Hit()
        {
            if (Dead || Time.time < invincible)
                // | Time.time < invincible)|角色死亡或尚在无敌期，下一行直接返回，跳过这次受击。
                return;
            if (Shield && Spirit >= 18)
            {
                GameplayVfx.Burst(transform.position, Color.cyan, 12, .25f, 3);
                Spirit -= 18;
                invincible = Time.time + .12f;
                GameAudio.Instance.Tone(360);
                return;
            }

            HP--;
            GameplayVfx.Burst(transform.position, Color.red, Dead ? 36 : 16, Dead ? .9f : .4f, Dead ? 5 : 3);
            hurtEnd = Time.time + .22f;
            invincible = Time.time + 1;
            GameRoot.I.Shake();
            GameAudio.Instance.Tone(140, .16f);
            Signals.Refresh();
            if (Dead)
                GameRoot.I.Defeat();
        // 受击导致生命耗尽后，由 GameRoot 进入失败结算。
        }
    }
}
