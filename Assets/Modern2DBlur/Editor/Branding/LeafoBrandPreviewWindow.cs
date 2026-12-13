using UnityEditor;
using UnityEngine;

namespace Leafo.Modern2DBlurs.EditorBranding
{
    internal sealed class LeafoBrandPreviewWindow : EditorWindow
    {
        
        static void Open()
        {
            var window = GetWindow<LeafoBrandPreviewWindow>(true, "Blur Header");
            window.minSize = new Vector2(310, 300);
            window.maxSize = new Vector2(1100, 900);
            window.position = new Rect(window.position.x, window.position.y, 860f, 330f);
            window.Show();
        }
        void OnGUI()
        {
            EditorGUILayout.LabelField("Full - Variant 1", EditorStyles.boldLabel);
            LeafoBrandHeader.Draw("Modern 2D Background Blurs");
            GUILayout.Space(15);
            EditorGUILayout.LabelField("Compact - auto for narrow Inspectors", EditorStyles.boldLabel);
            LeafoBrandHeader.Draw("Modern 2D Background Blurs", compact: true);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Select Header Settings"))
                Selection.activeObject = LeafoBrandHeader.SettingsAsset;
        }
    }
}
