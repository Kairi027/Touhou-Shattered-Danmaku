// 依据景物脚点设定渲染排序，使玩家能正确走到树木等景物前后。
using UnityEngine;
namespace Suixingtan
{
    [ExecuteAlways, RequireComponent(typeof(SpriteRenderer))]
    public sealed class MapScenery : MonoBehaviour
    {
        public bool sortByFeet;
        public Transform exitPoint;
        SpriteRenderer depthView;
        float depthY = float.NaN;
        
        //MapScenery 在启用时更新场景物件的深度排序[景物】
        void OnEnable()
        {
            depthView = GetComponent<SpriteRenderer>();
            depthY = float.NaN;
            UpdateDepth();
        }

        void LateUpdate() => UpdateDepth();
        // 每帧末尾按景物脚点重新计算显示层级。
        void UpdateDepth()
        {
            if (!sortByFeet)
                return;
            float y = transform.position.y;
            if (y == depthY)
                return;
            depthY = y;
            depthView.sortingOrder = 1000 - Mathf.RoundToInt(y * 10);
        }
    }
}
