// 启动并连接各运行模块，统一管理游戏流程、对话、镜头和保存时机。
using System;
using UnityEngine;
using Cinemachine;

namespace Suixingtan
{
    public class GameRoot : MonoBehaviour
    {
        public static GameRoot I { get; private set; }

        public SaveData Save = new SaveData();
        public Flow Mode = Flow.Menu;
        public PlayerActor Player;
        public BattleDirector Battle;
        public ExploreWorld World;
        public ShopInventory Items;
        public bool InventoryOpen, ShopOpen;
        public bool ItemOpen => InventoryOpen || ShopOpen;
        public bool SuppressAutoSave;
        public bool Paused, UpgradeOpen, DialogueOpen, MapOpen;
        public string Speaker, Dialogue;
        public bool Won;
        Action dialogueComplete;
        string[] dialogueLines;
        int dialogueIndex;
        bool arenaCamera;
        Rect arenaBounds;
        public int Encounter;
        Vector2 returnPoint;
        float introEnd;
        CinemachineVirtualCamera exploreCam, battleCam;
        CinemachineImpulseSource impulse;
        Transform cameraTarget;
        public string[] Titles = {"第一关 · 雾之湖", "第二关 · 红魔馆正门", "第三关 · 长廊与血月露台"};
        public string[] Tutorials = {"WASD 移动，沿主路前往友善妖精身边", "靠近友善角色，按 E 交谈；Enter 继续对白", "战斗中移动鼠标瞄准，按住左键射击", "按 空格 冲刺穿越弹幕", "按住右键使用护盾，留意灵力", "按 Tab 打开背包，选择符卡使用", "引导完成 · Esc 可随时查看帮助"};
        // 场景加载完成后补建全局入口，允许从不同场景进入运行模式。
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        // 启动：AfterSceneLoad 指定 Unity 在首个场景加载后调用 Bootstrap。构建的首场景是游戏启动。
        static void Bootstrap()
        {
            if (!FindObjectOfType<GameRoot>())
                new GameObject("东方碎星谭").AddComponent<GameRoot>();
        // 当前场景找不到 GameRoot 时，才创建并挂载入口组件。
        }

        // 建立跨场景单例，创建玩家和各业务组件，并初始化 Cinemachine 镜头。
        // Unity 在组件创建时调用 Awake。这里先建立全局入口，再创建依赖它的组件。
        void Awake()
        {
            if (I)   // I是gameroot组件
            {
                Destroy(gameObject);
                // Awake 发现全局实例已存在，就销毁重复对象并返回。
                return;
            }

            I = this;
            DontDestroyOnLoad(gameObject);
            // 将入口及其子对象保留到后续场景。
            gameObject.AddComponent<GameAudio>();
            Battle = gameObject.AddComponent<BattleDirector>();
            World = gameObject.AddComponent<ExploreWorld>();
            gameObject.AddComponent<GameHud>();
            Items = gameObject.AddComponent<ShopInventory>();
            var pg = new GameObject("博丽灵梦");
            pg.transform.SetParent(transform);
            Player = pg.AddComponent<PlayerActor>();
            // 玩家对象此时仍激活，添加组件会立即触发 PlayerActor.Awake。
            Player.gameObject.SetActive(false);
            // 初始化后先隐藏玩家，等 StartGame 再激活。
            var cam = Camera.main;
            if (!cam)
            {
                cam = new GameObject("Main Camera").AddComponent<Camera>();
                cam.tag = "MainCamera";
                cam.gameObject.AddComponent<AudioListener>();
            }

            cam.orthographic = true;
            cam.transform.position = new Vector3(0, 0, -10);
            cam.backgroundColor = new Color(.025f, .035f, .08f);
            // 【镜头接受虚拟相机设置】主相机负责实际渲染。CinemachineBrain 把优先级最高的虚拟相机的取景设置应用到主相机。
            cam.gameObject.AddComponent<CinemachineBrain>();
            cameraTarget = new GameObject("镜头弱引导目标").transform;
            cameraTarget.SetParent(transform);
            exploreCam = NewCamera("探索镜头", 6.5f, 10);
            exploreCam.Follow = cameraTarget;
            var body = exploreCam.AddCinemachineComponent<CinemachineFramingTransposer>();
            body.m_XDamping = .4f;
            body.m_YDamping = .4f;
            battleCam = NewCamera("战斗镜头", 5.5f, 0);
            battleCam.transform.position = new Vector3(0, 0, -10);
            impulse = gameObject.AddComponent<CinemachineImpulseSource>();
            exploreCam.gameObject.AddComponent<CinemachineImpulseListener>();
            battleCam.gameObject.AddComponent<CinemachineImpulseListener>();
            GameAudio.Instance.PlayMenuMusic();
        }
/* Scene（场景根）
│
├── Main Camera                         ← Camera.main
│   ├── Transform
│   ├── Camera          (orthographic, size 默认, 位置 0,0,-10, 背景深蓝)
│   ├── AudioListener
│   └── CinemachineBrain                ← 把最高优先级虚拟相机的取景应用到主相机
│
└── 东方碎星谭                          ← GameObject，DontDestroyOnLoad 保护，跨场景保留
    ├── Transform
    │
    ├── [组件层]
    │   ├── GameRoot        (this)      ← 单例，I 指向它
    │   ├── GameAudio
    │   ├── BattleDirector
    │   ├── ExploreWorld
    │   ├── GameHud
    │   ├── ShopInventory
    │   └── CinemachineImpulseSource     ← 震屏用
    │
    └── [子物体层]
        ├── 博丽灵梦                     ← pg，先隐藏(SetActive false)
        │   ├── Transform
        │   └── PlayerActor
        │
        ├── 镜头弱引导目标               ← cameraTarget
        │   └── Transform
        │
        ├── 探索镜头                     ← exploreCam (VirtualCamera, Priority=10)
        │   ├── Transform
        │   ├── CinemachineVirtualCamera
        │   │     ├── Lens.OrthographicSize = 6.5
        │   │     ├── Follow = 镜头弱引导目标
        │   │     └── CinemachineFramingTransposer (XDamping=.4, YDamping=.4)
        │   └── CinemachineImpulseListener
        │
        └── 战斗镜头                     ← battleCam (VirtualCamera, Priority=0)
            ├── Transform (0,0,-10)
            ├── CinemachineVirtualCamera
            │     └── Lens.OrthographicSize = 5.5
            └── CinemachineImpulseListener   */

