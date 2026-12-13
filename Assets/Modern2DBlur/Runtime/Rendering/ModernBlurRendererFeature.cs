using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RendererUtils;
using UnityEngine.Rendering.Universal;

namespace Leafo.Modern2DBlurs
{
    [DisallowMultipleRendererFeature("Modern 2D Background Blurs")]
    public sealed class ModernBlurRendererFeature : ScriptableRendererFeature
    {
        // Persistent even with live capture. A later UI camera or overlay can explicitly bind its scene camera.
        static readonly Dictionary<Camera, CameraBuffer> published = new Dictionary<Camera, CameraBuffer>();
        readonly Dictionary<Camera, CameraBuffer> buffers = new Dictionary<Camera, CameraBuffer>();
        readonly Dictionary<Camera, CameraBuffer> earlyBuffers = new Dictionary<Camera, CameraBuffer>();
        readonly List<Camera> expired = new List<Camera>();
        Material material;
        readonly Dictionary<Camera, CameraBuffer> fullBuffers = new Dictionary<Camera, CameraBuffer>();
        BlurPass pass, earlyPass, glassPass;
        int lastSweep = -1;
        bool warnedBackBuffer;

        public static event Action<Camera> BackgroundAllocated;
        static readonly BlurSettings rawBackdrop = new BlurSettings { global = false, radius = 0, downsample = 1, staticCache = false };

        public static RenderTexture GetBackground(Camera camera)
        {
            return camera && published.TryGetValue(camera, out var buffer) && buffer.owner && buffer.owner.isActive &&
                (buffer.controller == null || buffer.controller.isActiveAndEnabled) ? buffer.result?.rt : null;
        }

        public override void Create()
        {
            ReleaseResources();
            var shader = UnityEngine.Resources.Load<Shader>("Modern2DBlur/Screen");
            if (!shader) return;
            material = CoreUtils.CreateEngineMaterial(shader);
            earlyPass = new BlurPass(this, true) { renderPassEvent = (RenderPassEvent)((int)RenderPassEvent.BeforeRenderingTransparents - 1) };
            glassPass = new BlurPass(this) { renderPassEvent = RenderPassEvent.AfterRenderingTransparents };
            pass = new BlurPass(this) { renderPassEvent = RenderPassEvent.AfterRenderingTransparents };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            int frame = Time.frameCount;
            if (lastSweep < 0 || frame - lastSweep >= 60)
            {
                lastSweep = frame;
                foreach (var pair in buffers)
                    if (!pair.Key || (pair.Value.controller && !pair.Value.controller.isActiveAndEnabled))
                        expired.Add(pair.Key);
                foreach (var camera in expired) RemoveCamera(camera);
                expired.Clear();
                foreach (var pair in fullBuffers)
                    if (!pair.Key || (pair.Value.controller && !pair.Value.controller.isActiveAndEnabled)) expired.Add(pair.Key);
                foreach (var camera in expired) ReleaseFull(camera);
                expired.Clear();
                foreach (var pair in earlyBuffers)
                    if (!pair.Key || (pair.Value.controller && !pair.Value.controller.isActiveAndEnabled)) expired.Add(pair.Key);
                foreach (var camera in expired) { earlyBuffers[camera].result?.Release(); earlyBuffers.Remove(camera); }
                expired.Clear();
            }

            Camera view = renderingData.cameraData.camera;
            var controller = ModernBlurCamera.For(view);
            bool is2D = CameraCanvasBlur.Is2D(renderer);
            if (earlyPass != null && ModernBlurPanel.WantsEarly(view))
            {
                // Compatibility Renderer2D draws its entire sprite/Canvas batch at
                // AfterRenderingOpaques; its lens globals must exist before that single pass.
                earlyPass.renderPassEvent = is2D ? RenderPassEvent.BeforeRenderingOpaques :
                    (RenderPassEvent)((int)RenderPassEvent.BeforeRenderingTransparents - 1);
                earlyPass.requiresIntermediateTexture = !is2D;
                if (!is2D && controller && controller.canvasUseOrderCutoff && (controller.canvasBackgroundMask.value & view.cullingMask) != 0)
                    BlurBoundaryReplay.Prepare(controller,view);
                else BlurBoundaryReplay.Release(controller);
                earlyPass.Prepare(view, controller, false, is2D);
                renderer.EnqueuePass(earlyPass);
            }
            else if (view && earlyBuffers.TryGetValue(view, out var unused))
            {
                unused.result?.Release();
                earlyBuffers.Remove(view);
            }
            bool zones = ModernBlurZone.HasVisible(view);
            bool surfaces = zones || ModernBlurPanel.WantsBackground(view);
            bool split = controller && controller.GlobalActive && surfaces;
            if (!split && view) ReleaseFull(view);
            if (pass == null || (!(controller && controller.GlobalActive) && !surfaces))
            {
                if (view && buffers.ContainsKey(view)) RemoveCamera(view);
                return;
            }

            // Early 6.0 patches of Renderer2D only inspect the Color input bit. Its 2D path does not
            // create an opaque texture copy. Forward renderers only require the intermediate target.
            pass.ConfigureInput(is2D ? ScriptableRenderPassInput.Color : ScriptableRenderPassInput.None);
            if (split)
            {
                // Read the original scene for glass before the fullscreen pass touches it.
                glassPass.ConfigureInput(is2D ? ScriptableRenderPassInput.Color : ScriptableRenderPassInput.None);
                glassPass.Prepare(view, controller, zones, surfaceLens:true);
                renderer.EnqueuePass(glassPass);
            }
            pass.renderPassEvent = split ? (RenderPassEvent)((int)RenderPassEvent.AfterRenderingTransparents + 1) : RenderPassEvent.AfterRenderingTransparents;
            pass.Prepare(view, controller, !split && zones, surfaceLens:surfaces && !split, privateFullscreen:split);
            renderer.EnqueuePass(pass);
        }

