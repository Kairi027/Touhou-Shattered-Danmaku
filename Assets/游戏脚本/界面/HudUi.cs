// 提供界面节点、布局、按钮、文本与数值条的共用构建方法。
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Suixingtan
{
    internal static class HudUi
    {
        internal static readonly Color Ink = new Color32(242, 233, 231, 255);
        internal static readonly Color Muted = new Color32(206, 184, 195, 255);
        internal static readonly Color Gold = new Color32(246, 199, 139, 255);
        internal static readonly Color Rose = new Color32(199, 82, 109, 255);
        internal static readonly Color Surface = new Color32(34, 24, 43, 248);
        internal static readonly Color Well = new Color32(20, 15, 29, 240);
        internal static readonly Color Rule = new Color32(120, 74, 96, 255);
        internal static RectTransform Node(Transform parent, string name)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            return rect;
        }

        internal static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        internal static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        internal static Image Block(Transform parent, string name, float x, float y, float width, float height, Color color, bool raycast = false)
        {
            var rect = Node(parent, name);
            Place(rect, x, y, width, height);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        internal static RectTransform Card(Transform parent, string name, float x, float y, float width, float height, bool modal = false)
        {
            var rect = Block(parent, name, x, y, width, height, Surface, modal).rectTransform;
            Block(rect, "金色边线", 0, 0, width, 2, Gold);
            Block(rect, "底边", 0, height - 1, width, 1, Rule);
            return rect;
        }

        internal static Text Label(Transform parent, Font font, string value, float x, float y, float width, float height, int size = 24, Color? color = null, TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            var rect = Node(parent, "文字 " + value);
            Place(rect, x, y, width, height);
            var label = rect.gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.color = color ?? Ink;
            label.alignment = alignment;
            label.raycastTarget = false;
            label.supportRichText = false;
            label.text = value;
            return label;
        }

        internal static Button Button(Transform parent, Font font, string caption, float x, float y, float width, UnityAction action, out Text label, bool primary = false)
        {
            var surface = Block(parent, caption, x, y, width, 54, primary ? new Color32(142, 56, 82, 255) : new Color32(67, 43, 67, 255), true);
            var button = surface.gameObject.AddComponent<Button>();
            Style(button, surface);
            label = Label(surface.transform, font, caption, 12, 0, width - 24, 54, 23, Ink, TextAnchor.MiddleCenter);
            button.onClick.AddListener(action);
            return button;
        }

        internal static void Style(Selectable control, Graphic target)
        {
            control.targetGraphic = target;
            control.navigation = new Navigation{mode = Navigation.Mode.None};
            var colors = control.colors;
            colors.highlightedColor = new Color(1.25f, 1.2f, 1.2f);
            colors.pressedColor = new Color(.77f, .72f, .78f);
            colors.disabledColor = new Color(.56f, .53f, .58f, .65f);
            colors.colorMultiplier = 1.2f;
            control.colors = colors;
        }

        internal static void Show(Component component, bool visible)
        {
            if (component.gameObject.activeSelf != visible)
                component.gameObject.SetActive(visible);
        }
    }

    // 封装 HUD 数值条的显示更新。
    internal sealed class HudMeter
    {
        internal readonly RectTransform Rect;
        readonly RectTransform fill;
        readonly Text caption;
        internal HudMeter(Transform parent, Font font, float x, float y, float width, float height, Color color)
        {
            Rect = HudUi.Block(parent, "血条 / 计量条", x, y, width, height, HudUi.Well).rectTransform;
            fill = HudUi.Block(Rect, "填充", 0, 0, width, height, color).rectTransform;
            caption = HudUi.Label(Rect, font, "", 0, 0, width, height, height >= 24 ? 18 : 14, Color.white, TextAnchor.MiddleCenter);
            var shadow = caption.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, .85f);
        }

        internal void Set(float fraction, string value)
        {
            fill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Rect.rect.width * Mathf.Clamp01(fraction));
            caption.text = value;
        }
    }
}