        CinemachineVirtualCamera NewCamera(string name, float size, int priority)
        {
            var c = new GameObject(name).AddComponent<CinemachineVirtualCamera>();
            c.transform.SetParent(transform);
            c.m_Lens.OrthographicSize = size;
            c.Priority = priority;
            return c;
        }
        /*
Update()        → 角色移动、输入、战斗逻辑
LateUpdate()    → 镜头、跟随物体
渲染
        */
        // 在角色移动完成后更新镜头，并按地图边界限制可见范围。
        void LateUpdate()
        {
              //空引用保护
            if (!cameraTarget || !Player)
                return;
                
              //竞技场镜头模式
            if (arenaCamera)
            {
                cameraTarget.position = arenaBounds.center;
                return;
            }

            var bounds = World.Bounds;//取地图边界
            bool roof = World.SelectedName == "roof" && Mode == Flow.Explore; // 判断是否在天台
            if (roof)
                bounds.yMax += 20;
            // 首领战开场镜头
            bool roofIntro = roof && World.ArenaLocked && DialogueOpen;
            if (roof && World.ArenaLocked)
                exploreCam.m_Lens.OrthographicSize = roofIntro ? 23f : 9.5f;
                
            //计算半个镜头的宽高
            float viewSize = exploreCam.m_Lens.OrthographicSize;
            float hx = Mathf.Min(bounds.width / 2, viewSize * Camera.main.aspect), hy = Mathf.Min(bounds.height / 2, viewSize);
            // 镜头跟随一个独立的目标点。加上轻微的瞄准偏移后，再预留半个镜头的宽高，减少地图边缘露出空白。
            //计算镜头目标
            Vector2 target = Player.transform.position;
            if (Mode == Flow.Explore)
                target += Player.Aim * .5f;
            if (roofIntro)
                target = new Vector2(0, 25f);
                
            // 夹取到地图边界
            cameraTarget.position = new Vector3(Mathf.Clamp(target.x, bounds.xMin + hx, bounds.xMax - hx), Mathf.Clamp(target.y, bounds.yMin + hy, bounds.yMax - hy), 0);
        // LateUpdate 在 Update 之后执行，这里用玩家更新后的位置计算镜头目标，并夹在地图边界内。
        }