        void ReleaseFull(Camera camera)
        {
            if (!fullBuffers.TryGetValue(camera, out var buffer)) return;
            buffer.result?.Release();
            fullBuffers.Remove(camera);
        }

        void RemoveCamera(Camera camera)
        {
            CameraBuffer buffer = buffers[camera];
            if (published.TryGetValue(camera, out var existing) && existing == buffer) published.Remove(camera);
            buffer.result?.Release();
            buffers.Remove(camera);
        }

        void ReleaseResources()
        {
            foreach (var pair in buffers)
            {
                if (published.TryGetValue(pair.Key, out var existing) && existing == pair.Value)
                    published.Remove(pair.Key);
                pair.Value.result?.Release();
            }
            buffers.Clear();
            foreach (var pair in earlyBuffers) pair.Value.result?.Release();
            earlyBuffers.Clear();
            foreach (var entry in fullBuffers.Values) entry.result?.Release();
            fullBuffers.Clear();
            glassPass?.Release();
            glassPass = null;
            earlyPass?.Release();
            earlyPass = null;
            pass?.Release();
            pass = null;
            CoreUtils.Destroy(material);
            material = null;
        }

        protected override void Dispose(bool disposing) => ReleaseResources();

        sealed class CameraBuffer
        {
            public ModernBlurCamera controller;
            public ModernBlurRendererFeature owner;
            public RTHandle result;
        }

        enum Kernel { Copy, GaussianX, GaussianY, Down, Up, Directional, Radial, Bokeh, Composite }

        struct Frame
        {
            public int width, height, nativeWidth, nativeHeight;
            public float radius, mix;
            public Vector2 direction, center;
            public BlurAlgorithm algorithm;
            public bool pixels, global, zones;
            public Camera camera;
            public LensValues look;
            public RenderTextureDescriptor desc;
            public bool PrefilterAperture => algorithm == BlurAlgorithm.Bokeh && radius > 4f;
            public Vector4 Texels => new Vector4(1f / width, 1f / height, width, height);

        }

