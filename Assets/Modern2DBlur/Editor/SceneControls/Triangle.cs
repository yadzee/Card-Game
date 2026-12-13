using UnityEditor;
using UnityEngine;

namespace Leafo.Modern2DBlurs.SceneEditing
{
    public static class Triangle
    {
        static readonly Vector3[] vertices = new Vector3[3];

        // Offset the pick target, not the edited edge. This separates all four tips on small props.
        public static Vector3 SlideEdge(Vector3 edge, Vector3 direction)
        {
            float unit = HandleUtility.GetHandleSize(edge);
            Vector3 offset = direction * (.14f * unit);
            if (Event.current.type == EventType.Repaint) Handles.DrawLine(edge, edge + offset);
            return Handles.Slider(edge + offset, direction, .07f * unit, Cap, 0f) - offset;
        }

        public static void Cap(int id, Vector3 position, Quaternion rotation, float size, EventType eventType)
        {
            if (eventType != EventType.Repaint && eventType != EventType.Layout && eventType != EventType.MouseMove) return;
            Camera camera = Camera.current;
            if (!camera && SceneView.currentDrawingSceneView) camera = SceneView.currentDrawingSceneView.camera;
            if (!camera || camera.WorldToScreenPoint(position).z <= 0f) return;

            Vector2 center = HandleUtility.WorldToGUIPoint(position);
            Vector2 direction = HandleUtility.WorldToGUIPoint(position + rotation * Vector3.forward * size) - center;
            if (direction.sqrMagnitude < .0001f) return;
            GetTriangle(center, direction, 7f, out var tip, out var left, out var right);

            if (eventType != EventType.Repaint)
            {
                HandleUtility.AddControl(id, DistanceToTriangle(Event.current.mousePosition, tip, left, right));
                return;
            }

            // Put the screen-facing triangle at the handle's depth, including in perspective views.
            Plane plane = new Plane(camera.transform.forward, position);
            vertices[0] = OnPlane(tip, plane);
            vertices[1] = OnPlane(left, plane);
            vertices[2] = OnPlane(right, plane);
            Color tint = GUIUtility.hotControl == id ? Handles.selectedColor :
                (GUIUtility.hotControl == 0 && HandleUtility.nearestControl == id ? Handles.preselectionColor : Handles.color);
            using (new Handles.DrawingScope(tint)) Handles.DrawAAConvexPolygon(vertices);
        }

        public static void GetTriangle(Vector2 center, Vector2 direction, float size,
            out Vector2 tip, out Vector2 left, out Vector2 right)
        {
            Vector2 forward = direction.normalized * size;
            Vector2 across = new Vector2(-forward.y, forward.x) * .8f;
            Vector2 baseCenter = center - forward * .65f;
            tip = center + forward;
            left = baseCenter + across;
            right = baseCenter - across;
        }

        static Vector3 OnPlane(Vector2 point, Plane plane)
        {
            Ray ray = HandleUtility.GUIPointToWorldRay(point);
            plane.Raycast(ray, out float distance);
            return ray.GetPoint(distance);
        }

        public static float DistanceToTriangle(Vector2 point, Vector2 tip, Vector2 left, Vector2 right)
        {
            if (Side(tip, left, point) >= 0f && Side(left, right, point) >= 0f && Side(right, tip, point) >= 0f)
                return 0f;

            float a = HandleUtility.DistancePointToLineSegment(point, tip, left);
            float b = HandleUtility.DistancePointToLineSegment(point, left, right);
            float c = HandleUtility.DistancePointToLineSegment(point, right, tip);
            return Mathf.Min(a, Mathf.Min(b, c));
        }

        static float Side(Vector2 a, Vector2 b, Vector2 point)
        {
            return (b.x - a.x) * (point.y - a.y) - (b.y - a.y) * (point.x - a.x);
        }
    }
}
