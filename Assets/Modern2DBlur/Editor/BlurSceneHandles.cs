using UnityEngine;
using Leafo.Modern2DBlurs.SceneEditing;

namespace Leafo.Modern2DBlurs.EditorTools
{
    internal static class BlurSceneHandles
    {
        internal static void TriangleCap(int id, Vector3 p, Quaternion rotation, float size, EventType e) =>
            Triangle.Cap(id, p, rotation, size, e);
        internal static void GetTriangle(Vector2 center, Vector2 direction, float size, out Vector2 tip, out Vector2 left, out Vector2 right) =>
            Triangle.GetTriangle(center, direction, size, out tip, out left, out right);
        internal static float DistanceToTriangle(Vector2 point, Vector2 tip, Vector2 left, Vector2 right) =>
            Triangle.DistanceToTriangle(point, tip, left, right);
    }
}