        // 集中处理回车推进对白和 Esc 关闭界面或暂停的优先顺序。
        void Update()
        {
            if (DialogueOpen && Input.GetKeyDown(KeyCode.Return))
                ContinueDialogue();
            if (Input.GetKeyDown(KeyCode.Escape) && Mode != Flow.Menu && Mode != Flow.Ending)
            {
                if (ItemOpen)
                {
                    InventoryOpen = ShopOpen = false;
                    Time.timeScale = 1;
                }
                else if (MapOpen)
                    MapOpen = false;
                else if (DialogueOpen)
                    ContinueDialogue();
                else if (UpgradeOpen)
                    UpgradeOpen = false;
                else
                    Paused = !Paused;
                Time.timeScale = Paused ? 0 : 1;
            // 暂停令 Time.deltaTime 为零。Update 仍会执行，因此 Esc 可以恢复游戏。
            }
        }

        // 从新档或读档进入探索，重建地图并将玩家放到安全位置。
        public void StartGame(bool load)
        {
            StartGame(load ? SaveStore.Read() : new SaveData(), load);
        }

#if UNITY_EDITOR
        public void StartMapPreview(int stage, int region)
        {
            StartGame(new SaveData { stage = stage, region = region }, false);
        }
#endif
        // 新游戏、读档和地图预览共用这里的初始化顺序。先设置存档和角色状态，再根据存档建图。
        void StartGame(SaveData save, bool load)
        {
            InventoryOpen = ShopOpen = false;
            Time.timeScale = 1;
            World.CancelTransitions();
            Time.timeScale = 1;
            Paused = false;
            MapOpen = false;
            UpgradeOpen = false;
            DialogueOpen = false;
            dialogueComplete = null;
            Save = save;
            Mode = Flow.Explore;
            Player.gameObject.SetActive(true);
            Player.ResetVitals();
            // StartGame 显式恢复玩家数值，重新激活对象不会再次执行 Awake。
            World.Build(Save.stage);
            Player.transform.position = load ? World.SafeSpawn(new Vector2(Save.x, Save.y)) : World.Entry;
            // 继续游戏用 SafeSpawn 修正存档位置，新游戏使用地图入口。
            Save.x = Player.transform.position.x;
            Save.y = Player.transform.position.y;
            ReleaseArena();
        }

        // 将地图触发的遭遇交给战斗系统，同时检查首领场地是否就绪。
        public void EnterEncounter(int id)
        {
            if (World.ArenaLocked && !World.BossReady)
                return;
            Encounter = id;
            Battle.AlertEncounter(id);
        // 场地就绪后按遭遇编号让对应敌人进入警戒。
        }

        // 两套虚拟相机提供取景参数。挂在 Main Camera 上的 CinemachineBrain 选用优先级更高的镜头。
        void CameraMode(bool battle)
        {
            exploreCam.Priority = battle ? 0 : 20;
            battleCam.Priority = battle ? 20 : 0;
        // 切换两个虚拟镜头的优先级，Cinemachine 选择优先级较高的视角。
        }

        // 记录胜利并存档，通过事件通知界面等订阅者。
        public void Victory()
        {
            Won = true;
            Persist();
            Signals.EndBattle(true);
        }

        // 中断地图过渡、清理敌方弹幕并切入失败结算。
        public void Defeat()
        {
            World.CancelTransitions();
            Won = false;
            Mode = Flow.Result;
            Battle.ClearHostile();
            Signals.EndBattle(false);
        // 切到 Result 并清理敌弹后，广播失败结果。
        }

        public void ReturnExplore()
        {
            Mode = Flow.Explore;
            CameraMode(false);
            GameAudio.Instance.PlayStageMusic(Save.stage);
        }

        // 按存档和剧情检查点重建当前关卡，并恢复角色资源。
        public void Retry()
        {
            InventoryOpen = ShopOpen = false;
            Time.timeScale = 1;
            World.CancelTransitions();
            Mode = Flow.Explore;
            DialogueOpen = false;
            dialogueComplete = null;
            MapOpen = false;
            UpgradeOpen = false;
            bool boss = Save.storyStep == 4;
            Vector2 spawn = boss ? new Vector2(Save.checkpointX, Save.checkpointY) : new Vector2(Save.x, Save.y);
            // 重试时，首领阶段使用剧情检查点，其他情况使用存档位置。
            World.Build(Save.stage);
            Player.transform.position = World.SafeSpawn(spawn);
            Player.ResetVitals();
            ReleaseArena();
        }

