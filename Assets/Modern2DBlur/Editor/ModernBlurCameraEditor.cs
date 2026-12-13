using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Leafo.Modern2DBlurs.EditorTools
{
    [CustomEditor(typeof(ModernBlurCamera)), CanEditMultipleObjects]
    internal sealed class ModernBlurCameraEditor : Editor
    {
        static readonly int[] Factors = { 1, 2, 4, 8 };
        static readonly string[] FactorLabels = { "Full", "Half", "Quarter", "Eighth" };
        SerializedProperty settings;
        double nextStatus;
        ScriptableRendererData rendererData;
        bool installed;

        void OnEnable()
        {
            settings = serializedObject.FindProperty("settings");
        }

        SerializedProperty Property(string name) => settings.FindPropertyRelative(name);
        void Field(string name)
        {
            var property = Property(name);
            if (property != null) EditorGUILayout.PropertyField(property, true);
        }

        void SectionEnd() => GUILayout.Space(6);

        public override bool RequiresConstantRepaint()
            => Application.isPlaying && EditorPrefs.GetBool("Leafo.Modern2DBlurs.Foldout.preview", false);

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            BlurEditorUI.Header("Modern Blur Camera", "Fullscreen blur and camera motion only.");
            var camera = ((ModernBlurCamera)target).GetComponent<Camera>();
            if (EditorApplication.timeSinceStartup >= nextStatus)
            {
                nextStatus = EditorApplication.timeSinceStartup + .6;
                rendererData = BlurSetup.GetRendererData(camera);
                var feature = BlurSetup.FindFeature(rendererData);
                installed = feature && feature.isActive;
            }
            if (!installed)
            {
                EditorGUILayout.HelpBox(rendererData ? "This camera's renderer needs the Modern Blur Renderer Feature." : "Choose a Universal Render Pipeline in Graphics or Quality Settings.", MessageType.Warning);
                using (new EditorGUI.DisabledScope(!rendererData || targets.Length > 1 || Application.isPlaying))
                    if (GUILayout.Button("Set Up This Camera and Renderer"))
                    {
                        BlurSetup.Configure(camera);
                        nextStatus = 0;
                    }
            }

            if (BlurEditorUI.Section("output", "Fullscreen", true))
            {
                using var card = BlurEditorUI.Body();
                EditorGUILayout.PropertyField(Property("global"), new GUIContent("Blur entire frame"));
                BlurEditorUI.Lens(serializedObject,"settings.",false);
                if (Property("global").boolValue || Property("global").hasMultipleDifferentValues) Field("mix");
                SectionEnd();
            }
            if (BlurEditorUI.Section("motion", "Motion and animation", false))
            {
                using var card = BlurEditorUI.Body();
                Field("reactToCamera");
                if (Property("reactToCamera").boolValue || Property("reactToCamera").hasMultipleDifferentValues)
                {
                    Field("motionGain"); Field("motionSmoothing"); Field("cutDistance");
                }
                EditorGUILayout.HelpBox("For a pause menu, start with Mix at zero. Bind ShowGlobal(float) and HideGlobal(float) to your open and close events. The value is the fade duration in seconds.", MessageType.Info);
                Field("pulse");
                if (Property("pulse").boolValue || Property("pulse").hasMultipleDifferentValues)
                {
                    Field("pulseAmount"); Field("pulseFrequency");
                }
                SectionEnd();
            }
            if (BlurEditorUI.Section("sampling", "Resolution and pixel art", false))
            {
                using var card = BlurEditorUI.Body();
                var factor = Property("downsample");
                EditorGUI.showMixedValue = factor.hasMultipleDifferentValues;
                EditorGUI.BeginChangeCheck();
                int value = EditorGUILayout.IntPopup("Buffer resolution", factor.intValue, FactorLabels, Factors);
                if (EditorGUI.EndChangeCheck()) factor.intValue = value;
                EditorGUI.showMixedValue = false;
                Field("pixelArt");
                if (Property("pixelArt").boolValue || Property("pixelArt").hasMultipleDifferentValues) Field("pixelHeight");
                SectionEnd();
            }
            if (targets.Length == 1 && BlurEditorUI.Section("preview", "Preview", false))
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty("scenePreview"),
                    new GUIContent("Show in Scene View", "Draw fullscreen and local blur while editing. Scene View uses the active URP default renderer."));
                if (serializedObject.FindProperty("scenePreview").boolValue && !BlurSceneViewPreview.IsReady)
                {
                    EditorGUILayout.HelpBox("Scene View uses the URP default renderer. Enable Modern Blur Renderer Feature there to preview fullscreen blur and local zones.", MessageType.Warning);
                    if (GUILayout.Button("Enable Blur on Scene View Renderer"))
                        BlurSceneViewPreview.SetUpRenderer();
                }
                bool animatePreview = EditorPrefs.GetBool("Leafo.Modern2DBlurs.SceneView.Animate", false);
                bool nextAnimatePreview = GUILayout.Toggle(animatePreview, "Animate Shader Preview", "Button");
                if (nextAnimatePreview != animatePreview)
                {
                    EditorPrefs.SetBool("Leafo.Modern2DBlurs.SceneView.Animate", nextAnimatePreview);
                    SceneView.RepaintAll();
                }
                var buffer = ModernBlurRendererFeature.GetBackground(camera);
                if (buffer)
                {
                    float aspect = buffer.width / (float)Mathf.Max(1, buffer.height);
                    float height = Mathf.Clamp((EditorGUIUtility.currentViewWidth - 42f) / aspect, 40f, 145f);
                    Rect preview = GUILayoutUtility.GetRect(1f, height, GUILayout.ExpandWidth(true));
                    EditorGUI.DrawRect(preview, new Color(.09f, .10f, .095f));
                    EditorGUI.DrawPreviewTexture(preview, buffer, null, ScaleMode.ScaleToFit);
                    EditorGUILayout.LabelField($"{buffer.width} × {buffer.height}   /   before glass tint", EditorStyles.miniLabel);
                }
                else EditorGUILayout.HelpBox("Render Game view with fullscreen blur or a local blur active to preview the captured image.", MessageType.Info);
            }
            if (serializedObject.ApplyModifiedProperties()) BlurEditorUI.RepaintViews();
            BlurEditorUI.Guide("Blur the whole screen");
        }
    }
}