        sealed class BlurPass : ScriptableRenderPass
        {
            static readonly int Background = Shader.PropertyToID("_M2DBlurBackground");
            static readonly int Texels = Shader.PropertyToID("_M2DBlurTexelSize");
            static readonly int Pixels = Shader.PropertyToID("_M2DBlurPixelArt");
            static readonly int BlitTexture = Shader.PropertyToID("_BlitTexture");
            static readonly int ScaleBias = Shader.PropertyToID("_BlitScaleBias");
            static readonly int SourceTexels = Shader.PropertyToID("_M2DSourceTexels");
            static readonly int Step = Shader.PropertyToID("_M2DStep");
            static readonly int Look = Shader.PropertyToID("_M2DLook");
            static readonly int LookForm = Shader.PropertyToID("_M2DLookForm");
            static readonly int CanvasLook = Shader.PropertyToID("_M2DCanvasLook");
            static readonly int CanvasForm = Shader.PropertyToID("_M2DCanvasForm");
            static readonly int Options = Shader.PropertyToID("_M2DOptions");

            readonly ModernBlurRendererFeature feature;
            readonly bool early;
            bool sortingTexture, useSurfaceLens, privateFullscreen;
            static readonly List<ShaderTagId> forwardTags = new List<ShaderTagId> {
                new ShaderTagId("SRPDefaultUnlit"), new ShaderTagId("UniversalForward"), new ShaderTagId("UniversalForwardOnly")
            };
            readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            Camera currentCamera;
            bool visibleZones;
            ModernBlurCamera currentController;

            public BlurPass(ModernBlurRendererFeature owner, bool early = false)
            {
                feature = owner;
                this.early = early;
                requiresIntermediateTexture = true;
                profilingSampler = new ProfilingSampler("Modern 2D Background Blurs");
            }

            public void Prepare(Camera camera, ModernBlurCamera controller, bool zones, bool native = false, bool surfaceLens = false, bool privateFullscreen = false)
            {
                currentCamera = camera;
                visibleZones = zones;
                sortingTexture = native;
                useSurfaceLens = surfaceLens || early;
                this.privateFullscreen = privateFullscreen;
                currentController = controller;
            }

            Frame Describe(RenderTextureDescriptor desc)
            {
                var settings = useSurfaceLens ? rawBackdrop : currentController.settings;
                float radius = useSurfaceLens ? 0 : currentController.EffectiveRadius;
                int div = settings.EffectiveDownsample;
                var look = new LensValues(settings.look,settings.algorithm);
                int nativeWidth = Mathf.Max(1, desc.width);
                int nativeHeight = Mathf.Max(1, desc.height);
                int height = Mathf.Max(1, (nativeHeight + div - 1) / div);
                if (settings.pixelArt) height = Mathf.Min(height, Mathf.Max(1, settings.pixelHeight));
                if (radius <= .001f) height = nativeHeight;
                int width = Mathf.Max(1, Mathf.RoundToInt(nativeWidth * ((float)height / nativeHeight)));
                var frame = new Frame {
                    look = look, camera = currentCamera, radius = radius,
                    direction = useSurfaceLens ? Vector2.right : currentController.EffectiveDirection,
                    center = settings.radialCenter, algorithm = settings.algorithm,
                    mix = useSurfaceLens ? 1 : currentController.EffectiveMix,
                    global = !early && !useSurfaceLens && currentController && currentController.GlobalActive,
                    zones = !early && visibleZones,
                    pixels = settings.pixelArt, nativeWidth = nativeWidth, nativeHeight = nativeHeight,
                    width = width, height = height
                };
                desc.width = width;
                desc.height = height;
                desc.msaaSamples = 1;
                desc.bindMS = false;
                desc.depthStencilFormat = GraphicsFormat.None;
                desc.useMipMap = false;
                desc.autoGenerateMips = false;
                desc.enableRandomWrite = false;
                desc.memoryless = RenderTextureMemoryless.None;
                desc.useDynamicScale = false;
                frame.desc = desc;

                return frame;
            }

