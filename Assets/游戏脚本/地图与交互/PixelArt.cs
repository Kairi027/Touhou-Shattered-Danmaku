// 生成游戏所用的程序化像素精灵及备用贴图。
using UnityEngine;

namespace Suixingtan
{
    public static class PixelArt
    {
        static Sprite square, orb, hero;
        public static Sprite Square
        {
            get
            {
                if (!square)
                {
                    var t = new Texture2D(1, 1);
                    t.SetPixel(0, 0, Color.white);
                    t.Apply();
                    square = UnityEngine.Sprite.Create(t, new Rect(0, 0, 1, 1), new Vector2(.5f, .5f), 1);
                }

                return square;
            }
        }

        public static Sprite Orb
        {
            get
            {
                if (!orb)
                {
                    var t = new Texture2D(16, 16);
                    t.filterMode = FilterMode.Point;
                    for (int y = 0; y < 16; y++)
                        for (int x = 0; x < 16; x++)
                        {
                            float d = Vector2.Distance(new Vector2(x, y), new Vector2(7.5f, 7.5f));
                            t.SetPixel(x, y, d < 7 ? Color.white : Color.clear);
                        }

                    t.Apply();
                    orb = UnityEngine.Sprite.Create(t, new Rect(0, 0, 16, 16), new Vector2(.5f, .5f), 16);
                }

                return orb;
            }
        }

        public static Sprite Hero
        {
            get
            {
                if (!hero)
                {
                    var t = new Texture2D(16, 24);
                    t.filterMode = FilterMode.Point;
                    for (int y = 0; y < 24; y++)
                        for (int x = 0; x < 16; x++)
                        {
                            Color c = Color.clear;
                            if (y >= 3 && y < 13 && x >= 3 && x <= 12)
                                c = new Color(.8f, .12f, .2f);
                            if (y >= 12 && y < 20 && x >= 4 && x <= 11)
                                c = new Color(1, .79f, .65f);
                            if (y >= 18 && x >= 3 && x <= 12)
                                c = new Color(.22f, .13f, .17f);
                            if (y >= 20 && x >= 1 && x <= 14)
                                c = new Color(.9f, .15f, .22f);
                            if (y >= 8 && y < 15 && (x < 4 || x > 11))
                                c = Color.white;
                            if (y == 16 && (x == 6 || x == 10))
                                c = Color.black;
                            t.SetPixel(x, y, c);
                        }

                    t.Apply();
                    hero = UnityEngine.Sprite.Create(t, new Rect(0, 0, 16, 24), new Vector2(.5f, .3f), 16);
                }

                return hero;
            }
        }

        public static GameObject Sprite(string name, Vector2 pos, Vector2 size, Color color, Transform parent = null, bool round = false, int order = 0)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent);
            g.transform.position = pos;
            g.transform.localScale = size;
            var r = g.AddComponent<SpriteRenderer>();
            r.sprite = round ? Orb : Square;
            r.color = color;
            r.sortingOrder = order;
            return g;
        }
    }
}
