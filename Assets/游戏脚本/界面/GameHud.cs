// 作为游戏 UI 的组装入口，创建 HUD 和各种弹窗，并用运行数据刷新显示。
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Suixingtan.HudUi;

namespace Suixingtan
{
    public class GameHud : MonoBehaviour
    {
        GameRoot game;
        Font font;
        RectTransform canvas, frame, gameplay, region, bossCard, enemyLayer, modal;
        RectTransform intro, dialogue, result, rest, pause, help, ending;
        Text wallet, location, objective, tutorial, prompt, bossTitle, introTitle, speaker, speech;
        Text resultTitle, resultBody, resultAction, restStatus, upgradeLabel;
        Button upgrade;
        HudMeter life, spirit, dash, bossMeter;
        Image dim, fade;
        readonly List<Image> phaseLines = new List<Image>();
        readonly List<HudMeter> enemyMeters = new List<HudMeter>();
        TitleScreen title;
        MapHud map;
        InventoryHud inventory;
        
        // 组装各界面并接入运行状态的刷新入口,初始化游戏界面
        void Start()
        {
            game = GameRoot.I; //HUD 找到已经创建好的 GameRoot 组件，并把它存到自己的 game 字段里。
            // Start 在首次逐帧更新前取得全局入口，后面的代码创建界面控件。
            font = Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei", "SimHei", "Arial"}, 24);
            canvas = Node(transform, "东方碎星谭 · UGUI");
            // 【界面点击如何交给按钮】这个 Canvas 随主相机渲染，界面仍以屏幕为参考。GraphicRaycaster 和 EventSystem 负责把点击交给按钮。
            var screen = canvas.gameObject.AddComponent<Canvas>();
            screen.renderMode = RenderMode.ScreenSpaceCamera;
            screen.worldCamera = Camera.main;
            screen.planeDistance = 1f;
            // 让 HUD 保持在地图和角色的精灵上方。
            screen.sortingOrder = short.MaxValue;
            var scaler = canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            canvas.gameObject.AddComponent<GraphicRaycaster>();
            if (!FindObjectOfType<EventSystem>())
            {
                var events = new GameObject("界面事件", typeof(EventSystem), typeof(StandaloneInputModule));
                events.transform.SetParent(transform, false);
            }

            title = new TitleScreen(canvas, font, game);
            enemyLayer = Node(canvas, "场上敌人血条");
            Stretch(enemyLayer);
            frame = Node(canvas, "游戏界面");
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(.5f, .5f);
            frame.sizeDelta = new Vector2(1920, 1080);
            BuildGameplay();
            dim = Block(canvas, "弹窗遮罩", 0, 0, 0, 0, new Color(0, 0, 0, .62f), true);
            Stretch(dim.rectTransform);
            modal = Node(canvas, "弹窗内容");
            modal.anchorMin = modal.anchorMax = modal.pivot = new Vector2(.5f, .5f);
            modal.sizeDelta = frame.sizeDelta;
            BuildPanels();
            inventory = new InventoryHud(modal, frame, font, game);
            fade = Block(canvas, "场景过渡", 0, 0, 0, 0, Color.clear, true);
            Stretch(fade.rectTransform);
            
            
            // 东方碎星谭（挂着 GameHud 脚本）
            // ├─ 界面事件（场景里没有 EventSystem 时才创建）
            // └─ 东方碎星谭 · UGUI（Canvas，整个界面的根）
            // ├─ 标题界面
            // ├─ 场上敌人血条
            // ├─ 游戏界面（玩家血条、灵力等）
            // ├─ 弹窗遮罩（全屏半透明黑底）
            // ├─ 弹窗内容（暂停、对白等面板）
            // └─ 场景过渡（覆盖全屏，用于淡入淡出）
        }

        Text Heading(Transform parent, string text, float width) => Label(parent, font, text, 32, 17, width, 63, 40, Gold);
        void Action(Transform parent, string text, float x, float y, float width, UnityEngine.Events.UnityAction action, bool primary = false) => Button(parent, font, text, x, y, width, action, out _, primary);
        // 创建探索与战斗时持续显示的状态控件。
        void BuildGameplay()
        {
            gameplay = Node(frame, "游戏 HUD");
            var player = Card(gameplay, "灵梦状态", 32, 28, 392, 218);
            Label(player, font, "博丽灵梦", 20, 11, 220, 44, 29, Gold);
            Label(player, font, "Tab 背包", 244, 11, 128, 44, 19, Muted, TextAnchor.MiddleRight);
            life = new HudMeter(player, font, 20, 62, 352, 27, Rose);
            spirit = new HudMeter(player, font, 20, 97, 352, 27, new Color32(57, 117, 175, 255));
            dash = new HudMeter(player, font, 20, 132, 352, 24, new Color32(54, 127, 111, 255));
            wallet = Label(player, font, "", 20, 169, 352, 34, 20, Muted);
            region = Card(gameplay, "区域与目标", 1392, 28, 496, 136);
            location = Label(region, font, "", 20, 8, 456, 42, 25, Gold);
            objective = Label(region, font, "", 20, 52, 456, 70, 21);
            var tips = Card(gameplay, "操作与互动提示", 32, 922, 990, 126);
            tutorial = Label(tips, font, "", 21, 11, 948, 37, 21, Muted);
            prompt = Label(tips, font, "", 21, 52, 948, 60, 24, Gold);
            bossCard = Card(gameplay, "首领状态", 556, 28, 768, 96);
            bossTitle = Label(bossCard, font, "", 24, 8, 720, 40, 25, Gold, TextAnchor.MiddleCenter);
            bossMeter = new HudMeter(bossCard, font, 24, 51, 720, 28, Rose);
        }

