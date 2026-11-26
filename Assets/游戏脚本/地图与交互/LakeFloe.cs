using UnityEngine;

namespace Suixingtan
{
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class LakeFloe : MonoBehaviour
    {
        [SerializeField] BoxCollider2D footprint;
        [SerializeField, Min(0)] float meltDelay = 1.2f;

        float meltAt = float.PositiveInfinity;

        void Awake()
        {
            if (!footprint)
                footprint = GetComponent<BoxCollider2D>();
        }

        internal bool Supports(Vector2 position)
        {
            if (!isActiveAndEnabled || !footprint.enabled)
                return false;

            Vector2 local = (Vector2)footprint.transform.InverseTransformPoint(position) - footprint.offset;
            Vector2 half = footprint.size * .5f;
            return Mathf.Abs(local.x) < half.x && Mathf.Abs(local.y) < half.y;
        }

        internal bool Tick(Vector2 player, float now)
        {
            bool occupied = Supports(player);
            if (occupied && float.IsPositiveInfinity(meltAt))
                meltAt = now + meltDelay;
            if (now < meltAt)
                return false;

            gameObject.SetActive(false);
            GameplayVfx.Burst(transform.position, Color.cyan, 12, .6f, 1);
            return occupied;
        }
    }
}
