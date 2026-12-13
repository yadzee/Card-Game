using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Leafo.Modern2DBlurs.EditorTools
{
    internal static class BlurDemoScenesMenu
    {
        const string Menu = "Tools/Leafo FX/Blur/Demo Scenes/";
        [MenuItem(Menu + "Platformer Blur Scene", false, 10)]
        static void Open0() => Open("13cd343dfdb44a3bbe8afc585b5d17c6");
        [MenuItem(Menu + "Topdown Blur Scene", false, 11)]
        static void Open1() => Open("4730fc6af548471d90ffdda48e810fd7");
        [MenuItem(Menu + "Moving Objects Scene", false, 12)]
        static void Open2() => Open("1a0a47b4e9064e58a8400f0ba7a35224");
        [MenuItem(Menu + "Camera Blur Scene", false, 13)]
        static void Open3() => Open("6644a89cd5764bfeb1eb09a57b605690");
        [MenuItem(Menu + "Blur Types Scene", false, 14)]
        static void Open4() => Open("ceb63e75080640f9b9932d559678614a");
        [MenuItem(Menu + "UI Blur Scene", false, 15)]
        static void Open5() => Open("a0714be737ce489e9acbc8edfab767c0");
        [MenuItem(Menu + "Zones Blur Scene", false, 16)]
        static void Open6() => Open("a9810e08e34748a59e02ab7fc0ef016d");
        static void Open(string guid)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrEmpty(path)) { Debug.LogError("This demo scene was not imported."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(path);
            // Cameras, UI glass, and zones require the URP renderer feature. Offer
            // installation, but never silently modify a customer's renderer asset.
            if (guid == "6644a89cd5764bfeb1eb09a57b605690" ||
                guid == "a0714be737ce489e9acbc8edfab767c0" ||
                guid == "a9810e08e34748a59e02ab7fc0ef016d")
            {
                var camera = Camera.main;
                if (!camera) camera = Object.FindFirstObjectByType<Camera>();
                var renderer = camera ? BlurSetup.GetRendererData(camera) : null;
                if (renderer && (!BlurSetup.FindFeature(renderer) || !BlurSetup.FindFeature(renderer).isActive))
                {
                    if (EditorUtility.DisplayDialog("Enable screen blur",
                        "This scene uses a screen blur pass. Add Modern Blur Renderer Feature to the active URP renderer?",
                        "Add feature", "Not now"))
                    {
                        if (!BlurSetup.TryInstallFeature(renderer, out string message))
                            EditorUtility.DisplayDialog("Renderer setup", message, "OK");
                    }
                }
            }
        }
    }
}