            CameraBuffer Begin(in Frame frame)
            {
                var buffers = early ? feature.earlyBuffers : privateFullscreen ? feature.fullBuffers : feature.buffers;
                if (!buffers.TryGetValue(currentCamera, out var buffer))
                {
                    buffer = new CameraBuffer { owner = feature };
                    buffers.Add(currentCamera, buffer);
                }
                bool resized = RenderingUtils.ReAllocateHandleIfNeeded(ref buffer.result, frame.desc,
                    frame.pixels ? FilterMode.Point : FilterMode.Bilinear, TextureWrapMode.Clamp, name: "_M2DBlurBackgroundRT");
                buffer.controller = currentController;
                if (early || privateFullscreen) return buffer;
                bool changedOwner = !published.TryGetValue(currentCamera, out var previous) || previous != buffer;
                published[currentCamera] = buffer;
                if (resized || changedOwner) BackgroundAllocated?.Invoke(currentCamera);
                return buffer;
            }

            static Kernel Single(BlurAlgorithm algorithm)
            {
                switch (algorithm)
                {
                    case BlurAlgorithm.Directional: return Kernel.Directional;
                    case BlurAlgorithm.Radial: return Kernel.Radial;
                    case BlurAlgorithm.Bokeh: return Kernel.Bokeh;
                    default: return Kernel.Copy;
                }
            }

            static RenderTextureDescriptor Half(in Frame frame)
            {
                var desc = frame.desc;
                desc.width = Mathf.Max(1, (desc.width + 1) / 2);
                desc.height = Mathf.Max(1, (desc.height + 1) / 2);
                return desc;
            }

            void Draw(RasterCommandBuffer cmd, RTHandle source, Kernel kernel, in Frame frame, bool flip = false, bool sourceTop = false)
            {
                Vector2 scale = source.useScaling ? (Vector2)source.rtHandleProperties.rtHandleScale : Vector2.one;
                int width = source.rt.width;
                int height = source.rt.height;
                block.Clear();
                block.SetTexture(BlitTexture, source.rt);
                block.SetVector(ScaleBias, new Vector4(scale.x, flip ? -scale.y : scale.y, 0, flip ? scale.y : 0));
                block.SetVector(SourceTexels, new Vector4(1f / width, 1f / height, width, height));
                block.SetVector(Step, new Vector4(frame.radius * scale.x / frame.nativeWidth,
                    frame.radius * scale.y / frame.nativeHeight, frame.direction.x, sourceTop ? -frame.direction.y : frame.direction.y));
                block.SetVector(Look,frame.look.sampling);
                block.SetVector(LookForm,frame.look.form);
                block.SetVector(Options, new Vector4(frame.center.x, sourceTop ? 1f - frame.center.y : frame.center.y,
                    frame.mix, frame.pixels ? 1f : 0f));
                cmd.DrawProcedural(Matrix4x4.identity, feature.material, (int)kernel, MeshTopology.Triangles, 3, 1, block);
            }

            static void CanvasGlobals(RasterCommandBuffer cmd, in Frame frame)
            {
                cmd.SetGlobalVector(CanvasLook,frame.look.sampling);
                cmd.SetGlobalVector(CanvasForm,frame.look.form);
                cmd.SetGlobalInteger(CameraCanvasBlur.Active, frame.camera.GetInstanceID());
                cmd.SetGlobalVector(CameraCanvasBlur.Grid, new Vector4(frame.width,frame.height,frame.pixels ? 1 : 0,(int)frame.algorithm));
                cmd.SetGlobalVector(CameraCanvasBlur.Lens, new Vector4(frame.radius/frame.nativeWidth,frame.radius/frame.nativeHeight,frame.direction.x,frame.direction.y));
                cmd.SetGlobalVector(CameraCanvasBlur.Aim, new Vector4(frame.center.x,frame.center.y,frame.radius,0));
            }

