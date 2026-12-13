using Leafo.Modern2DBlurs.SceneEditing;
using UnityEditor;
using UnityEngine;
using static Leafo.Modern2DBlurs.SceneEditing.FxSceneControls;

namespace Leafo.Modern2DBlurs.EditorTools
{
    [InitializeOnLoad]
    internal static class BlurSelectionControls
    {
        static BlurSelectionControls()
        {
            Register<ModernBlurSprite>("Modern Blur Sprite", s =>
            {
                bool cached = false;
                foreach (ModernBlurSprite sprite in s.targetObjects) cached |= sprite.HasCachedSprite;
                using (new EditorGUI.DisabledScope(cached)) Lens(s);
                if (cached) EditorGUILayout.HelpBox("Restore Source Sprite in the Inspector to edit saved blur.", MessageType.Info);
            });
            Register<ModernBlurZone>("Modern Blur Zone", s => { Field(s,"opacity","Opacity"); Field(s,"feather","Edge softness"); });
            Register<ModernBlurImage>("Modern Blur Image", Lens);
            Register<ModernBlurPanel>("Modern Blur Panel", Glass);
            Register<ModernBlurImageEffect>("Modern Blur Image Effect", s =>
            {
                var mode = s.FindProperty("mode");
                if (mode.hasMultipleDifferentValues || mode.enumValueIndex == (int)BlurImageMode.Artwork) Lens(s);
                if (mode.hasMultipleDifferentValues || mode.enumValueIndex == (int)BlurImageMode.BackdropGlass) Glass(s);
            });
        }

        static void Glass(SerializedObject s)
        {
            Field(s,"opacity","Opacity"); Field(s,"tintStrength","Tint strength");
        }

        static void Lens(SerializedObject s)
        {
            Field(s,"radius","Radius (px)");
            var algorithm = s.FindProperty("algorithm");
            if (algorithm.hasMultipleDifferentValues)
            {
                Field(s,"direction","Direction"); Field(s,"look.radialSharpCenter","Sharp center");
                Field(s,"look.bokehHighlightGain","Highlight gain"); Field(s,"look.stretch","Stretch X");
                return;
            }
            switch ((BlurAlgorithm)algorithm.enumValueIndex)
            {
                case BlurAlgorithm.Directional:
                    var p = s.FindProperty("direction");
                    var v = p.vector2Value;
                    EditorGUI.showMixedValue = p.hasMultipleDifferentValues;
                    EditorGUI.BeginChangeCheck();
                    float angle = EditorGUILayout.Slider("Direction (°)", Mathf.Atan2(v.y,v.x)*Mathf.Rad2Deg,-180f,180f);
                    if (EditorGUI.EndChangeCheck())
                    {
                        float a = angle * Mathf.Deg2Rad;
                        p.vector2Value = new Vector2(Mathf.Cos(a),Mathf.Sin(a)) * (v.sqrMagnitude > 1e-8f ? v.magnitude : 1f);
                    }
                    EditorGUI.showMixedValue = false;
                    break;
                case BlurAlgorithm.Radial: Field(s,"look.radialSharpCenter","Sharp center"); break;
                case BlurAlgorithm.Bokeh: Field(s,"look.bokehHighlightGain","Highlight gain"); break;
                default: Field(s,"look.stretch","Stretch X"); break;
            }
        }
    }
}
