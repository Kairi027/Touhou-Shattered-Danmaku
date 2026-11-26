using UnityEditor;
using UnityEngine;

namespace Suixingtan.Editor
{
    [InitializeOnLoad]
    static class MapPlayPreview
    {
        const string Menu = "东方碎星谭/实机地图预览/";
        const string Pending = "Suixingtan.MapPlayPreview.Pending";
        static readonly (int stage, int region)[] Maps = {(0, 0), (1, 0), (2, 0), (2, 2), (2, 3), (2, 4), (2, 1)};
        static MapPlayPreview()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem(Menu + "01 雾之湖")]
        static void Lake() => Preview(0);
        [MenuItem(Menu + "02 红魔馆正门")]
        static void Gate() => Preview(1);
        [MenuItem(Menu + "03 红魔馆一楼")]
        static void Floor1() => Preview(2);
        [MenuItem(Menu + "04 一楼至二楼楼梯")]
        static void Stairs() => Preview(3);
        [MenuItem(Menu + "05 红魔馆二楼")]
        static void Floor2() => Preview(4);
        [MenuItem(Menu + "06 通往屋顶的楼梯")]
        static void RoofStairs() => Preview(5);
        [MenuItem(Menu + "07 屋顶")]
        static void Roof() => Preview(6);
        static void Preview(int map)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("实机地图预览", "请先停止当前运行，再选择要预览的地图。", "确定");
                return;
            }

            // 进入播放模式可能重新加载脚本。先把选中的地图记到编辑器会话，在游戏入口就绪后再读取。
            SessionState.SetInt(Pending, map);
            EditorApplication.EnterPlaymode();
        }

        // 进入运行模式时 Unity 可能重载脚本。待打开的地图编号存放在 SessionState，进入游戏后再读取。
        static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
                EditorApplication.delayCall += StartPreview;
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.EraseInt(Pending);
                SaveStore.PreviewReadOnly = false;
            }
        }

        static void StartPreview()
        {
            int map = SessionState.GetInt(Pending, -1);
            SessionState.EraseInt(Pending);
            if (!EditorApplication.isPlaying || map < 0 || map >= Maps.Length)
                return;
            if (!GameRoot.I)
            {
                Debug.LogError("实机地图预览无法启动：游戏入口尚未初始化。");
                return;
            }

            SaveStore.PreviewReadOnly = true;
            var(stage, region) = Maps[map];
            GameRoot.I.StartMapPreview(stage, region);
        }
    }
}
