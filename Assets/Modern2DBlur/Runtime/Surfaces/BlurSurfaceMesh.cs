using UnityEngine;

namespace Leafo.Modern2DBlurs
{
    internal static class BlurSurfaceMesh
    {
#if UNITY_EDITOR
        static readonly System.Collections.Generic.List<Object> pending = new System.Collections.Generic.List<Object>();
        static bool reloading;
        static BlurSurfaceMesh()
        {
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += () => { reloading = true; Flush(); };
        }
        static void Flush()
        {
            UnityEditor.EditorApplication.delayCall -= Flush;
            for (int i = 0; i < pending.Count; i++) if (pending[i]) Object.DestroyImmediate(pending[i]);
            pending.Clear();
        }
#endif
        // Use the sprite's actual mesh and paired UVs. This also handles tight,
        // trimmed, rotated and variant atlases without sampling adjacent sprites.
        internal static Mesh Build(Sprite sprite, int padding = 0)
        {
            Vector2[] source = sprite.vertices;
            Vector3[] positions = new Vector3[source.Length];
            Vector2 dimensions = sprite.rect.size + Vector2.one * (padding * 2);
            for (int i = 0; i < source.Length; i++)
            {
                Vector2 px = source[i] * sprite.pixelsPerUnit + sprite.pivot + Vector2.one * padding;
                positions[i] = new Vector3(px.x / dimensions.x - .5f, px.y / dimensions.y - .5f);
            }

            ushort[] indices = sprite.triangles;
            int[] triangles = new int[indices.Length];
            for (int i = 0; i < indices.Length; i++) triangles[i] = indices[i];
            var result = new Mesh { name = "Blur silhouette", hideFlags = HideFlags.HideAndDontSave };
            result.vertices = positions;
            result.uv = sprite.uv;
            result.triangles = triangles;
            return result;
        }

        internal static void Dispose(Object obj)
        {
            if (!obj) return;
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                if (reloading) { Object.DestroyImmediate(obj); return; }
                if (pending.Count == 0) UnityEditor.EditorApplication.delayCall += Flush;
                pending.Add(obj);
                return;
            }
#endif
            Object.Destroy(obj);
        }
    }
}
