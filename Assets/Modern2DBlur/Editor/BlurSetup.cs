using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Leafo.Modern2DBlurs.EditorTools
{
    internal static class BlurSetup
    {
        internal const string Menu = "Tools/Leafo FX/Blur/";

        internal static ScriptableRendererData GetSceneViewRendererData()
        {
            var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (!pipeline) return null;

            using var serialized = new SerializedObject(pipeline);
            var renderers = serialized.FindProperty("m_RendererDataList");
            var defaultIndex = serialized.FindProperty("m_DefaultRendererIndex");
            if (renderers == null || defaultIndex == null) return null;

            int index = defaultIndex.intValue;
            if (index < 0 || index >= renderers.arraySize) return null;

            return renderers.GetArrayElementAtIndex(index).objectReferenceValue as ScriptableRendererData;
        }

        internal static ScriptableRendererData GetRendererData(Camera camera)
        {
            var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (!pipeline || !camera) return null;
            using var asset = new SerializedObject(pipeline);
            var list = asset.FindProperty("m_RendererDataList");
            var defaultIndex = asset.FindProperty("m_DefaultRendererIndex");
            if (list == null || defaultIndex == null) return null;
            int index = defaultIndex.intValue;
            if (camera.TryGetComponent<UniversalAdditionalCameraData>(out var additional))
            {
                using var data = new SerializedObject(additional);
                var selection = data.FindProperty("m_RendererIndex");
                if (selection != null && selection.intValue >= 0) index = selection.intValue;
            }
            return index < 0 || index >= list.arraySize ? null :
                list.GetArrayElementAtIndex(index).objectReferenceValue as ScriptableRendererData;
        }

        internal static ModernBlurRendererFeature FindFeature(ScriptableRendererData data)
        {
            if (data)
                foreach (var feature in data.rendererFeatures)
                    if (feature is ModernBlurRendererFeature blur) return blur;
            return null;
        }

        internal static bool CanInstall(ScriptableRendererData data, out string message)
        {
            message = null;
            if (!data) message = "Select a camera with a valid Renderer in the active URP asset. Check Graphics and the active Quality level.";
            else
            {
                int count = 0;
                foreach (var entry in data.rendererFeatures)
                {
                    if (!entry) { message = $"Repair the missing renderer feature on '{data.name}' first."; return false; }
                    if (entry is ModernBlurRendererFeature) count++;
                }
                var feature = FindFeature(data);
                if (count > 1) message = $"'{data.name}' contains duplicate blur features. Keep one in Renderer Features.";
                else if ((!feature || !feature.isActive) && (!AssetDatabase.GetAssetPath(data).StartsWith("Assets/", StringComparison.Ordinal) || !AssetDatabase.IsOpenForEdit(data)))
                    message = $"'{data.name}' needs the blur feature and is read-only. Assign an editable renderer under Assets to this camera.";
            }
            return message == null;
        }

        // Standalone installer for tools working directly on Renderer Data. Scene workflows call
        // InstallPending and commit the data only after every scene edit has succeeded.
        internal static bool TryInstallFeature(ScriptableRendererData data, out string message)
        {
            if (!CanInstall(data, out message)) return false;
            var active = FindFeature(data);
            if (active && active.isActive) return true;
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Install blur renderer feature");
            try
            {
                InstallPending(data);
                AssetDatabase.SaveAssetIfDirty(data);
                Undo.CollapseUndoOperations(group);
                return true;
            }
            catch (Exception e)
            {
                RollBack(group, data);
                message = e.Message;
                return false;
            }
        }

        static void InstallPending(ScriptableRendererData data)
        {
            var feature = FindFeature(data);
            if (!feature)
            {
                using var so = new SerializedObject(data);
                var features = so.FindProperty("m_RendererFeatures");
                var ids = so.FindProperty("m_RendererFeatureMap");
                if (features == null || ids == null)
                {
                    throw new InvalidOperationException("Open the Renderer Data in its Inspector and add Modern Blur Renderer Feature.");
                }
                Undo.RegisterCompleteObjectUndo(data, "Add blur renderer feature");
                feature = ScriptableObject.CreateInstance<ModernBlurRendererFeature>();
                feature.name = "Modern 2D Background Blurs";
                try { AssetDatabase.AddObjectToAsset(feature, data); }
                catch { UnityEngine.Object.DestroyImmediate(feature, true); throw; }
                Undo.RegisterCreatedObjectUndo(feature, "Create blur renderer feature");
                if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long id) || id == 0)
                    throw new InvalidOperationException("Unity could not assign a local asset ID to the blur renderer feature.");
                int index = features.arraySize;
                if (ids.arraySize != index)
                {
                    ids.arraySize = index;
                    for (int i = 0; i < index; i++)
                    {
                        var existing = features.GetArrayElementAtIndex(i).objectReferenceValue;
                        if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(existing, out string _, out long existingId))
                            throw new InvalidOperationException("Repair the existing renderer feature links before adding the blur feature.");
                        ids.GetArrayElementAtIndex(i).longValue = existingId;
                    }
                }
                features.arraySize = index + 1;
                ids.arraySize = index + 1;
                features.GetArrayElementAtIndex(index).objectReferenceValue = feature;
                ids.GetArrayElementAtIndex(index).longValue = id;
                so.ApplyModifiedProperties();
            }
            if (!feature.isActive)
            {
                Undo.RecordObject(feature, "Enable blur renderer feature");
                feature.SetActive(true);
            }
            EditorUtility.SetDirty(feature);
            data.SetDirty();
            EditorUtility.SetDirty(data);
        }

        internal static void RollBack(int group, ScriptableRendererData changed)
        {
            Undo.RevertAllDownToGroup(group);
            if (!changed) return;
            changed.SetDirty();
            EditorUtility.SetDirty(changed);
            AssetDatabase.SaveAssetIfDirty(changed);
        }

        internal static bool PrepareCamera(Camera camera, BlurPreset firstUse, out ModernBlurCamera controller,
            out ScriptableRendererData changed, out string message)
        {
            controller = null;
            changed = null;
            if (!BlurSetupActions.ValidCamera(camera, out message)) return false;
            var data = GetRendererData(camera);
            if (!CanInstall(data, out message)) return false;
            var existing = FindFeature(data);
            if (!existing || !existing.isActive)
            {
                changed = data;
                InstallPending(data);
            }
            if (!camera.TryGetComponent(out controller))
            {
                controller = Undo.AddComponent<ModernBlurCamera>(camera.gameObject);
                if (!controller) throw new InvalidOperationException("Could not add Modern Blur Camera.");
                controller.ApplyPreset(firstUse);
                Mark(controller);
            }
            return true;
        }

        internal static bool TryConfigure(Camera camera, BlurPreset firstUse, out ModernBlurCamera controller, out string message)
        {
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Set up blur camera");
            ScriptableRendererData changed = null;
            try
            {
                if (!PrepareCamera(camera, firstUse, out controller, out changed, out message))
                { RollBack(group, changed); return false; }
                if (changed) AssetDatabase.SaveAssetIfDirty(changed);
                Undo.CollapseUndoOperations(group);
                return true;
            }
            catch (Exception e)
            {
                RollBack(group, changed);
                controller = null;
                message = e.Message;
                return false;
            }
        }

        internal static void Mark(UnityEngine.Object obj)
        {
            PrefabUtility.RecordPrefabInstancePropertyModifications(obj);
            EditorUtility.SetDirty(obj);
        }

        
        static void ConfigureSelected()
        {
            var camera = BlurSetupActions.ResolveCamera(Selection.activeGameObject, out string why);
            if (!camera) { EditorUtility.DisplayDialog("Blur camera", why ?? "Select an active scene camera.", "OK"); return; }
            Configure(camera);
        }

        internal static void Configure(Camera camera)
        {
            if (!TryConfigure(camera, BlurPreset.FrostedGlass, out var blur, out string reason))
            { EditorUtility.DisplayDialog("Blur camera", reason ?? "Check the URP renderer settings.", "OK"); return; }
            Selection.activeGameObject = blur.gameObject;
            BlurEditorUI.RepaintViews();
        }

        
    }
}
