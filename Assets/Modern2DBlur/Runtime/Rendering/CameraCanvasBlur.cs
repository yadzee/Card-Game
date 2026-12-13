using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Leafo.Modern2DBlurs
{
    public enum CameraCanvasSource { AfterScene, SortingLayer, ForwardEarly, Unavailable }

    public static class CameraCanvasBlur
    {
        internal static readonly int Active = Shader.PropertyToID("_M2DCanvasActiveCamera");
        internal static readonly int Early = Shader.PropertyToID("_M2DCanvasEarlyBackground");
        internal static readonly int Grid = Shader.PropertyToID("_M2DCanvasGrid");
        internal static readonly int Lens = Shader.PropertyToID("_M2DCanvasLens");
        internal static readonly int Aim = Shader.PropertyToID("_M2DCanvasAim");
        static readonly int Expected = Shader.PropertyToID("_M2DCanvasExpectedCamera");
        static readonly int Mode = Shader.PropertyToID("_M2DCanvasSource");
        static readonly ConditionalWeakTable<ScriptableRenderer, NativeBoundary> bounds = new ConditionalWeakTable<ScriptableRenderer, NativeBoundary>();

        // A world-space Canvas can be drawn by a camera with a different renderer or no feature.
        // Reset in the camera's command stream, independent of whether it enqueues any blur pass.
        static CameraCanvasBlur() { RenderPipelineManager.beginCameraRendering += BeginCamera; }
        static void BeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if (!ModernBlurPanel.AnyActive) return;
            var cmd = CommandBufferPool.Get();
            cmd.SetGlobalInteger(Active, 0);
            context.ExecuteCommandBuffer(cmd);
            CommandBufferPool.Release(cmd);
        }

        sealed class NativeBoundary
        {
            readonly Func<bool> enabled;
            readonly Func<int> cutoff;
            public NativeBoundary(ScriptableRenderer renderer)
            {
                // 6.0 has no public sorting capture properties. Bind once to the exact
                // renderer instance rather than reading a stale camera-side copy of its settings.
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
                object data = renderer.GetType().GetMethod("GetRenderer2DData", flags)?.Invoke(renderer, null);
                if (data == null) return;
                var type = data.GetType();
                var on = type.GetProperty("useCameraSortingLayerTexture", flags)?.GetGetMethod(true);
                var id = type.GetProperty("cameraSortingLayerTextureBound", flags)?.GetGetMethod(true);
                if (on != null) enabled = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>),data,on);
                if (id != null) cutoff = (Func<int>)Delegate.CreateDelegate(typeof(Func<int>),data,id);
            }
            public bool Read(out int id)
            {
                id = cutoff != null ? cutoff() : 0;
                return enabled != null && cutoff != null && enabled() && SortingLayer.IsValid(id);
            }
        }

        public static bool NativeCutoff(Camera camera, out int cutoff)
        {
            cutoff = 0;
            var renderer = Renderer(camera);
            return Is2D(renderer) && bounds.GetValue(renderer, r => new NativeBoundary(r)).Read(out cutoff);
        }

        static ScriptableRenderer Renderer(Camera camera)
        {
            if (!camera || !(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset)) return null;
            return camera.TryGetComponent(out UniversalAdditionalCameraData additional) ? additional.scriptableRenderer : asset.scriptableRenderer;
        }

        internal static bool Is2D(ScriptableRenderer renderer) => renderer != null && renderer.GetType().Name == "Renderer2D";

        public static CameraCanvasSource GetSource(Graphic target, Camera assignedCamera, out Camera source)
        {
            var canvas = target ? target.canvas : null;
            var root = canvas ? canvas.rootCanvas : null;
            source = assignedCamera ? assignedCamera :
                (root && root.renderMode == RenderMode.ScreenSpaceCamera && root.worldCamera ? root.worldCamera : Camera.main);
            if (!source || !source.isActiveAndEnabled) return CameraCanvasSource.Unavailable;
            source.TryGetComponent<ModernBlurCamera>(out var blur);
            if (blur && !blur.isActiveAndEnabled) blur = null;
            if (!root) return CameraCanvasSource.AfterScene;
            bool same = root.renderMode == RenderMode.ScreenSpaceCamera && root.worldCamera == source;
            if (root.renderMode == RenderMode.WorldSpace) same = (source.cullingMask & (1 << target.gameObject.layer)) != 0;
            if (!same) return CameraCanvasSource.AfterScene;
            // A nested Canvas only has its own sorting layer if it overrides its parent.
            while (canvas && canvas != root && !canvas.overrideSorting)
                canvas = canvas.transform.parent ? canvas.transform.parent.GetComponentInParent<Canvas>() : root;
            int layer = canvas ? canvas.sortingLayerID : root.sortingLayerID;
            var renderer = Renderer(source);
            if (Is2D(renderer))
            {
                if (!bounds.GetValue(renderer, r => new NativeBoundary(r)).Read(out var id)) return CameraCanvasSource.Unavailable;
                return SortingLayer.GetLayerValueFromID(layer) > SortingLayer.GetLayerValueFromID(id) ?
                    CameraCanvasSource.SortingLayer : CameraCanvasSource.Unavailable;
            }
            if (!(renderer is UniversalRenderer)) return CameraCanvasSource.Unavailable;
            if (blur && (blur.canvasBackgroundMask.value & source.cullingMask) != 0)
            {
                if (!SortingLayer.IsValid(blur.canvasBackgroundLayerId)) return CameraCanvasSource.Unavailable;
                int selectedLayer = SortingLayer.GetLayerValueFromID(layer);
                int boundary = SortingLayer.GetLayerValueFromID(blur.canvasBackgroundLayerId);
                int canvasOrder = canvas ? canvas.sortingOrder : root.sortingOrder;
                if (selectedLayer < boundary || (selectedLayer == boundary &&
                    (!blur.canvasUseOrderCutoff || canvasOrder <= blur.canvasBackgroundMaxOrder)))
                    return CameraCanvasSource.Unavailable;
            }
            return CameraCanvasSource.ForwardEarly;
        }

        public static void Configure(Material material, CameraCanvasSource mode, Camera camera)
        {
            if (!material) return;
            material.SetFloat(Mode, (float)mode);
            material.SetInteger(Expected, camera ? camera.GetInstanceID() : 0);
        }
    }
}
