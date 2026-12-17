using UI;
using UnityEditor;
using UnityEngine;

namespace GameEditor
{
    [CustomEditor(typeof(LastChanceDefeatSequence))]
    public sealed class LastChanceDefeatSequenceEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Temporary Preview", EditorStyles.boldLabel);

            using (new EditorGUI.DisabledScope(!Application.isPlaying))
            {
                if (GUILayout.Button("Preview Card Flight"))
                    ((LastChanceDefeatSequence)target).PreviewCardFlightOnly();
            }

            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox(
                    "Enter Play Mode, then click this button to preview only the card flight.",
                    MessageType.Info
                );
            }
        }
    }
}
