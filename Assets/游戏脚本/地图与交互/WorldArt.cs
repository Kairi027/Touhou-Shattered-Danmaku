// 加载并缓存地图与世界物件使用的图像资源。
using System.Collections.Generic;
using UnityEngine;

namespace Suixingtan
{
    public static class WorldArt
    {
        static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        public static Sprite Get(string name, bool feet = false)
        {
            string key = name + (feet ? ".feet" : "");
            if (sprites.TryGetValue(key, out var cached) && cached)
                return cached;
            var t = Resources.Load<Texture2D>(name.StartsWith("selected-roof-ripple-") ? "关卡地图/roof-ripple-" + name.Substring("selected-roof-ripple-".Length) : "世界美术/" + name);
            if (!t)
                return null;
            var s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, feet ? .1f : .5f), 32);
            sprites[key] = s;
            return s;
        }

        public static void Set(GameObject go, string name, bool feet = false)
        {
            var sprite = Get(name, feet);
            if (!sprite)
                return;
            var r = go.GetComponent<SpriteRenderer>();
            if (!r)
                return;
            r.sprite = sprite;
            r.color = Color.white;
            go.transform.localScale = Vector3.one;
        }
    }
}
