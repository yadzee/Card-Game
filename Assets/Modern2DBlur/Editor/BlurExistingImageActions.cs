using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Leafo.Modern2DBlurs.EditorTools
{
    internal static class BlurExistingImageActions
    {
        [MenuItem("CONTEXT/Image/Modern 2D Blurs/Blur This Artwork")]
        static void Artwork(MenuCommand command) => SetUp(command,BlurQuickAction.UIArtwork);
        [MenuItem("CONTEXT/Image/Modern 2D Blurs/Use This Image as Frosted Glass")]
        static void Glass(MenuCommand command) => SetUp(command,BlurQuickAction.UIPanel);
        static void SetUp(MenuCommand command,BlurQuickAction action)
        {
            var image = (Image)command.context;
            if (!BlurSetupActions.TryApply(action,null,image.gameObject,out _,out string message))
                EditorUtility.DisplayDialog("Blur setup", message ?? "Check camera and renderer settings.", "OK");
        }
        [MenuItem("CONTEXT/Image/Modern 2D Blurs/Blur This Artwork",true)]
        [MenuItem("CONTEXT/Image/Modern 2D Blurs/Use This Image as Frosted Glass",true)]
        static bool CanApply(MenuCommand command) => CanModify(command.context as Image);

        internal static bool CanModify(Image image)
        {
            return image && image.gameObject.scene.IsValid() && !EditorUtility.IsPersistent(image) &&
                image.material && image.material.shader == Graphic.defaultGraphicMaterial.shader;
        }
        internal static ModernBlurImageEffect Apply(Image image,BlurImageMode mode,Camera source = null)
        {
            if (!CanModify(image)) return null;
            var effect = image.GetComponent<ModernBlurImageEffect>();
            if (!effect) effect = Undo.AddComponent<ModernBlurImageEffect>(image.gameObject);
            Undo.RecordObject(effect,"Set Image blur");
            effect.mode = mode;
            if (effect.radius <= 0) effect.radius = 6;
            if (mode == BlurImageMode.BackdropGlass && effect.opacity <= 0) effect.opacity = 1;
            effect.enabled = true;
            if (source && source.gameObject.scene == image.gameObject.scene) effect.sourceCamera = source;
            effect.Refresh();
            PrefabUtility.RecordPrefabInstancePropertyModifications(effect);
            EditorUtility.SetDirty(effect);
            BlurEditorUI.RepaintViews();
            return effect;
        }
        internal static Component AddGlass(RectTransform target, Camera source = null)
        {
            if (!target || !target.gameObject.scene.IsValid() || EditorUtility.IsPersistent(target)) return null;
            if (target.TryGetComponent(out Image image)) return Apply(image,BlurImageMode.BackdropGlass,source);
            if (target.TryGetComponent(out ModernBlurPanel existing)) return Configure(existing,source);
            // A Graphic on this otherwise empty container draws before all children,
            // including prefab-inherited ones. No hierarchy or layout reordering is needed.
            if (target.GetComponent<Graphic>()) return null;
            if (!target.GetComponent<CanvasRenderer>()) Undo.AddComponent<CanvasRenderer>(target.gameObject);
            var panel = Undo.AddComponent<ModernBlurPanel>(target.gameObject);
            Undo.RecordObject(panel,"Configure glass behind contents");
            panel.raycastTarget = false;
            if (source && source.gameObject.scene == target.gameObject.scene) panel.sourceCamera = source;
            PrefabUtility.RecordPrefabInstancePropertyModifications(panel);
            EditorUtility.SetDirty(panel);
            BlurEditorUI.RepaintViews();
            return panel;
        }
        static ModernBlurPanel Configure(ModernBlurPanel panel,Camera source)
        {
            Undo.RecordObject(panel, "Set up UI blur");
            panel.enabled = true;
            if (panel.radius <= 0) panel.radius = 6;
            if (panel.opacity <= 0) panel.opacity = 1;
            if (source && source.gameObject.scene == panel.gameObject.scene && panel.sourceCamera != source)
            {
                panel.sourceCamera = source;
            }
            BlurSetup.Mark(panel);
            return panel;
        }
    }
}
