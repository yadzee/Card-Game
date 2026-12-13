using UnityEditor;
using UnityEngine;

namespace Leafo.Modern2DBlurs.EditorTools
{
    [InitializeOnLoad]
    internal static class BlurEditorUI
    {

        static GUIStyle sectionLabel, body;
        static Texture2D cardColor;
        static bool lastProSkin;

        static BlurEditorUI()
        {
            AssemblyReloadEvents.beforeAssemblyReload += ReleaseSkin;
            EditorApplication.quitting += ReleaseSkin;
        }

        static void ReleaseSkin()
        {
            if (cardColor) Object.DestroyImmediate(cardColor);
            cardColor = null;
            body = sectionLabel = null;
        }

        internal static EditorGUILayout.VerticalScope Body()
        {
            if (body == null)
            {
                cardColor = new Texture2D(1,1) { hideFlags = HideFlags.HideAndDontSave };
                cardColor.SetPixel(0,0,EditorGUIUtility.isProSkin ? new Color(.16f,.16f,.16f) : new Color(.86f,.875f,.86f));
                cardColor.Apply(false,true);
                body = new GUIStyle(EditorStyles.helpBox) { padding = new RectOffset(8,8,5,6), margin = new RectOffset(0,0,0,5) };
                body.normal.background = cardColor;
            }
            return new EditorGUILayout.VerticalScope(body);
        }


        internal static void Header(string heading, string description)
        {
            if (lastProSkin != EditorGUIUtility.isProSkin) { ReleaseSkin(); lastProSkin = EditorGUIUtility.isProSkin; }
            // Explanatory copy belongs in the tooltip, not in a banner above every selection.
            if (!heading.Contains("Documentation"))
                Leafo.Modern2DBlurs.EditorBranding.LeafoBrandHeader.Draw("Modern 2D Background Blurs");
            EditorGUILayout.LabelField(new GUIContent(heading, description), EditorStyles.boldLabel);
            GUILayout.Space(2);
        }

        internal static bool Section(string key, string label, bool initial = true)
        {
            string pref = "Leafo.Modern2DBlurs.Foldout." + key;
            bool open = EditorPrefs.GetBool(pref,initial);
            Rect r = GUILayoutUtility.GetRect(0,25,GUILayout.ExpandWidth(true));
            bool dark = EditorGUIUtility.isProSkin;
            bool hover = r.Contains(Event.current.mousePosition);
            EditorGUI.DrawRect(r,dark ? (hover ? new Color(.205f,.215f,.205f) : new Color(.18f,.185f,.18f))
                                      : (hover ? new Color(.77f,.81f,.77f) : new Color(.81f,.84f,.81f)));
            EditorGUI.DrawRect(new Rect(r.x,r.y,3,r.height),new Color(.31f,.43f,.33f));
            EditorGUI.DrawRect(new Rect(r.x+3,r.yMax-1,r.width-3,1),new Color(.43f,.62f,.46f,.28f));
            Rect toggle = r; toggle.xMin += 16;
            sectionLabel ??= new GUIStyle(EditorStyles.foldout) { fontStyle = FontStyle.Bold };
            bool next = EditorGUI.Foldout(toggle,open,new GUIContent(label),true,sectionLabel);
            if (next != open) EditorPrefs.SetBool(pref,next);
            if (next) GUILayout.Space(3);
            return next;
        }

        internal static void Lens(SerializedObject data, string prefix, bool artwork)
        {
            SerializedProperty P(string name) => data.FindProperty(prefix + name);
            var algorithm = P("algorithm");
            var look = P("look");
            EditorGUILayout.PropertyField(algorithm,new GUIContent("Blur Type", "Gaussian, Dual Kawase, Directional, Radial or Bokeh."));
            EditorGUILayout.PropertyField(P("radius"),new GUIContent("Blur Radius", artwork ? "Softness in the source sprite's pixels. A larger radius spreads farther outside its original bounds." : "Softness in output screen pixels. Increase for a wider blur."));
            bool Is(BlurAlgorithm a) => algorithm.hasMultipleDifferentValues || algorithm.enumValueIndex == (int)a;
            if (Is(BlurAlgorithm.Directional)) EditorGUILayout.PropertyField(P("direction"));
            if (Is(BlurAlgorithm.Radial))
            {
                EditorGUILayout.PropertyField(P("radialCenter"),new GUIContent("Blur Center", "Normalized center of the radial zoom effect."));
                EditorGUILayout.PropertyField(look.FindPropertyRelative("radialSharpCenter"),new GUIContent("Sharp center","Size of the central region kept sharp."));
            }
            EditorGUILayout.PropertyField(look.FindPropertyRelative("quality"),new GUIContent("Filter Quality", "Performance uses fewer samples. High improves smoothness but costs more GPU time."));
            if (Is(BlurAlgorithm.Gaussian) || Is(BlurAlgorithm.DualKawase) || Is(BlurAlgorithm.Bokeh))
                EditorGUILayout.PropertyField(look.FindPropertyRelative("stretch"),new GUIContent("Blur Shape", "1 is round. Above 1 spreads more horizontally; below 1 spreads more vertically."));
            if (!Is(BlurAlgorithm.Bokeh)) return;
            EditorGUILayout.PropertyField(look.FindPropertyRelative("aperture"));
            EditorGUILayout.PropertyField(look.FindPropertyRelative("bokehThreshold"),new GUIContent("Highlight threshold","Brightness threshold in scene-linear units. Values above one require HDR input."));
            EditorGUILayout.PropertyField(look.FindPropertyRelative("bokehHighlightGain"),new GUIContent("Highlight gain"));
            if (!artwork && data.targetObjects.Length == 1 && data.targetObject is ModernBlurCamera controller &&
                look.FindPropertyRelative("bokehThreshold").floatValue >= 1 && controller.TryGetComponent<Camera>(out var camera))
            {
                var pipeline = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
                if (pipeline && !pipeline.supportsHDR)
                {
                    EditorGUILayout.HelpBox("The active URP asset has HDR disabled. Enable HDR in that asset to retain highlights above 1.",MessageType.Info);
                    if (GUILayout.Button("Select active URP asset",EditorStyles.miniButton)) Selection.activeObject = pipeline;
                }
                else if (!camera.allowHDR && GUILayout.Button("Enable HDR on this camera",EditorStyles.miniButton))
                {
                    Undo.RecordObject(camera,"Enable HDR for Bokeh");
                    camera.allowHDR = true;
                    BlurSetup.Mark(camera);
                    controller.InvalidateCache();
                    RepaintViews();
                }
            }
        }

        internal static void Guide(string topic)
        {
            GUILayout.Space(5);
            if (GUILayout.Button("Open Documentation",EditorStyles.miniButton)) BlurDocumentation.OpenTopic(topic);
        }

        internal static void RepaintViews()
        {
            EditorApplication.QueuePlayerLoopUpdate();
            SceneView.RepaintAll();
        }
    }
}
