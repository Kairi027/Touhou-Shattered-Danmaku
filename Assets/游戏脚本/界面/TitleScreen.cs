// 构建标题界面并处理新游戏、继续游戏及相关入口。
using UnityEngine;
using UnityEngine.UI;
using static Suixingtan.HudUi;

namespace Suixingtan
{
    internal sealed class TitleScreen
    {
        readonly RectTransform layer;
        readonly AspectRatioFitter cover;
        readonly CanvasGroup heading;
        readonly CanvasGroup credits;
        readonly CanvasGroup[] optionGroups = new CanvasGroup[3];
        readonly Button[] buttons = new Button[3];
        readonly Text[] captions = new Text[3];
        readonly Image[] accents = new Image[3];
        readonly Text noSave;
        readonly GameRoot game;
        float entered;
        int selected;
        bool visible;
        bool hasSave;
        static readonly Color TitleInk = new Color32(90, 37, 33, 255);
        internal TitleScreen(Transform parent, Font fallback, GameRoot game)
        {
            this.game = game;
            layer = Node(parent, "主标题");
            Stretch(layer);
            var background = Resources.Load<Texture2D>("标题界面/主菜单封面");
            var image = Block(layer, "底色", 0, 0, 0, 0, Well);
            Stretch(image.rectTransform);
            if (background)
            {
                var art = Node(layer, "标题插画").gameObject.AddComponent<RawImage>();
                art.rectTransform.pivot = new Vector2(.5f, .5f);
                art.texture = background;
                art.raycastTarget = false;
                cover = art.gameObject.AddComponent<AspectRatioFitter>();
                cover.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                cover.aspectRatio = (float)background.width / background.height;
            }

            var frame = Node(layer, "标题内容");
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(.5f, .5f);
            frame.sizeDelta = new Vector2(1920, 1080);
            var font = Resources.Load<Font>("标题界面/标题楷体");
            if (!font)
                font = fallback;
            var paper = Block(frame, "标题底板", 84, 263, 645, 620, new Color32(255, 241, 210, 227));
            Block(paper.transform, "朱红边线", 0, 0, 645, 3, TitleInk);
            heading = Node(paper.transform, "标题字组").gameObject.AddComponent<CanvasGroup>();
            Label(heading.transform, font, "幻 想 乡 · 碎 星 异 变", 48, 42, 548, 32, 25, TitleInk);
            Label(heading.transform, font, "东方碎星谭", 43, 80, 575, 113, 94, TitleInk);
            Block(heading.transform, "标题分隔线", 48, 203, 549, 1, new Color32(157, 100, 80, 255));
            string[] names = {"开始游戏", "继续游戏", "退出"};
            for (int index = 0; index < names.Length; index++)
            {
                int choice = index;
                var row = Node(paper.transform, names[index]);
                Place(row, 48, 237 + 83 * index, 549, 54);
                optionGroups[index] = row.gameObject.AddComponent<CanvasGroup>();
                buttons[index] = Button(row, font, names[index], 0, 0, 549, () => Activate(choice), out captions[index]);
                buttons[index].transition = Selectable.Transition.None;
                captions[index].alignment = TextAnchor.MiddleLeft;
                captions[index].fontSize = 33;
                Place(captions[index].rectTransform, 28, 0, 500, 54);
                accents[index] = Block(row, "选中标记", 0, 11, 4, 32, TitleInk);
                var trigger = buttons[index].gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
                var enter = new UnityEngine.EventSystems.EventTrigger.Entry{eventID = UnityEngine.EventSystems.EventTriggerType.PointerEnter};
                enter.callback.AddListener(_ =>
                {
                    if (buttons[choice].interactable)
                        selected = choice;
                });
                trigger.triggers.Add(enter);
            }

            credits = Node(paper.transform, "存档及署名").gameObject.AddComponent<CanvasGroup>();
            noSave = Label(credits.transform, fallback, "尚无存档", 304, 320, 270, 54, 21, TitleInk, TextAnchor.MiddleRight);
            Label(credits.transform, fallback, "原作　ZUN / 上海爱丽丝幻乐团　·　非官方同人作品", 48, 548, 549, 36, 19, TitleInk);
            Show(layer, false);
        }

        internal void Refresh(bool show)
        {
            if (visible != show)
            {
                visible = show;
                Show(layer, show);
                if (show)
                {
                    entered = Time.unscaledTime;
                    selected = 0;
                    hasSave = SaveStore.Exists;
                    if (cover)
                        cover.SetLayoutHorizontal();
                }
            }

            if (!show)
                return;
            float elapsed = Time.unscaledTime - entered;
            heading.alpha = Mathf.SmoothStep(0, 1, (elapsed - .3f) / 1.6f);
            credits.alpha = Mathf.Clamp01(elapsed - 2.2f);
            Show(noSave, !hasSave);
            if (elapsed > 1.4f)
            {
                int direction = Input.GetKeyDown(KeyCode.DownArrow) ? 1 : Input.GetKeyDown(KeyCode.UpArrow) ? -1 : 0;
                if (direction != 0)
                {
                    selected = (selected + direction + 3) % 3;
                    if (selected == 1 && !hasSave)
                        selected = (selected + direction + 3) % 3;
                }

                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                    Activate(selected);
            }

            for (int index = 0; index < buttons.Length; index++)
            {
                float alpha = Mathf.SmoothStep(0, 1, (elapsed - 1.35f - index * .14f) / .65f);
                bool available = index != 1 || hasSave;
                bool active = available && index == selected;
                optionGroups[index].alpha = alpha;
                optionGroups[index].blocksRaycasts = alpha > .9f;
                buttons[index].interactable = available && alpha > .9f;
                captions[index].color = available ? TitleInk : new Color32(130, 110, 100, 255);
                buttons[index].targetGraphic.color = active ? new Color32(236, 187, 159, 255) : new Color32(248, 226, 198, 255);
                Show(accents[index], active);
            }
        }

        void Activate(int index)
        {
            if (index == 1 && !hasSave)
                return;
            if (index == 2)
                Application.Quit();
            else
                game.StartGame(index == 1);
        // 两个菜单选项共用 StartGame。下标为 1 时传 true 读取存档。
        }
    }
}
