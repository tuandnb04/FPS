using UnityEngine;

namespace Core
{
    /// <summary>
    /// Reusable C# extension methods for planar vector math, component lookup,
    /// hierarchy tagging/layering, collider cleanup, and CanvasGroup visibility.
    /// </summary>
    public static class GameExtensions
    {
        public static Vector3 FlatXZ(this Vector3 v)
        {
            return new Vector3(v.x, 0f, v.z);
        }

        public static Vector3 FlatDirectionTo(this Vector3 from, Vector3 to)
        {
            var delta = new Vector3(to.x - from.x, 0f, to.z - from.z);
            return delta.sqrMagnitude > 0.0001f ? delta.normalized : Vector3.forward;
        }

        public static T GetOrAddComponent<T>(this Component component) where T : Component
        {
            if (component == null) return null;
            return component.gameObject.GetOrAddComponent<T>();
        }

        public static T GetOrAddComponent<T>(this GameObject go) where T : Component
        {
            if (go == null) return null;
            var existing = go.GetComponent<T>();
            return existing != null ? existing : go.AddComponent<T>();
        }

        public static void SetLayerRecursively(this GameObject root, int layer)
        {
            if (root == null || layer < 0) return;
            var transforms = root.GetComponentsInChildren<Transform>(true);
            for (var i = 0; i < transforms.Length; i++)
            {
                transforms[i].gameObject.layer = layer;
            }
        }

        public static void SetTagRecursively(this GameObject root, string tag)
        {
            if (root == null || string.IsNullOrEmpty(tag)) return;
            var transforms = root.GetComponentsInChildren<Transform>(true);
            for (var i = 0; i < transforms.Length; i++)
            {
                transforms[i].gameObject.tag = tag;
            }
        }

        public static void DestroyAllColliders(this Transform root, bool immediate = false)
        {
            if (root == null) return;
            var colliders = root.GetComponentsInChildren<Collider>(true);
            for (var i = 0; i < colliders.Length; i++)
            {
                var col = colliders[i];
                if (col == null) continue;
                if (immediate)
                {
                    Object.DestroyImmediate(col);
                }
                else
                {
                    Object.Destroy(col);
                }
            }
        }

        public static void SetVisible(this CanvasGroup cg, bool visible, bool blocksRaycasts = true)
        {
            if (cg == null) return;
            cg.alpha = visible ? 1f : 0f;
            cg.interactable = visible;
            cg.blocksRaycasts = visible && blocksRaycasts;
        }
    }
}
