// 管理咲夜战的楼梯光照。底图、窗光、景物和角色都使用同一个雷光强度。
using UnityEngine;

namespace Suixingtan
{
    // partial 表示 ExploreWorld 分散在多个文件中。这里可以直接读取地图加载和战斗锁场的字段。
    public partial class ExploreWorld
    {
        // 每次闪电从最亮到熄灭所用的游戏时间，单位是秒。
        const float ThunderFadeSeconds = 5f;
        // Renderer 管显示开关、排序和透明度。Sprite 是运行时从贴图创建的图像资源。
        SpriteRenderer stairDark, stairBeams;
        Sprite stairDarkSprite, stairBeamSprite;
        // 缓存玩家的渲染组件，避免每帧重新查找。
        SpriteRenderer stairPlayer;
        // 记录上一帧是否已应用战斗光照，方便在解除锁场的第一帧恢复。
        bool stairsDimmed;
        // 记录上次闪电开始的时刻。初始用负无穷，使第一次闪电之前的亮度为 0。
        float thunderStarted = float.NegativeInfinity;
        // 缓存蜡烛的渲染组件，方便锁场时统一隐藏。
        SpriteRenderer[] stairCandles;

        // 加载楼梯地图时搭好两张叠加图层，并记下需要随光照变化的对象。
        void PrepareStairLighting()
        {
            // 方法返回 SpriteRenderer，out 参数另外接收它使用的 Sprite，留给切图时销毁。
            stairDark = CreateStairLayer("咲夜战 · 黑暗底图", "stairs-dark", out stairDarkSprite);
            stairBeams = CreateStairLayer("咲夜战 · 窗户雷光", "stairs-window-light", out stairBeamSprite);
            // 黑暗层比地形底图高一层。窗户雷光使用单独的排序值。
            stairDark.sortingOrder = selectedRenderer.sortingOrder + 1;
            stairBeams.sortingOrder = -1;

            stairPlayer = GameRoot.I.Player.GetComponent<SpriteRenderer>();
            // FindAll 筛出名字正好是「蜡烛」的景物，ConvertAll 再取出每根蜡烛的渲染组件。
            var candles = System.Array.FindAll(editableScenery, item => item.name == "蜡烛");
            stairCandles = System.Array.ConvertAll(candles, item => item.GetComponent<SpriteRenderer>());
        }

        // label 是层级窗口里的物体名，texture 是 Resources/关卡地图 下的贴图名。
        SpriteRenderer CreateStairLayer(string label, string texture, out Sprite sprite)
        {
            var image = Resources.Load<Texture2D>("关卡地图/" + texture);
            // 使用整张贴图，以中心为轴心，并沿用地图的每单位像素数，让尺寸和底图对应。
            sprite = Sprite.Create(image, new Rect(0, 0, image.width, image.height), Vector2.one * .5f, MapPPU);
            var go = new GameObject(label);
            // false 保留新物体的局部变换，使它位于地形底图的局部原点并随底图移动。
            go.transform.SetParent(selectedRenderer.transform, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            // 创建时先隐藏，直到锁场后由 UpdateStairLighting 控制。
            renderer.enabled = false;
            return renderer;
        }

        // 在普通 Update 执行后更新光照，使用这一帧已计算好的战斗状态和角色透明度。
        void LateUpdate() => UpdateStairLighting();


        //负责每帧更新咲夜战的楼梯光照
        void UpdateStairLighting()
        {
            // 当前地图没有黑暗层时跳过。刚解除锁场时仍跑一帧，把之前应用的光照恢复。
            if (!stairDark)
                return;
            bool fighting = ArenaLocked;
            if (!fighting && !stairsDimmed)
                return;

            // selectedThunder 是下一次闪电的触发时刻。闪光衰减 5 秒后，再等随机的 3 到 7 秒。
            if (fighting && Time.time >= selectedThunder)
            {
                thunderStarted = Time.time;
                selectedThunder = Time.time + ThunderFadeSeconds + Random.Range(3f, 7f);
            }

            // 用已过时间算出剩余亮度，Clamp01 将它限制在 0 到 1，再平方让前段衰减更快。
            float strength = fighting ? Mathf.Pow(Mathf.Clamp01(1 - (Time.time - thunderStarted) / ThunderFadeSeconds), 2) : 0;

            // 雷光最强时，黑暗层的 alpha 降到 0.1，窗光的 alpha 升到 1。
            // 闪光结束后，黑暗层恢复全不透明，窗光隐藏。
            stairDark.enabled = fighting;
            stairDark.color = new Color(1, 1, 1, 1 - strength * .9f);
            stairBeams.enabled = fighting && strength > 0;
            stairBeams.color = new Color(1, 1, 1, strength);

            // Lerp 在蓝灰色和白色之间插值。白色表示贴图使用原本的颜色。
            Color tint = fighting ? Color.Lerp(new Color(.34f, .37f, .45f), Color.white, strength) : Color.white;
            foreach (var item in editableScenery)
                if (item)
                {
                    var renderer = item.GetComponent<SpriteRenderer>();
                    renderer.color = tint;
                }

            // 锁场时只隐藏蜡烛的渲染，解除锁场后重新显示。
            foreach (var candle in stairCandles)
                if (candle)
                    candle.enabled = !fighting;
            // 角色使用同样的色调，同时保留各自的透明度。最后记录本帧是否处于锁场。
            foreach (var enemy in GameRoot.I.Battle.Enemies)
                if (enemy.go)
                    TintCharacter(enemy.go.GetComponent<SpriteRenderer>(), tint);
            TintCharacter(stairPlayer, tint);
            stairsDimmed = fighting;
        }

        // 只替换 RGB 色调。沿用原 alpha，保留玩家无敌闪烁等透明效果。
        static void TintCharacter(SpriteRenderer renderer, Color tint)
        {
            if (!renderer)
                return;
            tint.a = renderer.color.a;
            renderer.color = tint;
        }

        // 玩家对象会在切图后继续使用，清理前先恢复它的色调。光照子物体会随地图清理。
        //在旧地图被清理时执行
        void ClearStairLighting()
        {
            if (stairsDimmed)
                TintCharacter(stairPlayer, Color.white);
            // stairsDimmed 记录上一轮更新是否给场景应用了战斗光照。如果它是 true，就把灵梦的贴图色调恢复为白色。在 Unity 里，白色 tint 表示按贴图原本的颜色显示。`TintCharacter` 还会保留角色原来的透明度。灵梦换地图后会继续使用，所以这里要先清掉旧地图留下的色调。
            // 这两张 Sprite 由 Sprite.Create 在运行时生成，需要单独释放。
            if (stairDarkSprite)
                Destroy(stairDarkSprite);
            if (stairBeamSprite)
                Destroy(stairBeamSprite);
            // 清掉本次地图的引用和计时状态，下次进入楼梯时从初始亮度开始。
            stairDark = stairBeams = null;
            stairDarkSprite = stairBeamSprite = null;
            stairPlayer = null;
            thunderStarted = float.NegativeInfinity;
            stairsDimmed = false;
        }
    }
}
