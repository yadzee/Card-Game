using UnityEditor;
using UnityEngine;

namespace Leafo.Modern2DBlurs.EditorTools
{
    static class BlurCreateMenu
    {
        [MenuItem("GameObject/UI/Modern Blur Panel", false, 2050)]
        static void Panel(MenuCommand command) => Apply(BlurQuickAction.UIPanel, command);

        [MenuItem("GameObject/UI/Modern Blur Image", false, 2051)]
        static void Image(MenuCommand command) => Apply(BlurQuickAction.UIArtwork, command);

        [MenuItem("GameObject/2D Object/Modern Blur Zone", false, 35)]
        static void Zone(MenuCommand command) => Apply(BlurQuickAction.LocalZone, command);

        [MenuItem("GameObject/2D Object/Modern Sorted Glass Pane", false, 36)]
        static void WorldGlass(MenuCommand command) => Apply(BlurQuickAction.SortedWorldGlass,command);

        static void Apply(BlurQuickAction action, MenuCommand command)
        {
            var target = command.context as GameObject;
            if (!target) target = Selection.activeGameObject;
            if (BlurSetupActions.TryApply(action, null, target, out GameObject result, out string why, createNew: true))
                Selection.activeGameObject = result;
            else EditorUtility.DisplayDialog("Blur setup", why ?? "Check camera and renderer settings.", "OK");
        }
    }
}