        // 创建暂停、对白、升级等随流程切换的窗口。
        void BuildPanels()
        {
            const int wide = 850;
            map = new MapHud(modal, font, game);
            intro = Card(modal, "登场", 466, 380, 988, 215, true);
            introTitle = Heading(intro, "", 924);
            Label(intro, font, "避开弹幕，击败对手。Enter 跳过登场。", 32, 110, 924, 65);
            dialogue = Card(modal, "对白", 180, 730, 1560, 298, true);
            speaker = Heading(dialogue, "", 1496);
            speech = Label(dialogue, font, "", 34, 86, 1492, 115, 28);
            Action(dialogue, "继续 [Enter]", 1262, 218, 260, () => game.ContinueDialogue(), true);
            result = Card(modal, "挑战结果", 535, 305, wide, 470, true);
            resultTitle = Heading(result, "", 786);
            resultBody = Label(result, font, "", 32, 105, 786, 100, 27);
            Button(result, font, "", 32, 255, 786, () =>
            {
                if (game.Won)
                    game.ReturnExplore();
                else
                    game.Retry();
            }, out resultAction, true);
            Action(result, "返回主菜单", 32, 326, 786, () => game.Menu());
            rest = Card(modal, "休息点", 535, 315, wide, 450, true);
            Heading(rest, "休息点 · 已保存", 786);
            restStatus = Label(rest, font, "", 32, 89, 786, 48, 24, Muted);
            upgrade = Button(rest, font, "", 32, 150, 786, UpgradeHealth, out upgradeLabel, true);
            Action(rest, "打开背包 [Tab]", 32, 217, 786, () =>
            {
                game.UpgradeOpen = false;
                game.Items.OpenBag();
            });
            Action(rest, "离开", 32, 334, 786, () => game.UpgradeOpen = false);
            pause = Card(modal, "暂停设置", 500, 186, 920, 710, true);
            Heading(pause, "暂停 / 设置", 856);
            var audio = GameAudio.Instance;
            Volume("主音量", 118, audio.Master, value => audio.Master = value);
            Volume("音乐", 180, audio.Music, value => audio.Music = value);
            Volume("音效", 242, audio.Effects, value => audio.Effects = value);
            var toggleRow = Block(pause, "镜头震动切换", 32, 319, 350, 46, Color.clear, true);
            var box = Block(toggleRow.transform, "复选框", 0, 6, 34, 34, Rule);
            var check = Block(box.transform, "已开启", 6, 6, 22, 22, Gold);
            Label(toggleRow.transform, font, "受击镜头震动", 51, 0, 290, 46);
            var toggle = toggleRow.gameObject.AddComponent<Toggle>();
            toggle.graphic = check;
            Style(toggle, box);
            toggle.isOn = PlayerPrefs.GetInt("sxt.shake", 1) == 1;
            toggle.onValueChanged.AddListener(on => PlayerPrefs.SetInt("sxt.shake", on ? 1 : 0));
            Action(pause, "切换全屏 / 窗口", 32, 405, 416, () => Screen.fullScreen = !Screen.fullScreen);
            Action(pause, "操作帮助", 472, 405, 416, () => Show(help, true));
            Action(pause, "继续游戏 [Esc]", 32, 483, 856, Resume, true);
            Action(pause, "返回主菜单", 32, 562, 856, () => game.Menu());
            help = Card(modal, "操作帮助", 350, 240, 1220, 600, true);
            Heading(help, "操作帮助", 1156);
            Label(help, font, "WASD　移动　　　鼠标　瞄准　　　左键　连续射击\n空格　冲刺 / 短暂无敌　　　右键　灵力护盾\nTab　背包 / 使用符卡　　　E　探索互动　　　M　地图　　　Esc　暂停\n\n护盾消耗灵力，停止防御后恢复。药水与符卡可在地图商店购买。\n与友善角色对话并沿主路解除封锁，依次击败守关者。失败可重试。", 32, 112, 1156, 320, 26);
            Action(help, "关闭帮助", 32, 478, 1156, () => Show(help, false), true);
            Show(help, false);
            ending = Card(modal, "结局", 335, 245, 1250, 590, true);
            Heading(ending, "红雾散去 · 星光归途", 1186);
            Label(ending, font, "蕾米莉亚收回了遮天的红雾。灵梦带着碎星走出红魔馆。\n雾之湖重新映出星空——下一次异变，又会从哪里开始？\n\n原作　ZUN / 上海爱丽丝幻乐团\n同人游戏　东方碎星谭", 32, 130, 1186, 270, 29);
            Action(ending, "返回主菜单", 32, 467, 1186, () => game.Menu(), true);
        }