            int ReplayMask() => currentController ? currentController.canvasBackgroundMask.value & currentCamera.cullingMask : 0;
            FilteringSettings BackgroundFilter()
            {
                int max = SortingLayer.GetLayerValueFromID(currentController.canvasBackgroundLayerId);
                if (currentController.canvasUseOrderCutoff) max--;
                return new FilteringSettings(RenderQueueRange.transparent,ReplayMask()) {
                    sortingLayerRange = new SortingLayerRange(short.MinValue, (short)Mathf.Clamp(max,short.MinValue,short.MaxValue))
                };
            }

            // Private color, real camera depth read-only. The normal transparent stage still
            // owns the camera color, UI hierarchy, masking and all foreground draws.
            static RenderStateBlock BackgroundState() => new RenderStateBlock(RenderStateMask.Depth | RenderStateMask.Stencil) {
                depthState = new DepthState(false,CompareFunction.LessEqual),
                stencilState = new StencilState(false)
            };
            bool HasLowerLayers => !currentController.canvasUseOrderCutoff || SortingLayer.GetLayerValueFromID(currentController.canvasBackgroundLayerId)>short.MinValue;
            sealed class WorldData { public RendererListHandle list; public bool below, boundary; public ModernBlurCamera profile; public Camera view; }

            TextureHandle ForwardBackground(RenderGraph graph, ContextContainer context, UniversalResourceData resources, in Frame frame)
            {
                var cameraData = context.Get<UniversalCameraData>();
                var rendering = context.Get<UniversalRenderingData>();
                var lights = context.Get<UniversalLightData>();
                var desc = graph.GetTextureDesc(resources.activeColorTexture);
                desc.name = "_M2DCanvasWorld";
                desc.memoryless = RenderTextureMemoryless.None;
                desc.clearBuffer = false;
                desc.bindTextureMS = false;
                var world = graph.CreateTexture(desc);
                Filter(graph,"M2D Canvas / Copy opaques and sky",resources.activeColorTexture,world,Kernel.Copy,frame);
                var filter = BackgroundFilter();
                var settings = RenderingUtils.CreateDrawingSettings(forwardTags,rendering,cameraData,lights,SortingCriteria.CommonTransparent);
                var source = new RendererListDesc(forwardTags[0],rendering.cullResults,frame.camera) {
                    renderQueueRange = RenderQueueRange.transparent, stateBlock = BackgroundState()
                };
                var parameters = RendererListDesc.ConvertToParameters(source);
                parameters.drawSettings = settings;
                parameters.filteringSettings = filter;
                var list = graph.CreateRendererList(parameters);
                using (var builder = graph.AddRasterRenderPass<WorldData>("M2D Canvas / Selected transparent background",out var data))
                {
                    data.list = list;
                    data.below = HasLowerLayers;
                    data.boundary = currentController.canvasUseOrderCutoff;
                    data.view = currentCamera;
                    data.profile = currentController;
                    if (data.below) builder.UseRendererList(list);
                    if (data.boundary) builder.AllowPassCulling(false);
                    builder.UseAllGlobalTextures(true);
                    builder.SetRenderAttachment(world,0,AccessFlags.ReadWrite);
                    if (resources.activeDepthTexture.IsValid()) builder.SetRenderAttachmentDepth(resources.activeDepthTexture,AccessFlags.Read);
                    builder.SetRenderFunc(static (WorldData d,RasterGraphContext ctx)=>
                    {
                        if (d.below) ctx.cmd.DrawRendererList(d.list);
                        if (d.boundary) BlurBoundaryReplay.Draw(ctx.cmd,d.profile,d.view);
                    });
                }
                return world;
            }

            sealed class FilterData
            {
                public BlurPass pass;
                public TextureHandle source, destination;
                public Kernel kernel;
                public Frame frame;
            }

