using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Leafo.Modern2DBlurs.EditorTools
{
    [CustomEditor(typeof(ModernBlurImageEffect)), CanEditMultipleObjects]
    internal sealed class ModernBlurImageEffectEditor : Editor
    {
        readonly BlurSharedLensGUI lens = new BlurSharedLensGUI();
        public override void OnInspectorGUI()
        {
            BlurEditorUI.Header("Modern Blur Image Effect", "Choose whether to blur the artwork or the scene behind it.");
            serializedObject.Update();
            var mode = serializedObject.FindProperty("mode");
            EditorGUILayout.PropertyField(mode);
            bool artwork = mode.enumValueIndex == (int)BlurImageMode.Artwork;
            BlurEditorUI.Lens(serializedObject,"",artwork);
            if (!artwork || mode.hasMultipleDifferentValues)
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty("sourceCamera"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("opacity"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("tintStrength"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("noise"));
                var pixelArt = serializedObject.FindProperty("pixelArt");
                EditorGUILayout.PropertyField(pixelArt, new GUIContent("Pixel Art Grid"));
                if (pixelArt.boolValue || pixelArt.hasMultipleDifferentValues)
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("pixelHeight"), new GUIContent("Grid Height"));
            }
            if (serializedObject.ApplyModifiedProperties())
            {
                foreach (ModernBlurImageEffect e in targets) e.Refresh();
                BlurEditorUI.RepaintViews();
            }
            var effect = (ModernBlurImageEffect)target;
            if (!effect.SupportsCurrentMaterial)
                EditorGUILayout.HelpBox("This Image uses a custom shader. Assign a material using UI/Default to enable the effect.",MessageType.Warning);
            else if (artwork && !effect.GetComponent<Image>().overrideSprite)
                EditorGUILayout.HelpBox("Assign a Source Image on the Image component to blur its artwork.",MessageType.Info);
            if (!artwork && !mode.hasMultipleDifferentValues && targets.Length == 1)
                lens.Draw(effect,effect.sourceCamera);
            BlurEditorUI.Guide(artwork ? "Individual UI graphics" : "Frosted panel");
        }
    }
}
