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
            EditorGUILayout.LabelField("Temporary Sequence Debug", EditorStyles.boldLabel);

            using (new EditorGUI.DisabledScope(!Application.isPlaying))
            {
                var sequence = (LastChanceDefeatSequence)target;

                if (GUILayout.Button("Preview Growth + Spring + Memorial Card"))
                    sequence.PreviewCardGrowthAndMemorial();

                if (GUILayout.Button("Preview Spring Shrink Only"))
                    sequence.PreviewCardShrinkOnly();

                if (GUILayout.Button("Preview Flight Only"))
                    sequence.PreviewCardFlightOnly();

                if (GUILayout.Button("Replay Last Chance Card Sequence"))
                    sequence.ReplayLastChanceCardSequence();

                if (GUILayout.Button("Restart Scene"))
                    sequence.DebugRestartScene();
            }

            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox(
                    "Enter Play Mode to use these temporary controls. They skip the combat intro and replay the selected card segment.",
                    MessageType.Info
                );
            }
        }
    }
}