        void Volume(string caption, float y, float initial, UnityEngine.Events.UnityAction<float> update)
        {
            Label(pause, font, caption, 32, y, 164, 40);
            var track = Block(pause, caption, 205, y + 2, 552, 36, Well, true);
            var fill = Block(track.transform, "音量填充", 0, 10, 0, 16, Rose);
            var grip = Block(track.transform, "滑块", 0, 3, 18, 30, Gold);
            var slider = track.gameObject.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = grip.rectTransform;
            fill.rectTransform.offsetMin = new Vector2(0, 10);
            fill.rectTransform.offsetMax = new Vector2(0, -10);
            grip.rectTransform.offsetMin = new Vector2(-9, 3);
            grip.rectTransform.offsetMax = new Vector2(9, -3);
            Style(slider, grip);
            var percent = Label(pause, font, "", 778, y, 110, 40, 22, Muted, TextAnchor.MiddleRight);
            slider.SetValueWithoutNotify(initial);
            percent.text = $"{initial:P0}";
            slider.onValueChanged.AddListener(value =>
            {
                percent.text = $"{value:P0}";
                update(value);
                GameAudio.Instance.Apply();
            });
        }

        void Resume()
        {
            Show(help, false);
            game.Paused = false;
            Time.timeScale = 1;
        }

        void UpgradeHealth()
        {
            if (!game.UpgradeOpen || game.Save.stars < 2 || game.Save.healthLevel >= 3)
                return;
            game.Save.stars -= 2;
            game.Save.healthLevel++;
            game.Player.ResetVitals();
            game.Persist();
        }

        void Update()
        {
            if (game.Mode != Flow.Explore)
            {
                game.MapOpen = false;
                return;
            }

            if (game.DialogueOpen || game.UpgradeOpen || game.ItemOpen || game.Paused || game.World.Transitioning)
                return;
            if (Input.GetKeyDown(KeyCode.M))
                game.MapOpen = !game.MapOpen;
        // 探索中通过界面状态检查后，按 M 反转地图显示状态。
        }

        // 在角色与战斗脚本完成本帧更新后，再根据最新状态更新血条、提示和界面的可见性。
        // 等游戏先更新完剧情、战斗和暂停状态，再统一决定本帧显示哪些面板。
        void LateUpdate()
        {
            title.Refresh(game.Mode == Flow.Menu);
            bool exploring = game.Mode == Flow.Explore;
            bool inGame = exploring || game.Mode == Flow.Battle || game.Mode == Flow.Intro;
            bool hasMap = exploring && game.MapOpen && game.World.MapTexture;
            bool introOpen = game.Mode == Flow.Intro;
            bool resultOpen = game.Mode == Flow.Result;
            bool endingOpen = game.Mode == Flow.Ending;
            bool itemsOpen = inGame && game.ItemOpen;
            bool dialogueOpen = game.DialogueOpen && !game.Paused && !itemsOpen;
            bool restOpen = game.UpgradeOpen && !game.Paused && !itemsOpen;
            Show(gameplay, inGame);
            Show(enemyLayer, inGame);
            Show(region, exploring);
            Show(intro, introOpen && !game.Paused);
            Show(dialogue, dialogueOpen);
            Show(result, resultOpen && !game.Paused);
            // LateUpdate 根据本帧结算和暂停状态决定是否展示结算面板。
            Show(rest, restOpen);
            if (!game.Paused)
                Show(help, false);
            Show(pause, game.Paused && !help.gameObject.activeSelf);
            Show(ending, endingOpen);
            Show(dim, hasMap || introOpen || dialogueOpen || resultOpen || restOpen || game.Paused || endingOpen || itemsOpen);
            map.Refresh(hasMap);
            inventory.Refresh(inGame, itemsOpen);
            Show(fade, game.World.Fade > 0);
            fade.color = new Color(0, 0, 0, game.World.Fade);
            if (inGame)
                RefreshGameplay(exploring);
            if (introOpen)
            {
                introTitle.text = game.Encounter < 2 ? "妖精挡住了去路" : game.Save.stage == 0 ? "冰符 · 琪露诺" : game.Save.stage == 1 ? "彩符 · 红美铃" : game.Encounter == 2 ? "幻符 · 十六夜咲夜" : "红符 · 蕾米莉亚";
            }

            if (dialogueOpen)
            {
                speaker.text = game.Speaker;
                speech.text = game.Dialogue;
            }

            if (resultOpen)
            {
                resultTitle.text = game.Won ? "挑战成功" : "灵梦倒下了";
                resultBody.text = game.Won ? "道路已经打开，继续调查。" : "探索收集与升级保留。调整策略，再试一次。";
                resultAction.text = game.Won ? "返回探索" : "从检查点重试";
            }

            if (restOpen)
            {
                restStatus.text = $"持有碎星 {game.Save.stars}";
                bool capped = game.Save.healthLevel >= 3;
                upgrade.interactable = !capped && game.Save.stars >= 2;
                upgradeLabel.text = capped ? "休息点生命强化已满" : "生命上限 +1（消耗 2 碎星）";
            }
        }

