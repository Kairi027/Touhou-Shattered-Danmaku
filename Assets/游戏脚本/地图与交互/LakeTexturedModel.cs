using UnityEngine;

namespace Suixingtan
{
    internal static class LakeTexturedModel
    {
        static Material ice, reimu;
        internal static GameObject Import(Transform parent, string resource, Vector3 size, bool fitWidth, out Renderer[] renderers)
        {
            var source = Resources.Load<GameObject>("关卡地图/" + resource + "-model");
            if (!source)
            {
                renderers = System.Array.Empty<Renderer>();
                return null;
            }

            var root = new GameObject(resource);
            var instance = Object.Instantiate(source, root.transform, false);
            renderers = instance.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                Object.Destroy(root);
                return null;
            }

            Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
                bounds.Encapsulate(renderer.bounds);
            Vector3 fit = fitWidth ? new Vector3(size.x / bounds.size.x, size.y / bounds.size.y, size.z / bounds.size.z) : Vector3.one * (size.y / bounds.size.y);
            var origin = new Vector3(bounds.center.x, fitWidth ? bounds.max.y : bounds.min.y, bounds.center.z);
            if (resource == "reimu" && TryFootCenter(instance.transform, out var footCenter))
            {
                origin.x = footCenter.x;
                origin.z = footCenter.z;
            }

            instance.transform.localPosition = -Vector3.Scale(origin, fit);
            instance.transform.localScale = Vector3.Scale(instance.transform.localScale, fit);
            instance.name = resource + " · FBX";
            Material shared = resource == "reimu" ? reimu : ice;
            if (!shared)
            {
                shared = new Material(Resources.Load<Shader>("关卡地图/LakeTexturedModel"));
                shared.name = resource + " · 贴图";
                shared.SetTexture("_MainTex", Resources.Load<Texture2D>("关卡地图/" + resource + "-model-texture"));
                if (resource == "reimu")
                    reimu = shared;
                else
                    ice = shared;
            }

            foreach (var renderer in renderers)
            {
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                    slots[i] = shared;
                renderer.sharedMaterials = slots;
            }

            root.transform.SetParent(parent, false);
            root.transform.localRotation = Quaternion.Euler(-90, 0, 0);
            return root;
        }

        // Accessories extend well past the body, so the mesh bounds only set
        // the size and floor height. Yaw needs the midpoint between the ankles.
        static bool TryFootCenter(Transform model, out Vector3 center)
        {
            Transform left = null, right = null;
            foreach (var bone in model.GetComponentsInChildren<Transform>(true))
            {
                if (bone.name == "DEF-foot.L" || (!left && bone.name == "ORG-foot.L"))
                    left = bone;
                if (bone.name == "DEF-foot.R" || (!right && bone.name == "ORG-foot.R"))
                    right = bone;
            }

            if (left && right)
            {
                center = (left.position + right.position) * .5f;
                return true;
            }

            center = default;
            return false;
        }
    }
}
