using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Leafo.Modern2DBlurs.EditorTools
{
    [InitializeOnLoad]
    internal static class BlurSceneViewPreview
    {
        const string Root = "Tools/Leafo FX/Blur/Scene View/";
        const string AnimateKey = "Leafo.Modern2DBlurs.SceneView.Animate";
        static double nextRepaint;

        static BlurSceneViewPreview()
        {
            EditorApplication.update += Update;
        }

        internal static ScriptableRendererData RendererData => BlurSetup.GetSceneViewRendererData();

        internal static bool IsReady
        {
            get
            {
                var feature = BlurSetup.FindFeature(RendererData);
                return feature && feature.isActive;
            }
        }

        internal static void SetUpRenderer()
        {
            var data = RendererData;
            if (!data)
            {
                EditorUtility.DisplayDialog("Scene View Blur", "The active URP asset has no editable default renderer. Select a URP asset in Graphics / Quality Settings first.", "OK");
                return;
            }
            if (!BlurSetup.TryInstallFeature(data, out string reason))
            {
                EditorUtility.DisplayDialog("Scene View Blur", reason ?? "Could not install the Blur Renderer Feature.", "OK");
                return;
            }
            BlurEditorUI.RepaintViews();
        }

        [MenuItem(Root + "Set Up Camera Blur", false, 40)]
        static void CameraBlur() => SetUp(BlurQuickAction.Global);

        [MenuItem(Root + "Set Up UI Blur", false, 41)]
        static void UIBlur() => SetUp(BlurQuickAction.UIPanel);

        [MenuItem(Root + "Set Up Object Blur", false, 42)]
        static void ObjectBlur() => SetUp(BlurQuickAction.Sprite);

        [MenuItem(Root + "Set Up Camera Blur", true)]
        [MenuItem(Root + "Set Up UI Blur", true)]
        static bool CanSetUp() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem(Root + "Set Up Object Blur", true)]
        static bool CanSetUpObject() => CanSetUp() && Selection.activeGameObject &&
            Selection.activeGameObject.TryGetComponent<SpriteRenderer>(out _);

        static void SetUp(BlurQuickAction action)
        {
            var selected = Selection.activeGameObject;
            Camera source = null;
            if (action == BlurQuickAction.UIPanel && selected && selected.TryGetComponent(out source))
                selected = null;
            if (BlurSetupActions.TryApply(action, source, selected,
                out var result, out var message, reviewCanvasChanges: true))
                Selection.activeGameObject = result;
            else if (!string.IsNullOrEmpty(message))
                EditorUtility.DisplayDialog("Blur setup", message, "OK");
        }

        static void Update()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                !EditorPrefs.GetBool(AnimateKey, false) ||
                EditorApplication.timeSinceStartup < nextRepaint) return;
            nextRepaint = EditorApplication.timeSinceStartup + 1.0 / 24.0;
            // Only animated shader values are driven in edit mode. We do not mutate
            // transforms or serialized sprite data just to simulate demo scripts.
            if (!IsReady) return;
            if (ModernBlurCamera.HasAnimatedScenePreview)
                SceneView.RepaintAll();
        }
    }
}