            void Filter(RenderGraph graph, string name, TextureHandle source, TextureHandle destination, Kernel kernel, in Frame frame)
            {
                using (var builder = graph.AddRasterRenderPass<FilterData>(name, out var data))
                {
                    data.pass = this;
                    data.source = source;
                    data.destination = destination;
                    data.kernel = kernel;
                    data.frame = frame;
                    builder.UseTexture(source);
                    builder.SetRenderAttachment(destination, 0, AccessFlags.WriteAll);
                    builder.SetRenderFunc(static (FilterData d, RasterGraphContext c) => d.pass.DrawGraph(c, d.source, d.destination, d.kernel, d.frame));
                }
            }

            void DrawGraph(RasterGraphContext context, TextureHandle source, TextureHandle destination, Kernel kernel, in Frame frame)
            {
                // Unity 6.3 can render intermediates in either orientation. The persistent,
                // imported UI texture uses Unity's canonical bottom-left UVs on all graphics APIs.
#if UNITY_6000_3_OR_NEWER
                bool sourceTop = context.GetTextureUVOrigin(source) == TextureUVOrigin.TopLeft;
                bool destTop = context.GetTextureUVOrigin(destination) == TextureUVOrigin.TopLeft;
                Draw(context.cmd, source, kernel, frame, sourceTop != destTop, sourceTop);
#else
                Draw(context.cmd, source, kernel, frame);
#endif
            }

