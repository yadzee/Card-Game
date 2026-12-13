using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Leafo.Modern2DBlurs.EditorTools
{
    internal sealed class BlurSharedLensGUI
    {
        public void Draw(Component surface, Camera assignedCamera = null)
        {
            if (!surface || !BlurEditorUI.Section("capture-status", "Scene capture", false)) return;
            using var card = BlurEditorUI.Body();
            Camera camera = assignedCamera;
            if (!camera) camera = BlurSetupActions.ResolveCamera(surface.gameObject, out _);
            if (!camera)
            {
                EditorGUILayout.HelpBox("Assign a scene camera to capture the background.", MessageType.Info);
                return;
            }
            var data = BlurSetup.GetRendererData(camera);
            var feature = BlurSetup.FindFeature(data);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("Source camera", camera.name);
                if (GUILayout.Button("Select", GUILayout.Width(56))) Selection.activeGameObject = camera.gameObject;
            }
            if (!feature || !feature.isActive)
            {
                EditorGUILayout.HelpBox("Add Modern Blur Renderer Feature to the camera's URP renderer. A Modern Blur Camera component is not required.", MessageType.Info);
                using (new EditorGUI.DisabledScope(!data || Application.isPlaying))
                    if (GUILayout.Button("Enable Renderer Feature"))
                    {
                        if (!BlurSetup.TryInstallFeature(data, out string error))
                            EditorUtility.DisplayDialog("Blur renderer", error, "OK");
                    }
                return;
            }
            if (surface.TryGetComponent<Graphic>(out var graphic) && graphic.canvas)
            {
                var route = CameraCanvasBlur.GetSource(graphic,camera,out _);
                if (route == CameraCanvasSource.Unavailable)
                    EditorGUILayout.HelpBox("The Canvas is outside the capture boundary. Use Screen Space Overlay or draw the Canvas after the background Sorting Layers.", MessageType.Warning);
                else if (route == CameraCanvasSource.ForwardEarly)
                    EditorGUILayout.HelpBox("This Canvas uses an early capture. Without an explicit capture boundary, transparent sprites drawn later are not included; opaque scenery is available.", MessageType.Info);
                else
                    EditorGUILayout.LabelField("Capture", route == CameraCanvasSource.SortingLayer ? "2D Sorting Layer" : "Scene color");
            }
        }
    }
}