        // 把玩家和关卡当前状态同步到游戏 HUD。
        void RefreshGameplay(bool exploring)
        {
            var player = game.Player;
            life.Set((float)player.HP / player.MaxHP, $"生命 {player.HP}/{player.MaxHP}");
            spirit.Set(player.Spirit / player.MaxSpirit, $"灵力 {player.Spirit:0}/{player.MaxSpirit:0}");
            dash.Set(player.DashCharge, "冲刺");
            wallet.text = $"香火钱 {game.Save.money} 文　·　碎星 {game.Save.stars}";
            tutorial.text = game.Tutorials[Mathf.Clamp(game.Save.tutorial, 0, game.Tutorials.Length - 1)];
            prompt.text = exploring ? game.World.Prompt + "   " + game.Battle.Warning : game.Battle.Warning;
            if (exploring)
            {
                location.text = game.World.Region(player.transform.position) + (game.World.UsesLakeModels ? "　·　中键旋转　M 地图" : "　·　M 地图");
                objective.text = game.World.Objective;
            }

            RefreshEnemies();
        }

        // 按当前敌人状态刷新敌方界面元素。
        void RefreshEnemies()
        {
            var boss = game.Battle.ActiveBoss;
            Show(bossCard, boss != null);
            if (boss != null)
            {
                bossTitle.text = $"{boss.name}　阶段 {boss.phase}/{boss.PhaseCount}" + (boss.state == EnemyState.Transition ? "　·　锁血" : "");
                bossMeter.Set(boss.hp / boss.maxHp, $"{boss.hp:0} / {boss.maxHp:0}");
                int count = boss.PhaseCount - 1;
                for (int i = 0; i < count; i++)
                {
                    if (i == phaseLines.Count)
                        phaseLines.Add(Block(bossMeter.Rect, "阶段分界", 0, 0, 2, 28, Ink));
                    Place(phaseLines[i].rectTransform, 720f * (i + 1) / boss.PhaseCount, 0, 2, 28);
                    Show(phaseLines[i], true);
                }

                for (int i = count; i < phaseLines.Count; i++)
                    Show(phaseLines[i], false);
            }

            int used = 0;
            var camera = Camera.main;
            if (camera)
            {
                foreach (var enemy in game.Battle.Enemies)
                {
                    if (enemy.Boss || enemy.state == EnemyState.Dead || !enemy.go || !enemy.go.activeInHierarchy)
                        continue;
                    var anchor = game.World.UsesLakeModels ? game.World.LakePoint(enemy.go.transform.position, 1.9f) : enemy.go.transform.position + Vector3.up * 1.45f;
                    var position = camera.WorldToScreenPoint(anchor);
                    if (position.z <= 0 || position.x < 0 || position.x > Screen.width || position.y < 0 || position.y > Screen.height)
                        continue;
                    if (used == enemyMeters.Count)
                        enemyMeters.Add(new HudMeter(enemyLayer, font, 0, 0, 130, 20, Rose));
                    var meter = enemyMeters[used++];
                    Show(meter.Rect, true);
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(enemyLayer, position, camera, out var local);
                    Place(meter.Rect, local.x - 65, -local.y, 130, 20);
                    meter.Set(enemy.hp / enemy.maxHp, $"{enemy.hp:0}/{enemy.maxHp:0}");
                }
            }

            for (int i = used; i < enemyMeters.Count; i++)
                Show(enemyMeters[i].Rect, false);
        }

        void OnDestroy()
        {
            if (font)
                Destroy(font);
        // OnDestroy 释放 Start 中动态创建的字体。
        }
    }
}
