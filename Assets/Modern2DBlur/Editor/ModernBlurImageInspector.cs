using UnityEditor;
using UnityEditor.UI;
using UnityEngine;

namespace Leafo.Modern2DBlurs.EditorTools
{
    [CanEditMultipleObjects, CustomEditor(typeof(ModernBlurImage))]
    sealed class ModernBlurImageInspector : GraphicEditor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            BlurEditorUI.Header("Modern Blur Image", "Soften an individual sprite on a Canvas.");
            EditorGUILayout.PropertyField(serializedObject.FindProperty("sprite"),new GUIContent("Source Image"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("preserveAspect"));
            BlurEditorUI.Lens(serializedObject,"",true);
            if (BlurEditorUI.Section("image.graphics","Graphic and interaction",false))
            {
                AppearanceControlsGUI();
                RaycastControlsGUI();
                MaskableControlsGUI();
            }
            if (serializedObject.ApplyModifiedProperties()) BlurEditorUI.RepaintViews();
            BlurEditorUI.Guide("Individual UI graphics");
        }
    }
}