        // 重置下一关的区域和剧情坐标，建图后保存并播放开场对白。
        public void NextStage()
        {
            if (Save.stage == 2)
                return;
            Save.stage++;
            // 换关时先递增关卡编号，随后清零区域和剧情进度再建图。
            Save.region = 0;
            Save.storyStep = Save.checkpointStep = 0;
            Save.bossIntroSeen = false;
            Save.x = Save.checkpointX = -51;
            Save.y = Save.checkpointY = 0;
            World.Build(Save.stage);
            Player.transform.position = World.Entry;
            Player.ResetVitals();
            ReleaseArena();
            Persist();
            Say("博丽灵梦", Save.stage == 1 ? "红魔馆就在前方。先沿林道向庭园前进。" : "先穿过长廊，再去楼上找红雾的主人。");
        }

        public void FinishEnding()
        {
            DialogueOpen = false;
            Mode = Flow.Ending;
            // 进入结局流程，GameHud 据此显示结局面板。
            World.Clear();
            Player.gameObject.SetActive(false);
            GameAudio.Instance.PlayMenuMusic();
        }

        // 按当前地图调整镜头大小，并切换到首领音乐。
        public void FocusArena(Rect bounds)
        {
            arenaCamera = false;
            exploreCam.m_Lens.OrthographicSize = World.SelectedName == "roof" ? 9.5f : 6.5f;
            CameraMode(false);
            GameAudio.Instance.PlayBossMusic(Save.stage, World.IsRoof);
        }

        public void ReleaseArena()
        {
            arenaCamera = false;
            exploreCam.m_Lens.OrthographicSize = 6.5f;
            CameraMode(false);
            GameAudio.Instance.PlayStageMusic(Save.stage);
        }

        // 结束当前旅程的运行状态，清理地图和战斗对象后回到标题界面。
        public void Menu()
        {
            InventoryOpen = ShopOpen = false;
            Time.timeScale = 1;
            World.CancelTransitions();
            dialogueComplete = null;
            dialogueLines = null;
            if (Mode == Flow.Explore)
                Persist();
            Battle.Clear();
            World.Clear();
            Player.gameObject.SetActive(false);
            Mode = Flow.Menu;
            DialogueOpen = false;
            Paused = false;
            UpgradeOpen = false;
            Time.timeScale = 1;
            GameAudio.Instance.PlayMenuMusic();
        }

        public void Say(string speaker, string text)
        {
            SaySequence(speaker, new[]{text}, null);
        }

        // 初始化对白序列，并保存播完后触发的回调。
        public void SaySequence(string speaker, string[] lines, Action complete = null)
        {
            Speaker = speaker;
            dialogueLines = lines;
            dialogueIndex = 0;
            Dialogue = lines[0];
            dialogueComplete = complete;
            DialogueOpen = true;
        }

        // 推进对白；最后一句结束时清空状态后再调用后续剧情。
        public void ContinueDialogue()
        {
            if (!DialogueOpen)
                return;
            if (dialogueLines != null && ++dialogueIndex < dialogueLines.Length)
            {
                Dialogue = dialogueLines[dialogueIndex];
                return;
            }

            DialogueOpen = false;
            dialogueLines = null;
            var complete = dialogueComplete;
            dialogueComplete = null;
            complete?.Invoke();
        // 最后一句对白结束且状态清理完毕后，执行开战或推进剧情等回调。
        }

        // 锁定首领场地期间保存检查点坐标，普通探索则保存当前位置。
        public void Persist()
        {
            if (Mode == Flow.Explore)
            {
                if (World.ArenaLocked)
                {
                    Save.x = Save.checkpointX;
                    Save.y = Save.checkpointY;
                // 场地锁定期间保存检查点，读档恢复到战前位置。
                }
                else
                {
                    Save.x = Player.transform.position.x;
                    Save.y = Player.transform.position.y;
                // 普通探索保存玩家当前位置。
                }
            }

            SaveStore.Write(Save);
        }

        public void AdvanceTutorial(int step)
        {
            if (Save.tutorial == step)
                Save.tutorial = Mathf.Min(6, step + 1);
        }

        public void Shake()
        {
            if (PlayerPrefs.GetInt("sxt.shake", 1) == 1)
                impulse.GenerateImpulse(Vector3.right * .18f);
        }

        void OnApplicationQuit()
        {
            if (!SuppressAutoSave && Mode == Flow.Explore)
                Persist();
            Time.timeScale = 1;
        }
    }
}