            sealed class PublishData { public Frame frame; public bool early, privateFullscreen; }
            sealed class CompositeData { public Frame frame; public BlurPass pass; public TextureHandle source, destination; }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer context)
            {
                var resources = context.Get<UniversalResourceData>();
                var cameraData = context.Get<UniversalCameraData>();
                var frame = Describe(cameraData.cameraTargetDescriptor);
                if (early && sortingTexture)
                {
                    using (var marker = graph.AddRasterRenderPass<PublishData>("M2D Blur / Native canvas lens", out var data))
                    {
                        data.frame = frame;
                        marker.AllowGlobalStateModification(true);
                        marker.SetRenderFunc(static (PublishData d, RasterGraphContext ctx) => CanvasGlobals(ctx.cmd, d.frame));
                    }
                    return;
                }
                if (resources.isActiveTargetBackBuffer)
                {
                    if (!feature.warnedBackBuffer)
                    {
                        Debug.LogWarning("Modern 2D Background Blurs needs a sampleable camera color target. Enable an intermediate texture on the renderer or post-processing on the source camera.", currentCamera);
                        feature.warnedBackBuffer = true;
                    }
                    return;
                }
                var buffer = Begin(frame);
                TextureHandle color = resources.activeColorTexture;
                if (early && ReplayMask() != 0)
                    color = ForwardBackground(graph,context,resources,frame);
                TextureHandle output = graph.ImportTexture(buffer.result);
                if (frame.radius > .001f && (frame.algorithm == BlurAlgorithm.Gaussian || frame.algorithm == BlurAlgorithm.DualKawase))
                {
                    var first = UniversalRenderer.CreateRenderGraphTexture(graph, frame.desc, "_M2DBlurFirst", false, FilterMode.Bilinear);
                    if (frame.algorithm == BlurAlgorithm.Gaussian)
                    {
                        Filter(graph, "M2D Blur / Gaussian horizontal", color, first, Kernel.GaussianX, frame);
                        Filter(graph, "M2D Blur / Gaussian vertical", first, output, Kernel.GaussianY, frame);
                    }
                    else
                    {
                        var second = UniversalRenderer.CreateRenderGraphTexture(graph, Half(frame), "_M2DBlurPyramid", false, FilterMode.Bilinear);
                        Filter(graph, "M2D Blur / Kawase down", color, first, Kernel.Down, frame);
                        Filter(graph, "M2D Blur / Kawase down half", first, second, Kernel.Down, frame);
                        Filter(graph, "M2D Blur / Kawase up", second, output, Kernel.Up, frame);
                    }
                }
                else if (frame.PrefilterAperture)
                {
                    var soft = UniversalRenderer.CreateRenderGraphTexture(graph, frame.desc, "_M2DBlurFirst", false, FilterMode.Bilinear);
                    Frame pre = frame;
                    pre.radius *= .5f;
                    Filter(graph, "M2D Blur / Aperture prefilter", color, soft, Kernel.Down, pre);
                    Filter(graph, "M2D Blur / Bokeh", soft, output, Kernel.Bokeh, frame);
                }
                else Filter(graph, "M2D Blur / Scene filter", color, output,
                    frame.radius > .001f ? Single(frame.algorithm) : Kernel.Copy, frame);
                using (var builder = graph.AddRasterRenderPass<PublishData>("M2D Blur / Publish", out var data))
                {
                    data.frame = frame;
                    data.early = early;
                    data.privateFullscreen = privateFullscreen;
                    builder.UseTexture(output);
                    builder.AllowGlobalStateModification(true);
                    if (!privateFullscreen) builder.SetGlobalTextureAfterPass(output, early ? CameraCanvasBlur.Early : Background);
                    builder.SetRenderFunc(static (PublishData d, RasterGraphContext c) =>
                    {
                        if (d.early) CanvasGlobals(c.cmd, d.frame);
                        else if (!d.privateFullscreen)
                        {
                            c.cmd.SetGlobalVector(Texels, d.frame.Texels);
                            c.cmd.SetGlobalFloat(Pixels, d.frame.pixels ? 1f : 0f);
                        }
                    });
                }
                if (frame.global || frame.zones)
                {
                    using (var builder = graph.AddRasterRenderPass<CompositeData>("M2D Blur / Composite", out var data))
                    {
                        data.frame = frame;
                        data.pass = this;
                        data.source = output;
                        data.destination = color;
                        builder.UseTexture(output);
                        if (frame.zones && privateFullscreen) builder.UseAllGlobalTextures(true);
                        builder.SetRenderAttachment(color, 0, AccessFlags.ReadWrite);
                        builder.SetRenderFunc(static (CompositeData d, RasterGraphContext c) =>
                        {
                            if (d.frame.global) d.pass.DrawGraph(c, d.source, d.destination, Kernel.Composite, d.frame);
                            if (d.frame.zones) ModernBlurZone.Draw(c.cmd, d.frame.camera);
                        });
                    }
                }
            }

#if !UNITY_6000_3_OR_NEWER || (URP_COMPATIBILITY_MODE && !UNITY_6000_4_OR_NEWER)
            RTHandle firstLegacy, halfLegacy, worldLegacy;
            [Obsolete("Compatibility Mode only")]
            public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
            {
                var frame = Describe(renderingData.cameraData.cameraTargetDescriptor);
                if (early && sortingTexture)
                {
                    var globals = CommandBufferPool.Get();
                    CanvasGlobals(CommandBufferHelpers.GetRasterCommandBuffer(globals),frame);
                    context.ExecuteCommandBuffer(globals);
                    CommandBufferPool.Release(globals);
                    return;
                }
                var buffer = Begin(frame);
                RTHandle color = renderingData.cameraData.renderer.cameraColorTargetHandle;
                if (color == null || !color.rt) return;
                var cmd = CommandBufferPool.Get();
                try
                {
                    using (new ProfilingScope(cmd, profilingSampler))
                    {
                        var raster = CommandBufferHelpers.GetRasterCommandBuffer(cmd);
                        RTHandle sceneColor = color;
                        if (early && ReplayMask() != 0)
                        {
                            var desc = renderingData.cameraData.cameraTargetDescriptor;
                            desc.depthStencilFormat = GraphicsFormat.None;
                            desc.bindMS = false;
                            RenderingUtils.ReAllocateHandleIfNeeded(ref worldLegacy,desc,FilterMode.Bilinear,TextureWrapMode.Clamp,name:"_M2DCanvasWorld");
                            CoreUtils.SetRenderTarget(cmd,worldLegacy);
                            Draw(raster,color,Kernel.Copy,frame);
                            CoreUtils.SetRenderTarget(cmd,worldLegacy,renderingData.cameraData.renderer.cameraDepthTargetHandle);
                            context.ExecuteCommandBuffer(cmd);
                            cmd.Clear();
                            var settings = CreateDrawingSettings(forwardTags,ref renderingData,SortingCriteria.CommonTransparent);
                            var filter = BackgroundFilter();
                            var state = BackgroundState();
                            if (HasLowerLayers) context.DrawRenderers(renderingData.cullResults,ref settings,ref filter,ref state);
                            if (currentController.canvasUseOrderCutoff) BlurBoundaryReplay.Draw(cmd,currentController,currentCamera);
                            sceneColor = worldLegacy;
                        }
                        if (frame.radius > .001f && (frame.algorithm == BlurAlgorithm.Gaussian || frame.algorithm == BlurAlgorithm.DualKawase))
                        {
                            RenderingUtils.ReAllocateHandleIfNeeded(ref firstLegacy, frame.desc, FilterMode.Bilinear, TextureWrapMode.Clamp, name: "_M2DBlurFirst");
                            CoreUtils.SetRenderTarget(cmd, firstLegacy);
                            bool gaussian = frame.algorithm == BlurAlgorithm.Gaussian;
                            Draw(raster, sceneColor, gaussian ? Kernel.GaussianX : Kernel.Down, frame);
                            var finalSource = firstLegacy;
                            if (!gaussian)
                            {
                                RenderingUtils.ReAllocateHandleIfNeeded(ref halfLegacy, Half(frame), FilterMode.Bilinear, TextureWrapMode.Clamp, name: "_M2DBlurPyramid");
                                CoreUtils.SetRenderTarget(cmd, halfLegacy);
                                Draw(raster, firstLegacy, Kernel.Down, frame);
                                finalSource = halfLegacy;
                            }
                            CoreUtils.SetRenderTarget(cmd, buffer.result);
                            Draw(raster, finalSource, gaussian ? Kernel.GaussianY : Kernel.Up, frame);
                        }
                        else if (frame.PrefilterAperture)
                        {
                            RenderingUtils.ReAllocateHandleIfNeeded(ref firstLegacy, frame.desc, FilterMode.Bilinear, TextureWrapMode.Clamp, name: "_M2DBlurFirst");
                            CoreUtils.SetRenderTarget(cmd, firstLegacy);
                            Frame pre = frame;
                            pre.radius *= .5f;
                            Draw(raster, sceneColor, Kernel.Down, pre);
                            CoreUtils.SetRenderTarget(cmd, buffer.result);
                            Draw(raster, firstLegacy, Kernel.Bokeh, frame);
                        }
                        else
                        {
                            CoreUtils.SetRenderTarget(cmd, buffer.result);
                            Draw(raster, sceneColor, frame.radius > .001f ? Single(frame.algorithm) : Kernel.Copy, frame);
                        }
                        if (early)
                        {
                            cmd.SetGlobalTexture(CameraCanvasBlur.Early,buffer.result.nameID);
                            CanvasGlobals(raster,frame);
                        }
                        else if (!privateFullscreen)
                        {
                            cmd.SetGlobalTexture(Background, buffer.result.nameID);
                            cmd.SetGlobalVector(Texels, frame.Texels);
                            cmd.SetGlobalFloat(Pixels, frame.pixels ? 1f : 0f);
                        }
                        CoreUtils.SetRenderTarget(cmd, color);
                        if (frame.global) Draw(raster, buffer.result, Kernel.Composite, frame);
                        if (frame.zones) ModernBlurZone.Draw(cmd, frame.camera);
                    }
                    context.ExecuteCommandBuffer(cmd);
                }
                finally { CommandBufferPool.Release(cmd); }
            }
#endif

            public void Release()
            {
#if !UNITY_6000_3_OR_NEWER || (URP_COMPATIBILITY_MODE && !UNITY_6000_4_OR_NEWER)
                firstLegacy?.Release();
                halfLegacy?.Release();
                worldLegacy?.Release();
#endif
            }
        }
    }
}
