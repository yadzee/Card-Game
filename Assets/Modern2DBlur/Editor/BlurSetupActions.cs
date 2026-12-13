using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Leafo.Modern2DBlurs.EditorTools
{
    public enum BlurQuickAction { Global, LocalZone, UIPanel, Sprite, LayerDepth, CameraMotion, UIArtwork, PauseFade, SortedWorldGlass }

    // Small editor actions behind GameObject/UI creation and Inspector controls.
    // No generic Quick Setup window or feature launcher is shipped.
    internal static class BlurSetupActions
    {
        static readonly string[] Labels = { "Full screen", "Local world zone", "Glass behind UI", "Selected sprite",
            "Sorting layer depth", "Camera motion", "UI artwork", "Pause menu fade", "Sorted world glass" };

        static bool UsesCamera(BlurQuickAction a) => a == BlurQuickAction.Global || a == BlurQuickAction.LocalZone ||
            a == BlurQuickAction.UIPanel || a == BlurQuickAction.CameraMotion || a == BlurQuickAction.PauseFade || a == BlurQuickAction.SortedWorldGlass;
        static bool IsUI(BlurQuickAction a) => a == BlurQuickAction.UIPanel || a == BlurQuickAction.UIArtwork;
        static bool CurrentStage(GameObject go) => go && go.scene.IsValid() && go.scene.isLoaded &&
            !EditorUtility.IsPersistent(go) && StageUtility.GetStageHandle(go).Equals(StageUtility.GetCurrentStageHandle());

        static Scene ContextScene(GameObject target)
        {
            if (target) return target.scene;
            var prefab = PrefabStageUtility.GetCurrentPrefabStage();
            return prefab != null ? prefab.scene : SceneManager.GetActiveScene();
        }

        internal static bool ValidCamera(Camera camera, out string message)
        {
            message = null;
            if (!camera || !CurrentStage(camera.gameObject) || !camera.isActiveAndEnabled || camera.cameraType != CameraType.Game)
                message = "Choose an enabled Game camera in the current editing stage. For Cinemachine, use the camera with the Brain.";
            return message == null;
        }

        public static Camera ResolveCamera(GameObject context, out string message)
        {
            message = null;
            if (context && !CurrentStage(context)) { message = "Select a scene object in the current editing stage."; return null; }
            Camera explicitSource = null;
            if (context)
            {
                if (context.TryGetComponent<Camera>(out var selected)) explicitSource = selected;
                else if (context.TryGetComponent<ModernBlurPanel>(out var panel)) explicitSource = panel.sourceCamera;
                else if (context.TryGetComponent<ModernBlurImageEffect>(out var image) && image.mode == BlurImageMode.BackdropGlass) explicitSource = image.sourceCamera;
            }
            if (!explicitSource && context && context.transform is RectTransform)
            {
                var canvases = context.GetComponentsInParent<Canvas>(true);
                if (canvases.Length > 0)
                {
                    var root = canvases[canvases.Length - 1];
                    if (root.renderMode == RenderMode.ScreenSpaceCamera && root.worldCamera &&
                        (!root.worldCamera.TryGetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(out var extra) ||
                         extra.renderType == UnityEngine.Rendering.Universal.CameraRenderType.Base))
                        explicitSource = root.worldCamera;
                }
            }
            if (explicitSource) return ValidCamera(explicitSource, out message) ? explicitSource : null;
            var scene = ContextScene(context);
            Camera only = null, main = null;
            int count = 0, mains = 0;
            foreach (var c in StageUtility.GetCurrentStageHandle().FindComponentsOfType<Camera>())
            {
                if (c.gameObject.scene != scene || !c.isActiveAndEnabled || c.cameraType != CameraType.Game) continue;
                only = c;
                count++;
                if (c.CompareTag("MainCamera")) { main = c; mains++; }
            }
            if (mains == 1) return main;
            if (count == 1) return only;
            message = count == 0 ? "Add an enabled Camera in this scene or choose one in Source Camera." :
                "Several cameras could render this scene. Choose the scene camera explicitly in Source Camera.";
            return null;
        }

        static int SelectionLayer(GameObject target)
        {
            return ModernBlurLayers.TryGetSortingKey(target,out int id,out _) ? id : 0;
        }

        static bool Inputs(BlurQuickAction action, Camera provided, GameObject selected, int? layer, bool hierarchyOnly, bool createNew,
            out Camera camera, out GameObject target, out string reason, out BlurCanvasSetup glassSetup,int paneOrder = 5,bool captureThroughPane = true)
        {
            camera = null;
            glassSetup = null;
            target = selected;
            reason = null;
            if (EditorApplication.isPlayingOrWillChangePlaymode) { reason = "Return to Edit mode to set up scene objects."; return false; }
            if (selected && (!CurrentStage(selected) || (selected.hideFlags & HideFlags.NotEditable) != 0))
            { reason = "Select an editable object in this scene or prefab stage."; return false; }
            if (action == BlurQuickAction.Sprite && (!selected || !selected.TryGetComponent<SpriteRenderer>(out _)))
            { reason = "Select the GameObject that owns the SpriteRenderer."; return false; }
            if (action == BlurQuickAction.LayerDepth && layer.HasValue && !SortingLayer.IsValid(layer.Value))
            { reason = "Choose a Sorting Layer that exists in this project."; return false; }
            if (action == BlurQuickAction.LayerDepth && hierarchyOnly && !selected)
            { reason = "Select a parent for the limited hierarchy, or choose Whole scene."; return false; }
            if (UsesCamera(action))
            {
                camera = provided ? provided : ResolveCamera(selected, out reason);
                if (!camera || !ValidCamera(camera, out reason)) return false;
                if (selected && camera.gameObject.scene != selected.scene)
                { reason = "Choose a camera in the same scene as the target so the reference can be saved."; return false; }
                if (!BlurSetup.CanInstall(BlurSetup.GetRendererData(camera), out reason)) return false;
            }
            if (action == BlurQuickAction.SortedWorldGlass)
            {
                if (paneOrder < short.MinValue || paneOrder > short.MaxValue) { reason = "Choose a Canvas order between −32768 and 32767."; return false; }
                if (selected && (selected.transform is RectTransform) && selected.GetComponentInParent<Canvas>(true))
                { reason = "Select a world sprite, a scene camera or a world position to place a new pane. For existing UI, choose Glass behind UI."; return false; }
                int worldLayer = selected && selected != camera.gameObject ? selected.layer : 0;
                if ((camera.cullingMask & (1 << worldLayer)) == 0) { reason = "Select a world object on a GameObject layer visible to this camera."; return false; }
                return BlurCanvasSetup.DescribeWorld(camera,layer ?? SelectionLayer(selected),paneOrder,captureThroughPane,out glassSetup,out reason);
            }
            if (!IsUI(action)) return true;
            var scene = ContextScene(selected ? selected : (camera ? camera.gameObject : null));
            Canvas canvas = null;
            if (createNew && target && !(target.transform is RectTransform)) target = null;
            if (createNew && target && target.GetComponent<Graphic>() && target.transform.parent && !(target.GetComponent<Canvas>()))
                target = target.transform.parent.gameObject;
            if (target)
            {
                canvas = target.GetComponentInParent<Canvas>(true);
                if (!canvas || !(target.transform is RectTransform))
                { reason = "Select an Image, RectTransform or Canvas. Clear the selection to create an Overlay Canvas."; return false; }
                if (!createNew && target.TryGetComponent<Image>(out var image) && !BlurExistingImageActions.CanModify(image))
                { reason = "This Image uses a custom UI shader. Choose a standard uGUI Image or add a separate blur graphic from the GameObject menu."; return false; }
                if (!createNew && target.TryGetComponent<Graphic>(out var graphic) && !(graphic is Image) &&
                    !(action == BlurQuickAction.UIArtwork && graphic is ModernBlurImage) &&
                    !(action == BlurQuickAction.UIPanel && graphic is ModernBlurPanel))
                { reason = "Select a standard Image or its empty panel parent. Use the GameObject menu for a separate graphic."; return false; }
            }
            else
            {
                foreach (var c in StageUtility.GetCurrentStageHandle().FindComponentsOfType<Canvas>())
                {
                    if (!c.isRootCanvas || !c.isActiveAndEnabled || c.gameObject.scene != scene) continue;
                    if (canvas) { reason = "Select the Canvas that should contain the UI effect."; return false; }
                    canvas = c;
                }
                if (canvas) target = canvas.gameObject;
            }
            if (action == BlurQuickAction.UIPanel && canvas)
            {
                var ancestors = canvas.GetComponentsInParent<Canvas>(true);
                Canvas root = ancestors[ancestors.Length - 1];
                int targetLayer = target ? target.layer : root.gameObject.layer;
                bool sourceSeesLayer = (camera.cullingMask & (1 << targetLayer)) != 0;
                bool sameCamera = root.renderMode == RenderMode.ScreenSpaceCamera ? root.worldCamera == camera :
                    root.renderMode == RenderMode.WorldSpace && sourceSeesLayer;
                if (sameCamera)
                {
                    if (!sourceSeesLayer) { reason = "Include this UI object's GameObject layer in the source camera's Culling Mask."; return false; }
                    return BlurCanvasSetup.Describe(camera,canvas,out glassSetup,out reason);
                }
                if (root.renderMode != RenderMode.ScreenSpaceOverlay && !UsesLaterCamera(root,camera,targetLayer))
                {
                    reason = "Assign the Canvas render camera as Source Camera, or choose a scene camera that renders before this UI camera.";
                    return false;
                }
            }
            return true;
        }

        internal static bool CheckGlass(Graphic graphic, Camera source, out bool needsSetup, out string details)
        {
            needsSetup = false;
            if (!Inputs(BlurQuickAction.UIPanel, source, graphic.gameObject, null, false, false, out _, out _, out details, out var plan))
                return false;
            if (plan != null) { needsSetup = plan.needsApproval; details = plan.preview; }
            return true;
        }

        static bool UsesLaterCamera(Canvas canvas, Camera source, int layer)
        {
            Camera ui = canvas.worldCamera;
            if (!ui || ui == source || !ui.isActiveAndEnabled || (ui.cullingMask & (1 << layer)) == 0) return false;
            if (canvas.renderMode == RenderMode.WorldSpace && (source.cullingMask & (1 << layer)) != 0) return false;
            if (ui.TryGetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(out var uiData) &&
                uiData.renderType == UnityEngine.Rendering.Universal.CameraRenderType.Overlay)
            {
                if (!source.TryGetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(out var data) ||
                    data.renderType != UnityEngine.Rendering.Universal.CameraRenderType.Base) return false;
                using var serialized = new SerializedObject(data);
                var stack = serialized.FindProperty("m_Cameras");
                if (stack != null)
                    for (int i = 0; i < stack.arraySize; i++)
                        if (stack.GetArrayElementAtIndex(i).objectReferenceValue == ui) return true;
                return false;
            }
            return ui.depth > source.depth;
        }

        // Scripts in editor tooling may call this without opening a window or changing the selection.
        public static bool TryApply(BlurQuickAction action, Camera camera, GameObject selection,
            out GameObject result, out string message, int? sortingLayerId = null, bool hierarchyOnly = false, bool createNew = false, bool approveCanvasChanges = false,
            bool useOrderRange = false, int minOrder = 0, int maxOrder = 0, int paneOrder = 5, bool captureThroughPane = true, bool reviewCanvasChanges = false)
        {
            result = null;
            if (!Enum.IsDefined(typeof(BlurQuickAction), action)) { message = "Unknown blur setup action."; return false; }
            if (!Inputs(action, camera, selection, sortingLayerId, hierarchyOnly, createNew, out var source, out var target, out message, out var glassSetup,paneOrder,captureThroughPane)) return false;
            if (glassSetup != null && glassSetup.needsApproval && !approveCanvasChanges)
            {
                if (!reviewCanvasChanges)
                {
                    message = "Camera capture settings need updating.\n" + glassSetup.preview;
                    return false;
                }
                if (!EditorUtility.DisplayDialog("Set up UI blur", glassSetup.preview, "Apply", "Cancel"))
                    return false;
            }
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Set up " + Labels[(int)action]);
            UnityEngine.Rendering.Universal.ScriptableRendererData changedRenderer = null;
            try
            {
                ModernBlurCamera profile = source ? source.GetComponent<ModernBlurCamera>() : null;
                bool fullscreen = action == BlurQuickAction.Global || action == BlurQuickAction.CameraMotion ||
                    action == BlurQuickAction.PauseFade;
                if (fullscreen || (glassSetup != null && glassSetup.NeedsCameraProfile))
                {
                    BlurPreset first = fullscreen && action == BlurQuickAction.CameraMotion ? BlurPreset.CameraPan : BlurPreset.SoftFocus;
                    bool newProfile = !profile;
                    if (!BlurSetup.PrepareCamera(source, first, out profile, out changedRenderer, out message))
                    { BlurSetup.RollBack(group, changedRenderer); return false; }
                    if (newProfile && !fullscreen) profile.settings.global = false;
                }
                else if (UsesCamera(action))
                {
                    var rendererData = BlurSetup.GetRendererData(source);
                    if (!BlurSetup.TryInstallFeature(rendererData, out message))
                    { BlurSetup.RollBack(group, changedRenderer); return false; }
                }
                Scene scene = ContextScene(target ? target : (source ? source.gameObject : null));
                if (glassSetup != null)
                {
                    if (glassSetup.changesRenderer) changedRenderer = glassSetup.renderer;
                    Canvas pane = action == BlurQuickAction.SortedWorldGlass ? CreateWorldPane(scene,target,source,paneOrder) : null;
                    glassSetup.Apply(profile,pane);
                    if (pane) result = pane.GetComponentInChildren<ModernBlurPanel>(true).gameObject;
                }
                switch (action)
                {
                    case BlurQuickAction.Global:
                    case BlurQuickAction.CameraMotion:
                    case BlurQuickAction.PauseFade:
                        Undo.RecordObject(profile, "Configure camera effect");
                        profile.enabled = true;
                        profile.settings ??= new BlurSettings();
                        profile.settings.global = true;
                        if (action == BlurQuickAction.PauseFade) profile.settings.mix = 0;
                        else if (profile.settings.mix <= 0) profile.settings.mix = 1;
                        if (action == BlurQuickAction.CameraMotion)
                        {
                            profile.settings.reactToCamera = true;
                            if (profile.settings.motionGain <= 0) profile.settings.motionGain = 3;
                            profile.ResetMotion();
                        }
                        else if (profile.settings.radius <= 0) profile.settings.radius = 8;
                        profile.InvalidateCache();
                        BlurSetup.Mark(profile);
                        result = source.gameObject;
                        break;
                    case BlurQuickAction.SortedWorldGlass:
                        break;
                    case BlurQuickAction.LocalZone:
                        result = SetUpZone(target, source, scene, createNew);
                        break;
                    case BlurQuickAction.Sprite:
                        if (!target.TryGetComponent<ModernBlurSprite>(out var spriteBlur))
                            spriteBlur = Undo.AddComponent<ModernBlurSprite>(target);
                        Undo.RecordObject(spriteBlur, "Set up object blur");
                        spriteBlur.enabled = true;
                        if (!spriteBlur.HasCachedSprite && spriteBlur.radius <= 0) spriteBlur.radius = 4;
                        BlurSetup.Mark(spriteBlur);
                        result = target;
                        break;
                    case BlurQuickAction.LayerDepth:
                        result = SetUpLayer(target, scene, sortingLayerId ?? SelectionLayer(target), hierarchyOnly, useOrderRange, minOrder, maxOrder);
                        break;
                    default:
                        result = SetUpUI(action, target, source, scene, createNew);
                        break;
                }
                if (!result) throw new InvalidOperationException("The selected object could not host the requested effect.");
                if (changedRenderer) AssetDatabase.SaveAssetIfDirty(changedRenderer);
                glassSetup?.PersistTags(false);
                Undo.CollapseUndoOperations(group);
                BlurEditorUI.RepaintViews();
                message = null;
                return true;
            }
            catch (Exception error)
            {
                BlurSetup.RollBack(group, changedRenderer);
                glassSetup?.PersistTags(true);
                result = null;
                message = error.Message;
                return false;
            }
        }

        static GameObject NewObject(string name, Scene scene, GameObject parent = null, bool rect = false)
        {
            var go = rect ? new GameObject(name, typeof(RectTransform)) : new GameObject(name);
            if (go.scene != scene) SceneManager.MoveGameObjectToScene(go, scene);
            var prefab = PrefabStageUtility.GetCurrentPrefabStage();
            if (!parent && prefab != null && prefab.scene == scene) parent = prefab.prefabContentsRoot;
            if (parent) GameObjectUtility.SetParentAndAlign(go, parent);
            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            return go;
        }

        static T NamedChild<T>(GameObject parent, Scene scene, string name) where T : Component
        {
            if (parent)
            {
                var child = parent.transform.Find(name);
                return child ? child.GetComponent<T>() : null;
            }
            foreach (var go in scene.GetRootGameObjects())
                if (go.name == name && go.TryGetComponent<T>(out var c)) return c;
            return null;
        }

        static Canvas CreateWorldPane(Scene scene, GameObject target, Camera source, int order)
        {
            var host = NewObject("Sorted World Glass",scene,null,true);
            var rect = (RectTransform)host.transform;
            var canvas = Undo.AddComponent<Canvas>(host);
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = source;
            canvas.sortingOrder = order;
            // Keep the pane independent of any selected SortingGroup or animated sprite hierarchy.
            if (target && target != source.gameObject) { host.layer = target.layer; rect.position = target.transform.position; }
            else
            {
                var ray = source.ViewportPointToRay(new Vector3(.5f,.5f,0));
                rect.position = new Plane(Vector3.forward,Vector3.zero).Raycast(ray,out var distance) ?
                    ray.GetPoint(distance) : ray.GetPoint(Mathf.Max(source.nearClipPlane+1,5));
            }
            rect.rotation = source.transform.rotation;
            rect.sizeDelta = new Vector2(320,180);
            rect.localScale = Vector3.one * .01f;
            var glass = NewObject("Glass",scene,host,true);
            var fill = (RectTransform)glass.transform;
            fill.anchorMin = Vector2.zero; fill.anchorMax = Vector2.one;
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            var panel = Undo.AddComponent<ModernBlurPanel>(glass);
            panel.sourceCamera = source;
            panel.raycastTarget = false;
            BlurSetup.Mark(panel);
            return canvas;
        }

        static GameObject SetUpZone(GameObject target, Camera source, Scene scene, bool createNew)
        {
            Vector3? previousCenter = null;
            if (target && target.TryGetComponent<ModernBlurZone>(out _))
            {
                if (!createNew) return target;
                previousCenter = target.transform.position;
                target = target.transform.parent ? target.transform.parent.gameObject : null;
            }
            if (target == source.gameObject) target = null;
            const string name = "Modern Blur Zone";
            var existing = createNew ? null : NamedChild<ModernBlurZone>(target, scene, name);
            if (existing) return existing.gameObject;
            var go = NewObject(name, scene, target);
            if (previousCenter.HasValue) go.transform.position = previousCenter.Value;
            else if (!target)
            {
                Ray ray = source.ViewportPointToRay(new Vector3(.5f,.5f,0));
                if (new Plane(Vector3.forward, Vector3.zero).Raycast(ray, out float entry))
                    go.transform.position = ray.GetPoint(entry);
                else go.transform.position = ray.GetPoint(Mathf.Max(source.nearClipPlane + 1, 5));
            }
            Undo.AddComponent<ModernBlurZone>(go);
            return go;
        }

        static GameObject SetUpLayer(GameObject target, Scene scene, int id, bool hierarchyOnly, bool useRange, int min, int max)
        {
            Transform requestedScope = hierarchyOnly ? target.transform : null;
            var selected = target ? target.GetComponent<ModernBlurLayers>() : null;
            var layers = selected && selected.scope == requestedScope ? selected : null;
            if (!layers)
            {
                if (hierarchyOnly)
                {
                    foreach (Transform child in target.transform)
                        if (child.name == "Modern Blur Layers" && child.TryGetComponent<ModernBlurLayers>(out var found) && found.scope == requestedScope)
                        { layers = found; break; }
                }
                else
                    foreach (var root in scene.GetRootGameObjects())
                        if (root.name == "Modern Blur Layers" && root.TryGetComponent<ModernBlurLayers>(out var found) && !found.scope)
                        { layers = found; break; }
            }
            if (!layers)
            {
                var host = hierarchyOnly && !selected ? target :
                    NewObject("Modern Blur Layers", scene, hierarchyOnly ? target : null);
                layers = Undo.AddComponent<ModernBlurLayers>(host);
                layers.scope = requestedScope;
                BlurSetup.Mark(layers);
            }
            EnsureRule(layers,id,useRange,min,max);
            return layers.gameObject;
        }

        internal static void EnsureRule(ModernBlurLayers manager, int id, bool range, int from, int through)
        {
            if (!manager) return;
            int min = Mathf.Min(from,through), max = Mathf.Max(from,through);
            int index = manager.layers != null ? manager.layers.Count : 0;
            if (manager.layers != null)
                for (int i = 0; i < manager.layers.Count; i++)
                {
                    var rule = manager.layers[i];
                    if (rule == null || rule.sortingLayerId != id) continue;
                    int oldMin = Mathf.Min(rule.minOrder,rule.maxOrder), oldMax = Mathf.Max(rule.minOrder,rule.maxOrder);
                    if (rule.useOrderRange == range && (!range || (oldMin == min && oldMax == max))) return;
                    if (range && (!rule.useOrderRange || (oldMin <= min && oldMax >= max))) index = Mathf.Min(index,i);
                }
            Undo.RecordObject(manager,"Add blur sorting rule");
            manager.layers ??= new System.Collections.Generic.List<BlurLayerRule>();
            manager.layers.Insert(index,new BlurLayerRule { sortingLayerId=id, intensity=1, useOrderRange=range, minOrder=min, maxOrder=max });
            BlurSetup.Mark(manager);
            BlurEditorUI.RepaintViews();
        }

        static GameObject SetUpUI(BlurQuickAction action, GameObject target, Camera source, Scene scene, bool createNew)
        {
            if (!target)
            {
                target = NewObject("Blur Canvas", scene, null, true);
                var canvas = Undo.AddComponent<Canvas>(target);
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                Undo.AddComponent<CanvasScaler>(target);
                Undo.AddComponent<GraphicRaycaster>(target);
            }
            if (action == BlurQuickAction.UIPanel)
            {
                if (!createNew && (!target.GetComponent<Canvas>() || target.GetComponent<Image>()))
                    return BlurExistingImageActions.AddGlass((RectTransform)target.transform, source).gameObject;
                var existing = createNew ? null : NamedChild<ModernBlurPanel>(target, scene, "Modern Blur Panel");
                if (existing) return BlurExistingImageActions.AddGlass(existing.rectTransform, source).gameObject;
                var go = NewObject("Modern Blur Panel", scene, target, true);
                ((RectTransform)go.transform).sizeDelta = new Vector2(320,180);
                var panel = Undo.AddComponent<ModernBlurPanel>(go);
                panel.sourceCamera = source;
                panel.raycastTarget = false;
                BlurSetup.Mark(panel);
                return go;
            }
            if (!createNew && target.TryGetComponent<Image>(out var image))
                return BlurExistingImageActions.Apply(image, BlurImageMode.Artwork).gameObject;
            if (!createNew && target.TryGetComponent<ModernBlurImage>(out _)) return target;
            var art = createNew ? null : NamedChild<ModernBlurImage>(target, scene, "Modern Blur Image");
            if (art) return art.gameObject;
            var host = NewObject("Modern Blur Image", scene, target, true);
            ((RectTransform)host.transform).sizeDelta = new Vector2(128,128);
            Undo.AddComponent<ModernBlurImage>(host).raycastTarget = false;
            return host;
        }

    }
}
