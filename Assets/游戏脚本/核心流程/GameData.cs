// 定义游戏流程、存档字段、可创建的配置资源以及跨模块信号。
using System;
using System.IO;
using UnityEngine;

namespace Suixingtan
{
    // 标识主菜单、探索、战斗过渡、结算与结局等流程状态。
    public enum Flow
    {
        Menu,
        Explore,
        Intro,
        Battle,
        Result,
        Ending
    }

    // 持久化状态包括剧情位置、成长、背包、收集标记和地图版本。
    [Serializable]
    public class SaveData
    {
        public int version = 3, stage, healthLevel, spellLevel, stars;
        public bool[] cleared = new bool[12], collected = new bool[9];
        public float x = -51, y = 0;
        public int money, spiritLevel, waterLevel;
        public int[] inventory = new int[7];
        public int tutorial;
        public int selectedRevision = 2;
        public int lakeRevision;
        public int wildRevision, wildWaves;
        public int region, storyStep;
        public bool bossIntroSeen;
        public float checkpointX = -51, checkpointY;
        public int checkpointStep;
        public bool iceBridge, forestShortcut, fairyReward;
    }

    // 读写持久化目录中的 JSON 存档，并处理旧版本迁移与备份。
    public static class SaveStore
    {
        public static bool PreviewReadOnly;
        public static string PathName => Path.Combine(Application.persistentDataPath, "suixingtan-save.json");
        public static bool Exists => File.Exists(PathName);
        // 先写入临时文件，再备份旧存档并更新主文件；预览模式跳过写入。
        public static void Write(SaveData data)
        {
            if (PreviewReadOnly)
                return;
            try
            {
                string tmp = PathName + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(data, true));
                // 先把 SaveData 转为 JSON 写入临时文件。
                if (File.Exists(PathName))
                    File.Copy(PathName, PathName + ".bak", true);
                // 旧主文件存在时先备份，再更新主文件。
                File.Copy(tmp, PathName, true);
                File.Delete(tmp);
            }
            catch (Exception e)
            {
                Debug.LogError("存档失败：" + e.Message);
            }
        }

        // 依次尝试主文件和备份，校验版本与数组，并迁移旧地图坐标和检查点。
        public static SaveData Read()
        {
            foreach (var path in new[]{PathName, PathName + ".bak"// 按这个顺序尝试主存档和备份，损坏或不合要求时继续检查下一份。
            })
                try
                {
                    if (!File.Exists(path))
                        continue;
                    var d = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
                    if (d == null || (d.version != 1 && d.version != 2 && d.version != 3) || d.stage < 0 || d.stage > 2 || d.cleared == null || d.cleared.Length != 12 || d.collected == null || d.collected.Length != 9)
                        continue;
                    if (d.version < 3)
                    {
                        File.Copy(path, PathName + ".v" + d.version + "-backup", true);
                        d.version = 3;
                        // 旧存档升级到版本 3，随后补上新版地图和检查点数据。
                        d.region = 0;
                        d.storyStep = 0;
                        d.checkpointStep = 0;
                        d.x = d.checkpointX = -51;
                        d.y = d.checkpointY = 0;
                        for (int i = d.stage * 4; i < d.stage * 4 + 4; i++)
                            d.cleared[i] = false;
                    }

                    if (d.inventory == null || d.inventory.Length != 7)
                        d.inventory = new int[7];
                    if (d.stage == 0 && d.wildRevision < 1 && !File.ReadAllText(path).Contains("selectedRevision"))
                    {
                        File.Copy(path, PathName + ".wild-backup", true);
                        d.wildRevision = 1;
                        d.wildWaves = 0;
                        d.storyStep = 0;
                        d.x = -78;
                        d.y = -52;
                        d.checkpointX = -78;
                        d.checkpointY = -52;
                        d.bossIntroSeen = false;
                    }

                    if (!File.ReadAllText(path).Contains("selectedRevision"))
                    {
                        File.Copy(path, PathName + ".selected-map-backup", true);
                        d.selectedRevision = 1;
                        d.storyStep = d.region = d.checkpointStep = 0;
                        d.bossIntroSeen = false;
                        d.x = d.y = d.checkpointX = d.checkpointY = 99999;
                        for (int i = d.stage * 4; i < d.stage * 4 + 4; i++)
                            d.cleared[i] = false;
                    }

                    if (d.selectedRevision < 2)
                    {
                        File.Copy(path, PathName + ".map-width-backup", true);
                        float scale = d.stage == 0 ? 2f : 4f / 3f;
                        d.x *= scale;
                        d.y *= scale;
                        d.checkpointX *= scale;
                        d.checkpointY *= scale;
                        d.selectedRevision = 2;
                    }

                    return d;
                }
                catch (Exception)
                {
                }

            return new SaveData();
        }
    }

    // 存放关卡展示文字和场景配色。
    [CreateAssetMenu(menuName = "碎星谭/关卡配置")]
    public class StageDefinition : ScriptableObject
    {
        public string title, bossName, description;
        public Color sky, floor, accent;
        public int index;
    }

    // 存放敌人基础生命和发射参数。
    [CreateAssetMenu(menuName = "碎星谭/敌人配置")]
    public class EnemyDefinition : ScriptableObject
    {
        public string displayName;
        public int style;
        public float health = 24, interval = 1.4f, bulletSpeed = 3;
    }

    // 存放弹幕数量、速度、间隔和颜色。
    [CreateAssetMenu(menuName = "碎星谭/弹幕配置")]
    public class PatternDefinition : ScriptableObject
    {
        public int count = 12;
        public float speed = 3, interval = 1;
        public Color color = Color.cyan;
    }

    // 存放说话者与对白行。
    [CreateAssetMenu(menuName = "碎星谭/对话配置")]
    public class DialogueDefinition : ScriptableObject
    {
        public string speaker;
        [TextArea]
        public string[] lines;
    }

    // 存放升级花费和等级上限。
    [CreateAssetMenu(menuName = "碎星谭/升级配置")]
    public class UpgradeDefinition : ScriptableObject
    {
        public int healthCost = 2, spellCost = 3, maxLevel = 3;
    }

    // 提供通用刷新和战斗结束事件，供界面及其他模块订阅。
    public static class Signals
    {
        public static event Action Changed;
        public static event Action<bool> BattleEnded;
        // 布尔参数表示胜负，通过 EndBattle 广播给订阅方。
        public static void Refresh() => Changed?.Invoke();
        public static void EndBattle(bool won) => BattleEnded?.Invoke(won);
    }
}
