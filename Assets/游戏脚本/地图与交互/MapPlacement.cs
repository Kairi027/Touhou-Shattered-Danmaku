// 定义可编辑地图实体的摆放角色及参数，供预制体和运行时读取。
using UnityEngine;

namespace Suixingtan
{
    public sealed class MapPlacement : MonoBehaviour
    {
        public enum Role
        {
            SaveHouse,
            Shop,
            Guide,
            Supply,
            LeftDoor,
            RightDoor,
            LakeExit,
            LegacyWave,
            Boss,
            Patrol
        }

        public Role role;
        public int index;
        public TextMesh shopSign;
    }
}
