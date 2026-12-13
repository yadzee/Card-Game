using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Leafo.Modern2DBlurs.EditorTools
{
    // One reviewed plan is used for both the preview and the undoable edit.
    internal sealed class BlurCanvasSetup
    {
        const string Enabled = "m_UseCameraSortingLayersTexture";
        const string Bound = "m_CameraSortingLayersTextureBound";
        const string GlassLayer = "Modern Blur UI";
        const string TagsPath = "ProjectSettings/TagManager.asset";
        internal ScriptableRendererData renderer;
        internal bool changesRenderer;
        internal string preview;
        internal bool needsApproval;
        internal bool NeedsCameraProfile => setCameraCutoff || setOrderCutoff;
        Canvas owner;
        int cutoff, canvasLayer, orderCutoff;
        bool setOrderCutoff;
        const string NewPaneName = "Sorted World Glass";
        bool forward, setCameraCutoff, createLayer, moveCanvas;
        Object tags;

        static int Index(SortingLayer[] layers, int id) => Array.FindIndex(layers, l => l.id == id);
        static bool IsEditable(Object asset) => asset && AssetDatabase.IsOpenForEdit(asset);

        internal static bool Describe(Camera source, Canvas canvas, out BlurCanvasSetup plan, out string problem)
        {
            var ancestors = canvas.GetComponentsInParent<Canvas>(true);
            var owner = ancestors[ancestors.Length - 1];
            foreach (var c in ancestors) if (c.overrideSorting) { owner = c; break; }
            return Describe(source,owner,owner.sortingLayerID,owner.sortingOrder,false,out plan,out problem);
        }

        internal static bool DescribeWorld(Camera source,int layer,int order,bool captureThroughPane,out BlurCanvasSetup plan,out string problem) =>
            Describe(source,null,layer,order,captureThroughPane,out plan,out problem);

        static bool Describe(Camera source,Canvas owner,int layer,int order,bool captureThroughPane,out BlurCanvasSetup plan,out string problem)
        {
            plan = new BlurCanvasSetup { owner = owner };
            string ownerName = owner ? owner.name : NewPaneName;
            bool newPane = !owner;
            problem = null;
            plan.renderer = BlurSetup.GetRendererData(source);
            plan.forward = plan.renderer is UniversalRendererData;
            if (!plan.forward && (!plan.renderer || plan.renderer.GetType().FullName != "UnityEngine.Rendering.Universal.Renderer2DData"))
            { problem = "Same-camera glass needs a Universal Renderer or 2D Renderer."; return false; }
            var layers = SortingLayer.layers;
            Array.Sort(layers,(a,b) => a.value.CompareTo(b.value));
            int ownerIndex = Index(layers,layer);
            if (ownerIndex < 0) { problem = "Assign a valid Sorting Layer to " + ownerName + "."; return false; }
            int inferred = layers[Mathf.Max(0,ownerIndex - 1)].id;
            var profile = source.GetComponent<ModernBlurCamera>();
            if (plan.forward)
            {
                plan.cutoff = profile ? profile.canvasBackgroundLayerId : newPane && captureThroughPane ? layer : inferred;
                if (newPane && captureThroughPane && (!profile || (profile.canvasBackgroundMask.value & source.cullingMask) != 0) && order > short.MinValue)
                    plan.cutoff = layer;
                plan.setCameraCutoff = plan.cutoff != (profile ? profile.canvasBackgroundLayerId : 0);
            }
            else
            {
                using var data = new SerializedObject(plan.renderer);
                var on = data.FindProperty(Enabled);
                var bound = data.FindProperty(Bound);
                if (on == null || bound == null)
                { problem = "Open the 2D Renderer Data and check its Camera Sorting Layer Texture controls."; return false; }
                plan.changesRenderer = !on.boolValue;
                // An artist may have configured the cutoff, then temporarily disabled its copy.
                plan.cutoff = on.boolValue || bound.intValue != 0 ? bound.intValue : inferred;
                if (plan.changesRenderer && (!AssetDatabase.GetAssetPath(plan.renderer).StartsWith("Assets/",StringComparison.Ordinal) || !IsEditable(plan.renderer)))
                { problem = "Enable Camera Sorting Layer Texture on an editable copy of " + plan.renderer.name + "."; return false; }
            }
            bool opaqueOnly = plan.forward && profile && (profile.canvasBackgroundMask.value & source.cullingMask) == 0;
            int cutIndex = Index(layers,plan.cutoff);
            if (opaqueOnly && cutIndex < 0) cutIndex = 0;
            if (cutIndex < 0) { problem = "The current capture cutoff refers to a missing Sorting Layer. Choose an existing layer in the " + (plan.forward ? "camera Inspector." : "2D Renderer Data."); return false; }
            // A zero Forward mask copies opaque geometry and sky only; no transparent
            // canvas is replayed and it can stay on its current sorting layer.
            bool sameLayerAllowed = plan.forward && profile && profile.canvasUseOrderCutoff && ownerIndex == cutIndex && order > profile.canvasBackgroundMaxOrder;
            if (newPane && captureThroughPane && plan.forward && !opaqueOnly && ownerIndex == cutIndex && order > short.MinValue)
            {
                plan.orderCutoff = order-1;
                plan.setOrderCutoff = !profile || !profile.canvasUseOrderCutoff || profile.canvasBackgroundMaxOrder != plan.orderCutoff;
                sameLayerAllowed = true;
            }
            plan.moveCanvas = !opaqueOnly && ownerIndex <= cutIndex && !sameLayerAllowed;
            plan.canvasLayer = layer;
            if (plan.moveCanvas)
            {
                int reusable = Array.FindIndex(layers, cutIndex + 1, l => l.name == GlassLayer);
                if (reusable < 0) reusable = Array.FindIndex(layers, cutIndex + 1, l => l.name == "UI" || l.name == "HUD");
                if (reusable >= 0) plan.canvasLayer = layers[reusable].id;
                else
                {
                    if (Array.Exists(layers,l => l.name == GlassLayer))
                    { problem = "The existing Modern Blur UI layer is below the capture cutoff. Choose a layer above " + layers[cutIndex].name + " for " + ownerName + "."; return false; }
                    var assets = AssetDatabase.LoadAllAssetsAtPath(TagsPath);
                    plan.tags = assets.Length > 0 ? assets[0] : null;
                    if (!plan.tags || !AssetDatabase.IsOpenForEdit(TagsPath))
                    { problem = "Create a Sorting Layer above " + layers[cutIndex].name + " in Tags and Layers and assign it to " + ownerName + ". The project settings are not editable."; return false; }
                    plan.createLayer = true;
                }
            }
            string cutName = layers[cutIndex].name;
            string text = plan.forward
                ? (opaqueOnly ? "Universal Renderer captures opaque geometry and sky before the Canvas." :
                    "Universal Renderer will capture opaque geometry and replay selected transparent layers through “" + cutName + "”. The camera's background object mask is preserved.")
                : "2D Renderer will use its camera sorting texture through “" + cutName + "”.";
            if (plan.changesRenderer) text += "\nEnable Camera Sorting Layer Texture on shared renderer “" + plan.renderer.name + "”. Other cameras using it share this capture.";
            if (plan.createLayer) text += "\nAdd project Sorting Layer “" + GlassLayer + "” directly above “" + cutName + "”.";
            if (newPane) text += "\nCreate a world pane on “" +
                (plan.createLayer ? GlassLayer : SortingLayer.IDToName(plan.canvasLayer)) + "”, order " + order + ".";
            else if (plan.moveCanvas) text += "\nMove Canvas “" + ownerName + "” and the UI inheriting its order to “" +
                (plan.createLayer ? GlassLayer : SortingLayer.IDToName(plan.canvasLayer)) + "”.";
            if (plan.setOrderCutoff) text += "\nOn “" + source.name + "”, include sprites and tiles on “" + cutName + "” through order " + plan.orderCutoff + ". Other glass using this camera must draw after this capture boundary.";
            if (plan.setCameraCutoff) text += "\nSet this camera's transparent cutoff to “" + cutName + "”.";
            plan.preview = text;
            plan.needsApproval = plan.changesRenderer || plan.createLayer || (!newPane && plan.moveCanvas) || plan.setCameraCutoff || plan.setOrderCutoff;
            return true;
        }

        internal void Apply(ModernBlurCamera profile, Canvas newPane = null)
        {
            if (newPane) owner = newPane;
            if (createLayer) canvasLayer = InsertLayerAfter(cutoff);
            if (moveCanvas || newPane)
            {
                Undo.RecordObject(owner, "Set glass Canvas sorting layer");
                owner.sortingLayerID = canvasLayer;
                BlurSetup.Mark(owner);
            }
            if (changesRenderer)
            {
                Undo.RegisterCompleteObjectUndo(renderer, "Enable camera sorting layer texture");
                using var data = new SerializedObject(renderer);
                data.FindProperty(Enabled).boolValue = true;
                data.FindProperty(Bound).intValue = cutoff;
                data.ApplyModifiedProperties();
                renderer.SetDirty();
                EditorUtility.SetDirty(renderer);
            }
            if (setCameraCutoff || setOrderCutoff)
            {
                Undo.RecordObject(profile,"Set transparent background cutoff");
                if (setCameraCutoff) profile.canvasBackgroundLayerId = cutoff;
                if (setOrderCutoff) { profile.canvasUseOrderCutoff = true; profile.canvasBackgroundMaxOrder = orderCutoff; }
                profile.InvalidateCache();
                BlurSetup.Mark(profile);
            }
        }

        int InsertLayerAfter(int previous)
        {
            Undo.RegisterCompleteObjectUndo(tags, "Create glass sorting layer");
            using var settings = new SerializedObject(tags);
            var layers = settings.FindProperty("m_SortingLayers");
            if (layers == null) throw new InvalidOperationException("Open Tags and Layers and create Modern Blur UI above the capture cutoff.");
            int at = -1;
            for (int i = 0; i < layers.arraySize; i++)
                if (unchecked((int)layers.GetArrayElementAtIndex(i).FindPropertyRelative("uniqueID").longValue) == previous) { at = i + 1; break; }
            if (at < 0) throw new InvalidOperationException("The capture layer changed. reconfigure background capture.");
            // Use the same native ID allocator as Unity's Tags and Layers Inspector.
            var add = tags.GetType().GetMethod("AddSortingLayer", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null, Type.EmptyTypes, null);
            var rename = tags.GetType().GetMethod("SetSortingLayerName", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null,new[] {typeof(int),typeof(string)},null);
            if (add == null || rename == null) throw new InvalidOperationException("Create Modern Blur UI in Tags and Layers, then retry.");
            int oldCount = layers.arraySize;
            add.Invoke(tags,null);
            settings.Update();
            layers = settings.FindProperty("m_SortingLayers");
            if (layers.arraySize != oldCount + 1) throw new InvalidOperationException("Unity could not allocate a Sorting Layer.");
            rename.Invoke(tags,new object[] { oldCount, GlassLayer });
            settings.Update();
            layers = settings.FindProperty("m_SortingLayers");
            int id = unchecked((int)layers.GetArrayElementAtIndex(oldCount).FindPropertyRelative("uniqueID").longValue);
            if (at != oldCount) layers.MoveArrayElement(oldCount,at);
            settings.ApplyModifiedPropertiesWithoutUndo();
            RefreshLayerOrder();
            if (SortingLayer.IDToName(id) != GlassLayer || SortingLayer.GetLayerValueFromID(id) <= SortingLayer.GetLayerValueFromID(previous))
                throw new InvalidOperationException("Unity could not insert the sorting layer. Create Modern Blur UI above the cutoff in Tags and Layers, then retry.");
            return id;
        }

        void RefreshLayerOrder()
        {
            // Unity's Tags and Layers inspector issues this notification after a serialized reorder.
            tags.GetType().GetMethod("UpdateSortingLayersOrder", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                ?.Invoke(tags, null);
        }

        internal void PersistTags(bool afterRollback)
        {
            if (!createLayer || !tags) return;
            if (afterRollback) RefreshLayerOrder();
            EditorUtility.SetDirty(tags);
            AssetDatabase.SaveAssetIfDirty(tags);
        }
    }
}
