using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Leafo.Modern2DBlurs
{
    public enum BlurImageMode { Artwork, BackdropGlass }

    /// <summary>Changes the draw material only. The Image continues to own its sprite, mesh and input.</summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Image))]
    [AddComponentMenu("Leafo/Modern 2D Blurs/Modern Blur Image Effect")]
    public sealed class ModernBlurImageEffect : MonoBehaviour, IMaterialModifier
    {
        public BlurImageMode mode;
        public BlurLook look = new BlurLook();
        public BlurAlgorithm algorithm = BlurAlgorithm.Gaussian;
        [Range(0,32)] public float radius = 3;
        public Vector2 direction = Vector2.right;
        public Vector2 radialCenter = Vector2.one * .5f;
        [Tooltip("Snap the blur to a low-resolution grid.")] public bool pixelArt;
        [Range(16, 1080)] public int pixelHeight = 270;
        public Camera sourceCamera;
        [Range(0,1)] public float opacity = 1;
        [Range(0,1)] public float tintStrength;
        [Range(0,.2f)] public float noise;

        static readonly List<ModernBlurImageEffect> active = new List<ModernBlurImageEffect>();
        static readonly int[] stencil = {
            Shader.PropertyToID("_Stencil"), Shader.PropertyToID("_StencilOp"), Shader.PropertyToID("_StencilComp"),
            Shader.PropertyToID("_StencilReadMask"), Shader.PropertyToID("_StencilWriteMask"),
            Shader.PropertyToID("_ColorMask"), Shader.PropertyToID("_UseUIAlphaClip")
        };
        static readonly int SourceTex = Shader.PropertyToID("_ArtworkTex");
        static readonly int RowX = Shader.PropertyToID("_ArtworkRowX");
        static readonly int RowY = Shader.PropertyToID("_ArtworkRowY");
        static readonly int ContentMode = Shader.PropertyToID("_ArtworkMode");
        static readonly int Background = Shader.PropertyToID("_PanelBackground");
        static readonly int Style = Shader.PropertyToID("_PanelStyle");
        static readonly int Texel = Shader.PropertyToID("_PanelTexel");
        static readonly int Tint = Shader.PropertyToID("_Color");
        Image image;
        Material draw;
        Sprite source, baked;
        Texture2D atlas;
        uint revision;
        BlurAlgorithm lastAlgorithm;
        Vector2 lastDirection, lastCenter;
        float lastRadius;
        Vector4 rowX, rowY, style;
        bool repeat;
        BlurImageMode lastMode;
        Camera lastSourceCamera;
        CameraCanvasSource lastRoute;
        RenderTexture lastRT;
        Vector2Int rtSize;

        public bool SupportsCurrentMaterial
        {
            get
            {
                if (!image) image = GetComponent<Image>();
                var m = image ? image.material : null;
                return m && m.shader == Graphic.defaultGraphicMaterial.shader;
            }
        }
        internal static bool AnyGlassActive
        {
            get
            {
                foreach (var effect in active)
                    if (effect.mode == BlurImageMode.BackdropGlass && effect.image && effect.image.isActiveAndEnabled) return true;
                return false;
            }
        }

        internal static bool WantsGlass(Camera camera,bool early)
        {
            if (!camera) return false;
            foreach (var effect in active)
            {
                var g = effect.image;
                if (effect.mode != BlurImageMode.BackdropGlass || !g || !g.isActiveAndEnabled ||
                    !g.canvas || !g.canvas.isActiveAndEnabled || effect.opacity <= 0 || g.color.a <= 0 ||
                    !effect.SupportsCurrentMaterial) continue;
                var route = CameraCanvasBlur.GetSource(g,effect.sourceCamera,out Camera source);
                if (source == camera && ModernBlurPanel.UsesRoute(route,early)) return true;
            }
            return false;
        }
        void OnEnable()
        {
            image = GetComponent<Image>();
            if (!active.Contains(this)) active.Add(this);
            Canvas.preWillRenderCanvases += UpdateDraw;
            ModernBlurRendererFeature.BackgroundAllocated += CameraReady;
            image.SetMaterialDirty();
        }
        void OnDisable()
        {
            active.Remove(this);
            Canvas.preWillRenderCanvases -= UpdateDraw;
            ModernBlurRendererFeature.BackgroundAllocated -= CameraReady;
            if (image) image.SetMaterialDirty();
            ReleaseBake();
            BlurSurfaceMesh.Dispose(draw);
            draw = null;
            lastRT = null;
            rtSize = Vector2Int.zero;
            style = Vector4.zero;
        }
        void ReleaseBake()
        {
            if (baked) SpriteBlurCache.Release(baked);
            baked = source = null;
            atlas = null;
        }
        void CameraReady(Camera camera)
        {
            if (mode != BlurImageMode.BackdropGlass) return;
            CameraCanvasBlur.GetSource(image,sourceCamera,out Camera source);
            if (camera == source) UpdateDraw();
        }
        public void Refresh()
        {
            if (!isActiveAndEnabled) return;
            UpdateDraw();
            if (image) image.SetMaterialDirty();
        }
        void LateUpdate() => UpdateDraw();
        void OnValidate() { if (image) image.SetMaterialDirty(); }
        void UpdateDraw()
        {
            if (!image || !image.isActiveAndEnabled) return;
            bool changed = Sync();
            if (!changed) return;
            image.SetMaterialDirty();
            // The buffer can be allocated after the Canvas rebuild for this frame.
            if (draw && image.canvasRenderer.materialCount > 0)
            {
                var bound = image.canvasRenderer.GetMaterial(0);
                if (bound && bound.shader == draw.shader) SetLook(bound);
            }
        }
        LensValues lastArtworkLook, lastGlassLook;
        float lastGlassRadius;
        BlurAlgorithm lastGlassAlgorithm;
        Vector2 lastGlassDirection, lastGlassCenter;
        bool lastGlassPixelArt;
        int lastGlassPixelHeight;
        bool Sync()
        {
            bool changed = lastMode != mode;
            lastMode = mode;
            var sprite = mode == BlurImageMode.Artwork && radius >= .125f && SupportsCurrentMaterial
                ? image.overrideSprite : null;
            var tex = sprite ? sprite.texture : null;
            uint rev = tex ? tex.updateCount : 0;
            float r = Mathf.Round(Mathf.Clamp(radius,0,32)*4) * .25f;
            var optics = new LensValues(this.look,algorithm);
            if (sprite != source || atlas != tex || revision != rev || (sprite && (!lastArtworkLook.Equals(optics) || lastRadius != r ||
                lastAlgorithm != algorithm || lastDirection != direction || lastCenter != radialCenter)))
            {
                ReleaseBake();
                lastArtworkLook = optics;
                source = sprite; atlas = tex; revision = rev;
                lastRadius = r; lastAlgorithm = algorithm; lastDirection = direction; lastCenter = radialCenter;
                if (source && tex && TryAtlasTransform(source,out rowX,out rowY))
                    baked = SpriteBlurCache.Acquire(source,algorithm,r,direction,radialCenter,false,optics);
                changed = true;
            }
            bool tiled = sprite && image.type == Image.Type.Tiled && sprite.border == Vector4.zero &&
                !sprite.packed && tex && tex.wrapMode == TextureWrapMode.Repeat;
            if (repeat != tiled) { repeat = tiled; changed = true; }

            Camera sourceView = null;
            var route = mode == BlurImageMode.BackdropGlass
                ? CameraCanvasBlur.GetSource(image,sourceCamera,out sourceView) : CameraCanvasSource.Unavailable;
            var rt = route == CameraCanvasSource.AfterScene && sourceView
                ? ModernBlurRendererFeature.GetBackground(sourceView) : null;
            var sz = rt ? new Vector2Int(rt.width,rt.height) : Vector2Int.zero;
            var look = new Vector4(Mathf.Clamp01(opacity),Mathf.Clamp01(tintStrength),Mathf.Max(0,noise),
                rt ? (rt.filterMode == FilterMode.Point ? 2 : 1) : -1);
            var glassLook = new LensValues(this.look,algorithm);
            bool glassChanged = mode == BlurImageMode.BackdropGlass &&
                (lastGlassAlgorithm != algorithm || lastGlassRadius != radius ||
                 lastGlassDirection != direction || lastGlassCenter != radialCenter ||
                 !lastGlassLook.Equals(glassLook) || lastGlassPixelArt != pixelArt ||
                 lastGlassPixelHeight != pixelHeight);
            if (glassChanged)
            {
                lastGlassLook = glassLook;
                lastGlassAlgorithm = algorithm;
                lastGlassRadius = radius;
                lastGlassDirection = direction;
                lastGlassCenter = radialCenter;
                lastGlassPixelArt = pixelArt;
                lastGlassPixelHeight = pixelHeight;
                changed = true;
            }
            if (rt != lastRT || sz != rtSize || style != look || route != lastRoute || sourceView != lastSourceCamera)
            {
                lastRoute = route; lastSourceCamera = sourceView;
                lastRT = rt; rtSize = sz; style = look; changed = true;
            }
            return changed;
        }
        // Derive atlas-UV -> original sprite rectangle from actual vertex/UV pairs.
        // Rotated, trimmed and tightly packed atlases retain their orientation.
        static bool TryAtlasTransform(Sprite s,out Vector4 x,out Vector4 y)
        {
            x = y = Vector4.zero;
            var uv = s.uv;
            var pos = s.vertices;
            if (uv.Length < 3 || uv.Length != pos.Length) return false;
            int second = 1;
            while (second < uv.Length && (uv[second]-uv[0]).sqrMagnitude < 1e-14f) second++;
            if (second == uv.Length) return false;
            Vector2 a = uv[second] - uv[0];
            for (int i = 1; i < uv.Length; i++)
            {
                Vector2 b = uv[i] - uv[0];
                float det = a.x*b.y-a.y*b.x;
                if (Mathf.Abs(det) < 1e-12f) continue;
                Vector2 scale = new Vector2(s.pixelsPerUnit/s.rect.width,s.pixelsPerUnit/s.rect.height);
                Vector2 p = Vector2.Scale(pos[second]-pos[0],scale);
                Vector2 q = Vector2.Scale(pos[i]-pos[0],scale);
                Vector2 u = (b.y*p-a.y*q)/det;
                Vector2 v = (a.x*q-b.x*p)/det;
                Vector2 origin = Vector2.Scale(pos[0],scale) + new Vector2(s.pivot.x/s.rect.width,s.pivot.y/s.rect.height);
                Vector2 offset = origin - uv[0].x*u - uv[0].y*v;
                x = new Vector4(u.x,v.x,offset.x,0);
                y = new Vector4(u.y,v.y,offset.y,0);
                return true;
            }
            return false;
        }
        public Material GetModifiedMaterial(Material baseMaterial)
        {
            if (!isActiveAndEnabled || !image || !baseMaterial ||
                baseMaterial.shader != Graphic.defaultGraphicMaterial.shader) return baseMaterial;
            Sync();
            if (mode == BlurImageMode.Artwork && !baked) return baseMaterial;
            if (!draw)
            {
                var shader = UnityEngine.Resources.Load<Shader>("Modern2DBlur/Panel");
                if (!shader || !shader.isSupported) return baseMaterial;
                draw = new Material(shader) { name = "Modern blur on " + image.name, hideFlags = HideFlags.HideAndDontSave };
            }
            // A parent Mask may already have selected a stencil variant. A Mask on
            // this Image may also run later and derive its own material from ours.
            foreach (int property in stencil)
                if (baseMaterial.HasProperty(property)) draw.SetFloat(property,baseMaterial.GetFloat(property));
            if (baseMaterial.IsKeywordEnabled("UNITY_UI_ALPHACLIP")) draw.EnableKeyword("UNITY_UI_ALPHACLIP");
            else draw.DisableKeyword("UNITY_UI_ALPHACLIP");
            draw.SetColor(Tint,baseMaterial.HasProperty(Tint) ? baseMaterial.GetColor(Tint) : Color.white);
            draw.renderQueue = baseMaterial.renderQueue;
            SetLook(draw);
            return draw;
        }
        void SetLook(Material m)
        {
            if (mode == BlurImageMode.Artwork && baked)
            {
                m.SetFloat(ContentMode,repeat ? 2 : 1);
                m.SetTexture(SourceTex,baked.texture);
                m.SetVector(RowX,rowX); m.SetVector(RowY,rowY);
            }
            else
            {
                CameraCanvasBlur.Configure(m,lastRoute,lastSourceCamera);
                m.SetFloat(ContentMode,-1);
                m.SetTexture(Background,lastRT);
                m.SetVector(Style,style);
                int width = rtSize.x > 0 ? rtSize.x : (lastSourceCamera ? lastSourceCamera.pixelWidth : Screen.width);
                int height = rtSize.y > 0 ? rtSize.y : (lastSourceCamera ? lastSourceCamera.pixelHeight : Screen.height);
                BlurRegionLens.Set(m, algorithm, radius, look, direction, radialCenter, width, height, pixelArt, pixelHeight);
                if (rtSize.x > 0 && rtSize.y > 0)
                    m.SetVector(Texel,new Vector4(1f/rtSize.x,1f/rtSize.y,rtSize.x,rtSize.y));
            }
        }
    }
}
